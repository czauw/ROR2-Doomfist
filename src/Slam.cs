using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using RoR2;
using EntityStates;

namespace Doomfist
{
    public sealed class Leap : ActionState
    {
        float cap,excess,acceleration,contactTime,impactTime;
        internal Vector3 inherited;
        bool landed,riseSound,super;
        LocalUser localUser;
        Rewired.Keyboard keyboard;
        List<Rewired.ActionElementMap> forwardKeys;
        void FindControls()
        {
            if(!isAuthority || !B.isPlayerControlled) return;
            foreach(var user in LocalUserManager.readOnlyLocalUsersList)
            {
                if(user.cachedBody!=B) continue;
                localUser=user;
                var controls=user.inputPlayer?.controllers;
                if(controls==null || !controls.hasKeyboard) return;
                keyboard=controls.Keyboard;
                if(keyboard==null) return;
                forwardKeys=new List<Rewired.ActionElementMap>();
                const int moveVertical=1;
                controls.maps.GetButtonMapsWithAction(keyboard,moveVertical,skipDisabledMaps:true,results:forwardKeys);
                return;
            }
        }
        bool ForwardHeld()
        {
            // W + S can cancel on the axis while the forward key is still down.
            if(forwardKeys!=null)
                foreach(var key in forwardKeys)
                    if(key.enabled && key.axisContribution==Rewired.Pole.Positive && keyboard.GetKey(key.keyCode))
                        return true;
            return false;
        }
        public override void OnEnter()
        {
            base.OnEnter();
            A.Stop();
            FindControls();
            if(isAuthority) super=F.SuperLeap;
            else if(NetworkServer.active) super=super && F.SuperLeap;
            F.LeapBoost=super;
            if(super) F.Store(false,false);
            F.Leaping=true;
            F.Grace=0;
            var facing=F.Flat;
            float pitch=Mathf.Asin(Mathf.Clamp(inputBank.aimDirection.y,0,1));
            pitch=Mathf.Max(pitch,25*Mathf.Deg2Rad);
            float growth=Rules.Growth(F.Movement,2.5f);
            var horizontal=inherited+facing*(Rules.Takeoff(super)*Mathf.Cos(pitch)*growth);
            cap=55f*growth;
            excess=Mathf.Max(0,horizontal.magnitude-cap);
            acceleration=Rules.AirAcceleration*Rules.Growth(F.Movement,2);
            F.AirVelocity=horizontal+Vector3.up*(Rules.Takeoff(super)*Mathf.Sin(pitch));
            if(isAuthority)
            {
                Motor.Motor.ForceUnground(.1f);
                Motor.velocity=F.AirVelocity;
            }
            A.Sound("2AF2DF",layer:super?"OverloadTakeoff":null);
            A.Leap(0,facing,super);
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if(outer.HasPendingState()) return;
            if(fixedAge>5) { Finish(); return; }
            bool touching=fixedAge>.08f && Motor.isGrounded;
            if(!touching) contactTime=impactTime=0;
            else if(contactTime==0 && fixedAge<Rules.MinLeap)
            {
                contactTime=fixedAge;
                impactTime=Rules.EarlyImpact(contactTime);
            }
            if(isAuthority && touching && fixedAge>=Mathf.Max(Rules.MinLeap,impactTime))
            {
                var v=Motor.velocity;
                Motor.velocity=new Vector3(v.x,0,v.z)*.25f;
                var dir=F.Flat;
                var offset=Assets.Bytes["ThunderOffset"];
                var contact=B.footPosition+Quaternion.LookRotation(dir)*new Vector3(
                    BitConverter.ToSingle(offset,0),0,BitConverter.ToSingle(offset,8));
                if(!Combat.Clear(B.footPosition+Vector3.up*.15f,contact+Vector3.up*.15f)) contact=B.footPosition;
                if(Physics.Raycast(contact+Vector3.up,Vector3.down,out var floor,2,Combat.World,Combat.Ignore))
                    contact=floor.point;
                outer.SetNextState(new Land {origin=contact,direction=dir,seconds=fixedAge,super=super});
                return;
            }
            var velocity=Motor.velocity;
            var planar=new Vector3(velocity.x,0,velocity.z);
            float limit=cap+excess*(1-Mathf.SmoothStep(0,1,fixedAge/1.2f));
            var input=inputBank.moveVector;
            input.y=0;
            // RoR2 zeros moveVector when controls are blocked. rawMoveData may be stale.
            if(input.sqrMagnitude>0)
            {
                var rig=localUser?.cameraRigController;
                var view=rig ? Quaternion.Euler(0,rig.transform.eulerAngles.y,0)*Vector3.forward : F.Flat;
                if(isAuthority && B.isPlayerControlled)
                {
                    // Reject forward diagonals before rotating the whole input into world space.
                    var axes=inputBank.rawMoveData;
                    Rules.AirInput(axes.x,axes.y,view.x,view.z,out input.x,out input.z,ForwardHeld());
                }
                else
                {
                    // AI and remote bodies supply world-space input.
                    input=Vector3.ClampMagnitude(input,1);
                    // Allow rounding noise when projecting a pure strafe.
                    if(Vector3.Dot(input,view)>.000001f) input=Vector3.zero;
                }
            }
            planar+=input*(acceleration*Dt);
            planar=Vector3.ClampMagnitude(planar,limit);
            F.AirVelocity=planar+Vector3.up*(velocity.y+Physics.gravity.y*Dt*Rules.Gravity(fixedAge));
            if(isAuthority) Motor.velocity=F.AirVelocity;
            float key=fixedAge*60*Mathf.Max(1,Rate);
            if(!riseSound && key>=15) { riseSound=true; A.Sound("2AF224"); }
            float lift=0;
            if(impactTime>0)
            {
                // If a hillside cuts the jump short, finish the windup and
                // downstroke visually without pushing the collider into the slope.
                float down=Mathf.Max(.25f,contactTime);
                if(fixedAge<down) key=48*Mathf.Clamp01(fixedAge/down);
                else key=88+21*Mathf.Clamp01((fixedAge-down)/(impactTime-down));
                float phase=Mathf.Clamp01((fixedAge-contactTime)/(impactTime-contactTime));
                lift=3.5f*(impactTime-contactTime)*Mathf.Sin(phase*Mathf.PI);
            }
            else if(velocity.y<0) key=88+21*Mathf.Clamp01(-velocity.y/22);
            else key=Rules.LeapRise(fixedAge,Rate);
            A.Leap(key,F.Flat,super,lift);
        }
        public override void OnSerialize(NetworkWriter w)
        {
            base.OnSerialize(w); w.Write(super); w.Write(inherited);
        }
        public override void OnDeserialize(NetworkReader r)
        {
            base.OnDeserialize(r); super=r.ReadBoolean(); inherited=r.ReadVector3();
        }
        public override void ModifyNextState(EntityState next)
        {
            landed=next is Land;
            base.ModifyNextState(next);
        }
        public override void OnExit()
        {
            F.Leaping=false;
            F.Grace=landed?0:5;
            A.Stop();
            base.OnExit();
        }
    }

