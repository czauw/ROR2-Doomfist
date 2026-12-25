using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using EntityStates;

namespace Doomfist
{
    public sealed class Cannon : ActionState
    {
        int seed;
        internal bool Ready => fixedAge*Rate>=.35f;
        public override void OnEnter()
        {
            base.OnEnter();
            F.NextRound=Time.fixedTime+.35f/Rate;
            F.ReloadAfter=Time.fixedTime+Rules.ReloadDelay;
            B.skillLocator.primary.rechargeStopwatch=0;
            B.SetAimTimer(1);
            var ray=GetAimRay();
            bool crit=NetworkServer.active && B.RollCrit();
            if(isAuthority) seed=Random.Range(0,int.MaxValue);
            var random=new System.Random(seed);
            var basis=Quaternion.LookRotation(ray.direction);
            var endpoints=new Vector3[Rules.Pellets];
            for(int i=0;i<endpoints.Length;i++)
            {
                Rules.PelletOffset(random,i,out float x,out float y);
                var direction=i==0?ray.direction:basis*new Vector3(x,y,1).normalized;
                float distance=Rules.CannonRange;
                if(Physics.Raycast(ray.origin,direction,out var wall,distance,Combat.World,Combat.Ignore))
                    distance=wall.distance;
                HealthComponent victim=null;
                foreach(var hit in Physics.RaycastAll(ray.origin,direction,distance,Combat.Targets,Combat.Include))
                {
                    var hp=Combat.Enemy(B,hit.collider);
                    if(!hp || hit.distance>distance) continue;
                    distance=hit.distance;
                    victim=hp;
                }
                endpoints[i]=ray.origin+direction*distance;
                if(NetworkServer.active && victim)
                    Combat.Hit(B,victim,endpoints[i],B.damage*Rules.Pellet(distance),.4f,crit,DamageSource.Primary);
            }
            A.Fire(endpoints,Rate);
        }
        public override void OnSerialize(NetworkWriter w) { base.OnSerialize(w); w.Write(seed); }
        public override void OnDeserialize(NetworkReader r) { base.OnDeserialize(r); seed=r.ReadInt32(); }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if(Ready) Finish();
        }
    }

    public sealed class Charge : ActionState
    {
        bool full;
        public override void OnEnter()
        {
            base.OnEnter();
            A.Stop();
            F.Charging=true;
            F.ChargeTime=0;
            B.MarkAllStatsDirty();
            A.BeginChargeAudio(Rate);
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            F.ChargeTime+=Dt*Rate;
            var dir=F.Flat;
            A.Charge(F.ChargeTime,dir);
            if(!full && F.ChargeTime>=1) { full=true; A.Sound("Ready",personal:true); }
            if(!isAuthority || outer.HasPendingState() || (inputBank.skill2.down && F.ChargeTime<1.3f)) return;
            outer.SetNextState(new Dash { direction=F.SuperPunch?GetAimRay().direction:dir, super=F.SuperPunch,
                fraction=Mathf.Clamp01(F.ChargeTime), blue=F.Blue });
        }
        public override void OnExit()
        {
            F.Charging=false;
            A.Stop();
            B.RecalculateStats();
            base.OnExit();
        }
    }

    public sealed class Dash : ActionState
    {
        internal Vector3 direction,origin;
        internal float fraction;
        internal bool blue,super;
        float movement,travel;
        Rules.Punch p;
        bool stopped,grounded,jumpCancel;
        Collider[] overlaps=new Collider[24];
        RaycastHit[] sweepHits=new RaycastHit[24];
        Vector3 position;
        const float Skin=.015f;
        static readonly System.Random impactRandom=new System.Random();
        public override void OnEnter()
        {
            base.OnEnter();
            if(NetworkServer.active) super=super && F.SuperPunch;
            F.DashBoost=super;
            direction=super ? direction.normalized : Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            if(direction.sqrMagnitude<.5f) direction=F.Flat;
            if(isAuthority)
            {
                // KCC has already simulated this tick but the visible Transform
                // can still be one step behind, especially on a fast airborne cast.
                origin=Motor.Motor.TransientPosition;
                movement=F.Movement;
                grounded=Motor.isGrounded;
            }
            position=origin;
            jumpCancel=isAuthority && inputBank.jump.justPressed;
            p=new Rules.Punch(blue,fraction,movement,super,B.attackSpeed);
            if(super) F.Store(true,false);
            F.Empower(false);
            F.Dashing=true;
            F.LockMotion();
            if(isAuthority) F.BeginDashDisplay(origin);
            A.Sound("2AF2DC",layer:super?"OverloadPunch":null);
            A.Dash(0,0,direction,blue,super);
        }
        // Step only while supported. A raised sweep checks the head and torso,
        // then a downward sphere sweep places the capsule on its new support.
        bool Terrain(ref float step,out float lift)
        {
            lift=0;
            var k=Motor.Motor;
            var a=position+k.CharacterTransformToCapsuleBottomHemi;
            var b=position+k.CharacterTransformToCapsuleTopHemi;
            float radius=Motor.capsuleRadius-Skin;
            bool wall=Physics.CapsuleCast(a,b,radius,direction,out var hit,step+Skin,Combat.World,Combat.Ignore);
            if(super)
            {
                if(!wall)
                {
                    // Keep a downward shot on a continuous ramp even when the
                    // next segment is slightly steeper than the aim direction.
                    if(!grounded || direction.y>0) { grounded=false; return false; }
                    var tip=a+direction*step;
                    if(!Physics.SphereCast(tip,radius,Vector3.down,out var below,Rules.StepDown+Skin,
                        Combat.World,Combat.Ignore) || !Rules.CanSkim(below.normal.y,Vector3.Dot(direction,below.normal)))
                    {
                        grounded=false;
                        return false;
                    }
                    if(direction.y<0) lift=Mathf.Min(0,Skin-below.distance);
                    return false;
                }
                bool ground=Rules.Walkable(hit.normal.y);
                bool slide=Rules.CanSkim(hit.normal.y,Vector3.Dot(direction,hit.normal));
                // Horizontal shots still climb walkable uphill grades. Preserve
                // the curb probe for a grounded capsule striking a step edge.
                bool stepEdge=grounded && !ground && direction.y>-.65f;
                if(!slide && !(ground && direction.y>=0) && !stepEdge)
                {
                    step=Mathf.Max(0,hit.distance-Skin);
                    return true;
                }
                grounded=true;
            }
            if(grounded)
            {
                float up=Rules.StepUp;
                if(Physics.CapsuleCast(a,b,radius,Vector3.up,out var roof,up+Skin,Combat.World,Combat.Ignore))
                    up=Mathf.Clamp(roof.distance-Skin,0,up);
                var offset=Vector3.up*up;
                if(!Physics.CapsuleCast(a+offset,b+offset,radius,direction,step+Skin,Combat.World,Combat.Ignore))
                {
                    var top=a+offset+direction*step;
                    if(Physics.SphereCast(top,radius,Vector3.down,out var floor,
                        up+Rules.StepDown+Skin,Combat.World,Combat.Ignore))
                    {
                        // At a square curb the sphere hits the corner before the
                        // center clears the riser. Check the tread just beyond it.
                        bool support=Rules.Walkable(floor.normal.y);
                        if(!support && floor.normal.y>0)
                        {
                            var probe=floor.point+direction*.025f;
                            probe.y=top.y-radius+.025f;
                            support=Physics.Raycast(probe,Vector3.down,out var tread,
                                up+Rules.StepDown+.05f,Combat.World,Combat.Ignore)
                                && Rules.Walkable(tread.normal.y)
                                && Mathf.Abs(tread.point.y-floor.point.y)<.06f;
                        }
                        if(support)
                        {
                            lift=Rules.GroundCorrection(super,up,floor.distance-Skin);
                            if(!super) return false;
                            // The cast extends by Skin. If only its margin touched
                            // the slope, this segment can complete without any lift.
                            if(lift<=0 && (hit.distance>=step || Rules.Walkable(hit.normal.y))) return false;
                            if(lift>0 && lift<=up+.0001f)
                            {
                                grounded=true;
                                return false;
                            }
                            lift=0;
                        }
                    }
                    else if(!wall) grounded=false; // Leaving a ledge preserves horizontal flight.
                }
            }
            if(wall) step=Mathf.Max(0,hit.distance-Skin);
            return wall;
        }

        HealthComponent Sweep(Vector3 center,Vector3 delta,out float fractionHit,out Vector3 contact)
        {
            float distance=delta.magnitude;
            fractionHit=1;
            HealthComponent first=null;
            contact=Vector3.zero;
            // Initial overlaps are excluded from a Unity sphere sweep.
            float nearest=float.PositiveInfinity;
            int count;
            while((count=Physics.OverlapSphereNonAlloc(center,p.Direct,overlaps,Combat.Targets,Combat.Include))==overlaps.Length)
                System.Array.Resize(ref overlaps,count*2);
            for(int i=0;i<count;i++)
            {
                var c=overlaps[i];
                var hp=Combat.Enemy(B,c);
                if(!hp) continue;
                var point=c.ClosestPoint(center);
                float d=(point-center).sqrMagnitude;
                if(d>=nearest || Vector3.Dot(point-center,direction)<-.05f || !Combat.Clear(center,point)) continue;
                nearest=d; first=hp; contact=point; fractionHit=0;
            }
            if(!first && distance>.00001f)
            {
                while((count=Physics.SphereCastNonAlloc(center,p.Direct,delta/distance,sweepHits,distance,
                    Combat.Targets,Combat.Include))==sweepHits.Length)
                    System.Array.Resize(ref sweepHits,count*2);
                for(int i=0;i<count;i++)
                {
                    var hit=sweepHits[i];
                    if(hit.distance>distance*fractionHit || hit.distance<=0) continue;
                    var hp=Combat.Enemy(B,hit.collider);
                    if(!hp || !Combat.Clear(center,hit.point)) continue;
                    first=hp; contact=hit.point; fractionHit=hit.distance/distance;
                }
            }
            return first;
        }

        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if(stopped || outer.HasPendingState()) return;
            if(isAuthority && (jumpCancel || inputBank.jump.justPressed))
            {
                jumpCancel=true;
                Finish();
                return;
            }
            float previousTravel=travel;
            float remaining=Mathf.Min(p.Speed*Dt,p.Distance-travel);
            var core=B.corePosition-transform.position;
            HealthComponent first=null;
            Vector3 contact=Vector3.zero;
            bool blocked=false;
            while(remaining>.00001f)
            {
                float step=Mathf.Min(remaining,Rules.DashSegment);
                blocked=Terrain(ref step,out float lift);
                var delta=direction*step+Vector3.up*lift;
                first=Sweep(position+core,delta,out float portion,out contact);
                position+=delta*portion;
                travel+=step*portion;
                remaining-=step;
                if(first || blocked) break;
            }
            if(isAuthority) F.PlaceDash(position);
            A.Dash(previousTravel/p.Distance,travel/p.Distance,direction,blue,super);
            if(!isAuthority || (!first && !blocked && travel<p.Distance-.0001f)) return;
            stopped=true;
            outer.SetNextState(new Impact {first=first?first.gameObject:null,contact=contact,direction=direction,
                fraction=fraction,blue=blue,super=super,blocked=blocked,
                sound=Rules.PunchSound(first,blocked,impactRandom)});
        }
        public override void ModifyNextState(EntityState next)
        {
            // Pass velocity with the state instead of testing clock equality.
            if(!stopped && next is Leap leap) leap.inherited=direction*p.Speed;
            stopped=stopped || next is Impact;
            base.ModifyNextState(next);
        }
        public override void OnExit()
        {
            F.EndDashDisplay();
            F.Dashing=false;
            var carry=stopped?Vector3.zero:direction*p.Speed;
            F.FreeMotion(carry);
            if(isAuthority && jumpCancel && !stopped && B.healthComponent.alive)
            {
                Motor.Motor.ForceUnground(.1f);
                Motor.jumpCount=Mathf.Max(1,Motor.jumpCount);
                Motor.velocity=carry+Vector3.up*B.jumpPower;
            }
            // Remote peers don't receive the local jump input. A follow-up skill
            // replaces this pose on entry, while a plain jump keeps it.
            if(!stopped) F.DashBoost=false;
            if(!stopped) A.RecoverPunch(false,direction);
            else A.Stop();
            base.OnExit();
        }
        public override void OnSerialize(NetworkWriter w)
        {
            base.OnSerialize(w);
            w.Write(origin); w.Write(direction); w.Write(fraction); w.Write(blue); w.Write(super); w.Write(movement); w.Write(grounded);
        }
        public override void OnDeserialize(NetworkReader r)
        {
            base.OnDeserialize(r);
            origin=r.ReadVector3(); direction=r.ReadVector3(); fraction=r.ReadSingle(); blue=r.ReadBoolean(); super=r.ReadBoolean(); movement=r.ReadSingle(); grounded=r.ReadBoolean();
        }
    }

    public sealed class Impact : ActionState
    {
        static readonly string[] Sounds={"2A8F7A","2A8F77","2A8F73","2B0F19","2B0EE4","2B09D8","2B0EE5"};
        internal int sound=-1;
        internal GameObject first;
        internal Vector3 contact,direction;
        internal bool blue,blocked,super;
        internal float fraction;
        public override void OnEnter()
        {
            base.OnEnter();
            if(NetworkServer.active) super=super && F.DashBoost;
            F.DashBoost=false;
            bool connected=first || blocked || sound>=0;
            if(super && connected)
            {
                // A wall stop has no hurtbox point. Trace the short gap from the capsule.
                var point=contact;
                if(!first && (sound>=3 || (sound<0 && blocked)))
                    point=Physics.Raycast(B.corePosition,direction,out var wall,2.5f,Combat.World,Combat.Ignore)
                        ? wall.point : B.corePosition+direction*.82f;
                A.PunchContact(point,direction);
            }
            A.RecoverPunch(connected,direction);
            if(sound>=0 && sound<Sounds.Length)
                A.Sound(Sounds[sound],layer:super?"OverloadContact":null);
            // Snapshot server stats once for every target and the delayed wall hits.
            if(first && NetworkServer.active) Combat.Crush(B,first.GetComponent<HealthComponent>(),contact,direction,
                new Rules.Punch(blue,fraction,F.Movement,super,B.attackSpeed));
            Finish();
        }
        public override void OnSerialize(NetworkWriter w)
        {
            base.OnSerialize(w);
            w.Write(first); w.Write(contact); w.Write(direction); w.Write(blue); w.Write(super); w.Write(blocked); w.Write(fraction); w.Write((byte)(sound+1));
        }
        public override void OnDeserialize(NetworkReader r)
        {
            base.OnDeserialize(r);
            first=r.ReadGameObject(); contact=r.ReadVector3(); direction=r.ReadVector3(); blue=r.ReadBoolean(); super=r.ReadBoolean(); blocked=r.ReadBoolean(); fraction=r.ReadSingle(); sound=r.ReadByte()-1;
        }
    }
}
