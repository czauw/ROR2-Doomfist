using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using RoR2;

namespace Doomfist
{
    internal static class Combat
    {
        internal static int World => LayerIndex.world.mask;
        internal static int Targets => LayerIndex.entityPrecise.mask;
        internal const QueryTriggerInteraction Ignore = QueryTriggerInteraction.Ignore;
        internal const QueryTriggerInteraction Include = QueryTriggerInteraction.Collide;
        internal static HealthComponent Enemy(CharacterBody owner,Collider c)
        {
            if(!c || !c.TryGetComponent(out HurtBox hb)) return null;
            var hp=hb.healthComponent;
            return hp && hp.alive && hp.body && hp.body!=owner && hp.body.teamComponent &&
                hp.body.teamComponent.teamIndex!=owner.teamComponent.teamIndex &&
                hp.body.teamComponent.teamIndex!=TeamIndex.Neutral ? hp:null;
        }
        internal static bool Clear(Vector3 start,Vector3 end) => !Physics.Linecast(start,end,World,Ignore);

        internal static bool Hit(CharacterBody owner,HealthComponent target,Vector3 point,float damage,
            float proc,bool critical,DamageSource source)
        {
            if(!NetworkServer.active || !target || !target.alive || !owner) return false;
            var info=new DamageInfo {attacker=owner.gameObject,position=point,damage=damage,
                procCoefficient=proc,crit=critical,damageType=source,damageColorIndex=DamageColorIndex.Default};
            target.TakeDamage(info);
            if(info.rejected) return false;
            GlobalEventManager.instance.OnHitEnemy(info,target.gameObject);
            GlobalEventManager.instance.OnHitAll(info,target.gameObject);
            return true;
        }
        internal static void Shield(CharacterBody owner,int count)
        {
            if(NetworkServer.active && owner && owner.healthComponent.alive && count>0)
                owner.healthComponent.AddBarrier(owner.maxHealth*Rules.Barrier(count));
        }
        internal static void Stun(HealthComponent hp,float seconds,bool extend=false)
        {
            if(!hp || !hp.alive || !hp.TryGetComponent(out SetStateOnHurt hurt) || !hurt.canBeStunned) return;
            if(extend) hurt.OverrideStun(seconds);
            else hurt.SetStun(seconds);
        }

        internal static void Crush(CharacterBody owner,HealthComponent first,Vector3 contact,Vector3 dir,Rules.Punch p)
        {
            var right=Vector3.Cross(Vector3.up,dir);
            var rotation=Quaternion.LookRotation(dir);
            if(!NetworkServer.active) return;
            var enemies=new Dictionary<HealthComponent,Vector3>();
            if(first && first.alive) enemies[first]=contact;
            var center=contact+dir*(p.Length/2);
            var extents=new Vector3(p.EndWidth/2,p.Height,p.Length/2);
            foreach(var c in Physics.OverlapBox(center,extents,rotation,Targets,Include))
            {
                var hp=Enemy(owner,c);
                if(!hp || enemies.ContainsKey(hp)) continue;
                var point=c.ClosestPoint(contact+dir*Mathf.Clamp(Vector3.Dot(c.bounds.center-contact,dir),0,p.Length));
                var d=point-contact;
                if(p.Contains(Vector3.Dot(d,right),d.y,Vector3.Dot(d,dir)) && Clear(contact,point))
                    enemies[hp]=point;
            }
            var rewards=new PunchRewards();
            bool crit=owner.RollCrit();
            float damage=owner.damage;
            foreach(var pair in enemies)
            {
                var hp=pair.Key;
                if(!hp || !hp.alive || !hp.body || hp.godMode ||
                    hp.body.HasBuff(RoR2Content.Buffs.HiddenInvincibility) ||
                    hp.body.HasBuff(RoR2Content.Buffs.Immune)) continue;
                Stun(hp,p.Stun);
                var b=hp.body;
                bool fixedTarget=b.isBoss || b.hullClassification==HullClassification.Golem ||
                    b.hullClassification==HullClassification.BeetleQueen ||
                    (b.bodyFlags&CharacterBody.BodyFlags.Unmovable)!=0;
                var knock=hp.gameObject.AddComponent<Knock>();
                knock.Begin(owner,hp,dir,p,crit,fixedTarget,pair.Value,damage,rewards);
            }
        }

        internal static void Meteor(CharacterBody owner,Vector3 point)
        {
            if(!NetworkServer.active) return;
            var center=point+Vector3.up*.5f;
            var nearest=new Dictionary<HealthComponent,Vector3>();
            foreach(var c in Physics.OverlapSphere(center,Rules.Outer,Targets,Include))
            {
                var hp=Enemy(owner,c);
                if(!hp) continue;
                var p=c.ClosestPoint(center);
                if((p-center).sqrMagnitude>Rules.Outer*Rules.Outer || !Clear(center,p)) continue;
                if(!nearest.TryGetValue(hp,out var old) || (old-center).sqrMagnitude>(p-center).sqrMagnitude)
                    nearest[hp]=p;
            }
            int count=0;
            bool crit=owner.RollCrit();
            foreach(var pair in nearest)
            {
                float distance=Vector3.Distance(center,pair.Value);
                if(!Hit(owner,pair.Key,pair.Value,owner.damage*Rules.Meteor(distance),1,crit,DamageSource.Special)) continue;
                count++;
                if(pair.Key && pair.Key.alive)
                    pair.Key.body.AddTimedBuff(distance<=Rules.Inner?Plugin.HeavySlow:Plugin.Slow,3);
            }
            Shield(owner,count);
        }
    }