    public sealed class Land : ActionState
    {
        internal Vector3 origin,direction;
        internal float seconds;
        internal bool super;
        public override void OnEnter()
        {
            base.OnEnter();
            if(NetworkServer.active) super=super && F.LeapBoost;
            F.LeapBoost=false;
            A.SlamSound(super);
            A.Recover("Thunder",110,70,direction);
            var obj=new GameObject("E729 Shockwave");
            obj.AddComponent<Wave>().Init(B,origin,direction,seconds,super);
            Finish();
        }
        public override void OnSerialize(NetworkWriter w)
        {
            base.OnSerialize(w); w.Write(origin); w.Write(direction); w.Write(seconds); w.Write(super);
        }
        public override void OnDeserialize(NetworkReader r)
        {
            base.OnDeserialize(r); origin=r.ReadVector3(); direction=r.ReadVector3(); seconds=r.ReadSingle(); super=r.ReadBoolean();
        }
    }

    // Each one-degree lane has a connected height profile. Its blocked distance is
    // also the clipping boundary used by the projected artwork.
    internal sealed class Wave : MonoBehaviour
    {
        int lanes;
        float span;
        bool super;
        const float Cell=.5f;
        static readonly int Steps=Mathf.CeilToInt(Rules.WaveRadius/Cell);
        float[,] heights;
        float[] limit;
        Vector3[] directions;
        readonly HashSet<HealthComponent> hits=new HashSet<HealthComponent>();
        // Contacts arrive in wave-front order, so their damage is due in the same order.
        struct Contact
        {
            internal HealthComponent Target;
            internal Vector3 Offset;
            internal float Time;
        }
        readonly Queue<Contact> pending=new Queue<Contact>();
        StrikeRenderer visual;
        Func<float,float> reach;
        Func<float,float,float> sampleHeight;
        CharacterBody owner;
        Quaternion facing;
        Vector3 origin;
        float age,damage,visualAge,minHeight,maxHeight;
        bool crit;
        int last,shielded;
        internal void Init(CharacterBody body,Vector3 point,Vector3 dir,float seconds,bool empowered)
        {
            super=empowered;
            span=Rules.WaveSpan(super);
            lanes=(int)span+(super?0:1);
            heights=new float[lanes,Steps+1];
            limit=new float[lanes];
            directions=new Vector3[lanes];
            owner=body; origin=point; facing=Quaternion.LookRotation(dir);
            minHeight=maxHeight=point.y;
            damage=body.damage*Rules.Slam(seconds);
            crit=NetworkServer.active && body.RollCrit();
            transform.SetPositionAndRotation(origin,facing);
            visual=gameObject.AddComponent<StrikeRenderer>();
            sampleHeight=Elevation;
            reach=angle=>Mathf.Min(Rules.Front(visualAge),limit[Lane(angle)]);
            for(int i=0;i<lanes;i++)
            {
                directions[i]=Quaternion.AngleAxis(i-span/2,Vector3.up)*dir;
                limit[i]=Rules.WaveRadius;
                heights[i,0]=point.y;
            }
        }
        int Lane(float angle) => super ? Mathf.RoundToInt(Mathf.Repeat(angle+180,360))%360 :
            Mathf.Clamp(Mathf.RoundToInt(angle+span/2),0,lanes-1);
        float Elevation(float angle,float distance)
        {
            int lane=Lane(angle);
            float index=distance/Cell;
            if(index>Steps-1) index=Steps-1+(distance-(Steps-1)*Cell)/(Rules.WaveRadius-(Steps-1)*Cell);
            index=Mathf.Clamp(index,0,last);
            int start=(int)index;
            float low=heights[lane,start],high=heights[lane,Mathf.Min(start+1,last)];
            // Keep a sharp step from swallowing the ribbon at its upper edge.
            float y=Mathf.Abs(low-high)>.4f ? Mathf.Max(low,high) : Mathf.Lerp(low,high,index-start);
            return y-origin.y;
        }
        void Advance(int step)
        {
            float range=Mathf.Min(step*Cell,Rules.WaveRadius);
            float stride=range-(step-1)*Cell;
            for(int i=0;i<lanes;i++)
            {
                if(limit[i]<range) continue;
                var p=origin+directions[i]*range;
                float lastY=heights[i,step-1];
                // Start above the exact 3 m boundary. Probe equally far down
                // so a wave can descend the back of a ledge it just climbed.
                const float probe=Rules.WaveRise+.06f;
                p.y=lastY+probe;
                if(Physics.Raycast(p,Vector3.down,out var floor,2*probe,Combat.World,Combat.Ignore) &&
                    Rules.WaveStep(floor.point.y-lastY))
                {
                    var previous=p-directions[i]*stride;
                    previous.y=p.y=Mathf.Max(lastY,floor.point.y)+.04f;
                    bool clear=Combat.Clear(previous,p);
                    if(!clear)
                    {
                        // Both samples may straddle a narrow obstacle.
                        previous.y=p.y=lastY+Rules.WaveRise+.0001f;
                        clear=Combat.Clear(previous,p);
                    }
                    if(clear)
                    {
                        heights[i,step]=floor.point.y;
                        minHeight=Mathf.Min(minHeight,floor.point.y);
                        maxHeight=Mathf.Max(maxHeight,floor.point.y);
                        continue;
                    }
                }
                // Hold the last valid elevation at the clipping boundary.
                // Unvisited cells default to world y=0, which can raise the
                // clipped edge on maps below sea level.
                heights[i,step]=lastY;
                limit[i]=(step-1)*Cell;
            }
        }
        void FixedUpdate()
        {
            float previous=age;
            age+=Time.fixedDeltaTime;
            float duration=Rules.WaveRadius/Rules.WaveSpeed;
            if(previous<duration)
            {
                float front=Rules.Front(age);
                while(last<Mathf.CeilToInt(front/Cell) && last<Steps) Advance(++last);
                if(NetworkServer.active && owner) Strike(front);
            }
            if(NetworkServer.active) ResolveContacts();
            if(age>=.78f)
            {
                if(pending.Count==0 || !NetworkServer.active) Destroy(gameObject);
                return;
            }
            if(!super) DrawWave(age);
        }
        void LateUpdate()
        {
            if(!super || age<=0 || age>=.78f || Time.deltaTime<=0) return;
            // Interpolate only within terrain already sampled by physics.
            float alpha=Rules.FrameFraction(Time.timeAsDouble,Time.fixedTimeAsDouble,Time.fixedDeltaTime);
            DrawWave(Mathf.Max(0,age-Time.fixedDeltaTime*(1-alpha)));
        }
        void DrawWave(float t)
        {
            visualAge=t;
            visual.art.Slam(t,reach,sampleHeight,super);
            visual.Upload();
        }
        void ResolveContacts()
        {
            while(pending.Count>0 && Rules.SlamDue(age,pending.Peek().Time))
            {
                var contact=pending.Dequeue();
                var hp=contact.Target;
                if(!owner || !hp || !hp.alive || !hp.body || !hp.body.teamComponent ||
                   hp.body.teamComponent.teamIndex==owner.teamComponent.teamIndex ||
                   hp.body.teamComponent.teamIndex==TeamIndex.Neutral) continue;
                // Follow the launched target even after it leaves the wave.
                var point=hp.transform.position+contact.Offset;
                if(!Combat.Hit(owner,hp,point,damage,1,crit,DamageSource.Utility)) continue;
                if(super && hp && hp.body) Combat.SlamDebuffs(hp.body);
                if(shielded<8)
                {
                    shielded++;
                    Combat.Shield(owner,1);
                }
            }
        }
        void Strike(float front)
        {
            var center=origin;
            center.y=(minHeight+maxHeight)*.5f;
            foreach(var c in Physics.OverlapBox(center,new Vector3(front,(maxHeight-minHeight)*.5f+3,front),
                                                facing,Combat.Targets,Combat.Include))
            {
                var hp=Combat.Enemy(owner,c);
                if(!hp || hits.Contains(hp)) continue;
                var target=origin;
                target.y=c.bounds.center.y;
                var point=c.ClosestPoint(target);
                var d=Quaternion.Inverse(facing)*(point-origin);
                float angle=Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg;
                float distance=new Vector2(d.x,d.z).magnitude;
                int i=Lane(angle);
                if(Mathf.Abs(angle)>span/2 || distance>front || distance>limit[i]) continue;
                float ground=origin.y+Elevation(angle,distance);
                target.y=ground+1.25f;
                point=c.ClosestPoint(new Vector3(point.x,target.y,point.z));
                if(point.y<ground-.5f || point.y>ground+3) continue;
                if(hp.godMode || hp.body.HasBuff(RoR2Content.Buffs.HiddenInvincibility) ||
                    hp.body.HasBuff(RoR2Content.Buffs.Immune)) continue;
                hits.Add(hp);
                pending.Enqueue(new Contact { Target=hp, Offset=point-hp.transform.position, Time=age });
                hp.body.AddTimedBuff(Plugin.Root,.5f);
                if(hp.TryGetComponent(out Fighter fighter) && fighter.Guarding) continue;
                var motor=hp.body.characterMotor;
                if(motor)
                {
                    motor.Motor.ForceUnground(.1f);
                    motor.velocity=Vector3.up*Rules.LaunchSpeed;
                }
                else if(hp.TryGetComponent(out Rigidbody rb) && !rb.isKinematic)
                    rb.velocity=Vector3.up*Rules.LaunchSpeed;
            }
        }

    }
}
