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
        Vector3 launchHeading;
        bool landed,riseSound;
        public override void OnEnter()
        {
            base.OnEnter();
            A.Stop();
            F.Leaping=true;
            F.Grace=0;
            var facing=F.Flat;
            launchHeading=facing;
            float pitch=Mathf.Asin(Mathf.Clamp(inputBank.aimDirection.y,0,1));
            pitch=Mathf.Max(pitch,25*Mathf.Deg2Rad);
            float growth=Rules.Growth(F.Movement,2.5f);
            var horizontal=inherited+facing*(Rules.LeapSpeed*Mathf.Cos(pitch)*growth);
            cap=55f*growth;
            excess=Mathf.Max(0,horizontal.magnitude-cap);
            acceleration=Rules.AirAcceleration*Rules.Growth(F.Movement,2);
            F.AirVelocity=horizontal+Vector3.up*(Rules.LeapSpeed*Mathf.Sin(pitch));
            if(isAuthority)
            {
                Motor.Motor.ForceUnground(.1f);
                Motor.velocity=F.AirVelocity;
            }
            A.Sound("2AF2DF");
            A.Leap(0,facing);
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
                outer.SetNextState(new Land {origin=contact,direction=dir,seconds=fixedAge});
                return;
            }
            var velocity=Motor.velocity;
            var planar=new Vector3(velocity.x,0,velocity.z);
            var input=inputBank.moveVector;
            input.y=0;
            float limit=cap+excess*(1-Mathf.SmoothStep(0,1,fixedAge/1.2f));
            input=Vector3.ClampMagnitude(input,1);
            var axis=planar.sqrMagnitude>.0001f ? planar : launchHeading;
            Rules.Steer(ref input.x,ref input.z,axis.x,axis.z);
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
            A.Leap(key,F.Flat,lift);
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
        public override void OnEnter()
        {
            base.OnEnter();
            A.SlamSound();
            A.Recover("Thunder",110,70,direction);
            var obj=new GameObject("E729 Shockwave");
            obj.AddComponent<Wave>().Init(B,origin,direction,seconds);
            Finish();
        }
        public override void OnSerialize(NetworkWriter w)
        {
            base.OnSerialize(w); w.Write(origin); w.Write(direction); w.Write(seconds);
        }
        public override void OnDeserialize(NetworkReader r)
        {
            base.OnDeserialize(r); origin=r.ReadVector3(); direction=r.ReadVector3(); seconds=r.ReadSingle();
        }
    }

    // Each one-degree lane has a connected height profile. Its blocked distance is
    // also the clipping boundary used by the projected artwork.
    internal sealed class Wave : MonoBehaviour
    {
        const int Lanes=(int)Rules.WaveDegrees+1;
        const float Cell=.5f;
        static readonly int Steps=Mathf.CeilToInt(Rules.WaveRadius/Cell);
        readonly float[,] heights=new float[Lanes,Steps+1];
        readonly float[] limit=new float[Lanes];
        readonly Vector3[] directions=new Vector3[Lanes];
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
        float age,damage;
        bool crit;
        int last,shielded;
        internal void Init(CharacterBody body,Vector3 point,Vector3 dir,float seconds)
        {
            owner=body; origin=point; facing=Quaternion.LookRotation(dir);
            damage=body.damage*Rules.Slam(seconds);
            crit=NetworkServer.active && body.RollCrit();
            transform.SetPositionAndRotation(origin,facing);
            visual=gameObject.AddComponent<StrikeRenderer>();
            sampleHeight=Elevation;
            reach=angle=>Mathf.Min(Rules.Front(age),limit[Lane(angle)]);
            for(int i=0;i<Lanes;i++)
            {
                directions[i]=Quaternion.AngleAxis(i-Rules.WaveDegrees/2,Vector3.up)*dir;
                limit[i]=Rules.WaveRadius;
                heights[i,0]=point.y;
            }
        }
        static int Lane(float angle) => Mathf.Clamp(Mathf.RoundToInt(angle+Rules.WaveDegrees/2),0,Lanes-1);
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
            for(int i=0;i<Lanes;i++)
            {
                if(limit[i]<range) continue;
                var p=origin+directions[i]*range;
                float lastY=heights[i,step-1];
                p.y=lastY+3;
                if(Physics.Raycast(p,Vector3.down,out var floor,3.55f,Combat.World,Combat.Ignore) &&
                    floor.normal.y>Mathf.Cos(35*Mathf.Deg2Rad) && floor.point.y-lastY<3)
                {
                    var previous=p-directions[i]*stride;
                    previous.y=p.y=Mathf.Max(lastY,floor.point.y)+.06f;
                    if(Combat.Clear(previous,p))
                    {
                        heights[i,step]=floor.point.y;
                        continue;
                    }
                }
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
            visual.art.Slam(age,reach,sampleHeight);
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
                if(Combat.Hit(owner,hp,point,damage,1,crit,DamageSource.Utility) && shielded<8)
                {
                    shielded++;
                    Combat.Shield(owner,1);
                }
            }
        }
        void Strike(float front)
        {
            foreach(var c in Physics.OverlapBox(origin,new Vector3(front,Rules.WaveRadius+3,front),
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
                if(Mathf.Abs(angle)>Rules.WaveDegrees/2 || distance>front || distance>limit[i]) continue;
                float ground=origin.y+Elevation(angle,distance);
                target.y=ground+1.25f;
                point=c.ClosestPoint(new Vector3(point.x,target.y,point.z));
                if(point.y<ground-.5f || point.y>ground+3) continue;
                if(hp.godMode || hp.body.HasBuff(RoR2Content.Buffs.HiddenInvincibility) ||
                    hp.body.HasBuff(RoR2Content.Buffs.Immune)) continue;
                hits.Add(hp);
                pending.Enqueue(new Contact { Target=hp, Offset=point-hp.transform.position, Time=age });
                hp.body.AddTimedBuff(Plugin.Root,.5f);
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