    // Separate victim timers share one barrier limit for the whole punch.
    internal sealed class PunchRewards
    {
        int count;
        internal void Grant(CharacterBody owner)
        {
            if(count>=8) return;
            count++;
            Combat.Shield(owner,1);
        }
    }

    internal sealed class Knock : MonoBehaviour
    {
        CharacterBody owner;
        HealthComponent hp;
        Rules.Punch p;
        Rules.PunchTiming timing;
        PunchRewards rewards;
        bool crit,fixedTarget;
        Vector3 dir,start,offset;
        float damage,radius;
        double began;
        CharacterMotor motor;
        Rigidbody rb;
        internal void Begin(CharacterBody source,HealthComponent victim,Vector3 direction,Rules.Punch punch,
            bool critical,bool immovable,Vector3 point,float power,PunchRewards shared)
        {
            owner=source; hp=victim; dir=direction; p=punch; crit=critical;
            rewards=shared;
            damage=power;
            began=Time.fixedTimeAsDouble;
            offset=point-hp.transform.position;
            motor=hp.body.characterMotor;
            rb=hp.GetComponent<Rigidbody>();
            start=hp.body.corePosition;
            radius=Mathf.Max(.1f,motor?motor.capsuleRadius:hp.body.radius);
            fixedTarget=immovable || (!motor && (!rb || rb.isKinematic));
            if(fixedTarget) return;
            if(motor) motor.Motor.ForceUnground(.1f);
            Push(p.Knock);
            // Include targets already touching the wall at the moment of impact.
            CheckWall(start,0,0);
        }
        void Push(float speed)
        {
            if(motor) motor.velocity=dir*speed+Vector3.up*motor.velocity.y;
            else if(rb && !rb.isKinematic) rb.velocity=dir*speed+Vector3.up*rb.velocity.y;
        }
        void End()
        {
            enabled=false;
            Destroy(this);
        }
        bool Valid() => NetworkServer.active && owner && hp && hp.alive && hp.body &&
            owner.teamComponent && hp.body.teamComponent &&
            hp.body.teamComponent.teamIndex!=owner.teamComponent.teamIndex &&
            hp.body.teamComponent.teamIndex!=TeamIndex.Neutral;
        void Direct(float age,bool wall)
        {
            if(!timing.TakeDirect(age,wall)) return;
            if(Combat.Hit(owner,hp,hp.transform.position+offset,damage*p.Damage,1,crit,DamageSource.Secondary))
                rewards.Grant(owner);
        }
        void FixedUpdate()
        {
            if(!Valid()) { End(); return; }
            float age=(float)(Time.fixedTimeAsDouble-began);
            // Bosses and other anchored targets retain their existing wall bonus,
            // but a virtual wall must not bypass the normal damage delay.
            if(fixedTarget)
            {
                if(age+.000001f>=Rules.PunchDelay) Wall(start,age);
                return;
            }
            var pos=hp.body.corePosition;
            float remaining=Mathf.Min(p.KnockDistance-Vector3.Dot(pos-start,dir),p.Knock*(Rules.WallWindow-age));
            float step=Mathf.Clamp(remaining,0,p.Knock*Time.fixedDeltaTime);
            if((motor || rb) && CheckWall(pos,step,age)) return;
            Direct(age,false);
            if(!Valid()) { End(); return; }
            if(remaining<=0 || (!motor && !rb))
            {
                Push(0);
                if(age+.000001f>=Rules.PunchDelay) End();
                return;
            }
            Push(step/Time.fixedDeltaTime);
        }
        bool CheckWall(Vector3 pos,float step,float age)
        {
            if(!Physics.SphereCast(pos,radius*.97f,dir,out var wall,step+.03f,Combat.World,Combat.Ignore) ||
                wall.normal.y>=Mathf.Cos(50*Mathf.Deg2Rad) || -Vector3.Dot(dir,wall.normal)*p.Knock<5) return false;
            Push(0);
            Wall(wall.point,age);
            return true;
        }
        void Wall(Vector3 point,float age)
        {
            if(!timing.TakeWall()) return;
            End();
            Combat.Stun(hp,Mathf.Max(0,p.Stun-age)+p.Extra,true);
            Direct(age,true);
            if(Valid()) Combat.Hit(owner,hp,point,damage*p.Wall,.5f,crit,DamageSource.Secondary);
        }
    }
}
