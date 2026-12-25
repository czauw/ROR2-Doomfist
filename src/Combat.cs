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
        internal static void SlamDebuffs(CharacterBody target)
        {
            if(!NetworkServer.active || !target || !target.healthComponent || !target.healthComponent.alive) return;
            Refresh(Plugin.SlamArmor);
            Refresh(Plugin.SlamSlow);
            void Refresh(BuffDef buff)
            {
                if(target.HasBuff(buff)) target.SetTimedBuffDurationIfPresent(buff,Rules.SlamDebuffDuration,true);
                else target.AddTimedBuff(buff,Rules.SlamDebuffDuration);
            }
        }
        internal static void Stun(HealthComponent hp,float seconds,bool extend=false)
        {
            if(!hp || !hp.alive || !hp.TryGetComponent(out SetStateOnHurt hurt) || !hurt.canBeStunned) return;
            if(extend) hurt.OverrideStun(seconds);
            else hurt.SetStun(seconds);
        }

        internal static void Crush(CharacterBody owner,HealthComponent first,Vector3 contact,Vector3 dir,Rules.Punch p)
        {
            var rotation=Quaternion.LookRotation(dir,Mathf.Abs(dir.y)>.9999f?Vector3.forward:Vector3.up);
            var local=Quaternion.Inverse(rotation);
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
                var d=local*(point-contact);
                if(p.Contains(d.x,d.y,d.z) && Clear(contact,point))
                    enemies[hp]=point;
            }
            var rewards=new PunchRewards();
            bool crit=p.Overcharged ? owner.master && Util.CheckRoll(Rules.SuperPunchCrit(owner.crit),owner.master) : owner.RollCrit();
            float damage=owner.damage;
            foreach(var pair in enemies)
            {
                var hp=pair.Key;
                if(!hp || !hp.alive || !hp.body) continue;
                // Send every super hit through the game's server-side stun path.
                // Eligibility for forced movement and damage is evaluated separately.
                if(p.Overcharged) SetStateOnHurt.SetStunOnObject(hp.gameObject,p.Stun);
                if(hp.godMode ||
                    hp.body.HasBuff(RoR2Content.Buffs.HiddenInvincibility) ||
                    hp.body.HasBuff(RoR2Content.Buffs.Immune)) continue;
                var b=hp.body;
                bool story=StoryBoss(b);
                bool boss=b.isBoss || b.isChampion || story;
                bool large=b.isBoss || b.hullClassification==HullClassification.Golem ||
                    b.hullClassification==HullClassification.BeetleQueen;
                bool teleporter=boss && TeleporterInteraction.instance && TeleporterInteraction.instance.bossGroup &&
                    BossGroup.FindBossGroup(b)==TeleporterInteraction.instance.bossGroup;
                bool scripted=boss && Scripted(b);
                if(!p.Overcharged && !scripted) Stun(hp,p.Stun);
                bool anchored=(b.bodyFlags&CharacterBody.BodyFlags.Unmovable)!=0 ||
                    scripted || (hp.TryGetComponent(out Fighter fighter) && fighter.Guarding);
                float scale=Rules.KnockScale(p.Overcharged,anchored,large,teleporter,story);
                var knock=hp.gameObject.AddComponent<Knock>();
                knock.Begin(owner,hp,dir,p,crit,scale,boss,pair.Value,damage,rewards);
            }
        }

        static bool StoryBoss(CharacterBody b)
        {
            string id=b.baseNameToken ?? "";
            return id.StartsWith("BROTHER_") || id.StartsWith("BROTHERBODY_") || id.StartsWith("BROTHERHURT_") ||
                id.StartsWith("VOIDRAIDCRAB") || id.StartsWith("FALSESONBOSS") ||
                id.StartsWith("SOLUSWING") || id.StartsWith("SOLUSHEART") ||
                id.StartsWith("SCAVLUNAR") || id.StartsWith("GOLDSHORETITAN_") || id.StartsWith("TITANGOLD_");
        }

        internal static bool Scripted(CharacterBody body)
        {
            if(body.isTeleporting || body.hasUntargetableBuff || body.HasBuff(RoR2Content.Buffs.HiddenInvincibility) ||
                body.HasBuff(RoR2Content.Buffs.Immune) || body.HasBuff(RoR2Content.Buffs.ImmuneToPhysicsForces) ||
                (body.bodyFlags&CharacterBody.BodyFlags.Unmovable)!=0) return true;
            var machine=EntityStateMachine.FindByCustomName(body.gameObject,"Body");
            var state=machine ? machine.state : null;
            if(state==null) return false;
            string name=state.GetType().Name;
            return state.GetMinimumInterruptPriority()>=EntityStates.InterruptPriority.Frozen ||
                name.Contains("Spawn") || name.Contains("Intro") || name.Contains("Transition") ||
                name.Contains("Phase") || name.Contains("Teleport") || name.Contains("Steal") ||
                name.Contains("Reenter") || name.Contains("Escape") || name.Contains("Death");
        }

        internal static void Meteor(CharacterBody owner,Vector3 point,float movement)
        {
            if(!NetworkServer.active) return;
            // Snapshot once at impact so on-hit buffs cannot change later targets.
            float damage=owner.damage*Rules.MeteorScale(owner.attackSpeed,movement);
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
                if(!Hit(owner,pair.Key,pair.Value,damage*Rules.Meteor(distance),1,crit,DamageSource.Special)) continue;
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
        bool crit,fixedTarget,protect,halted;
        float speed,distance;
        MapZone[] boundaries;
        Vector3 dir,start,offset;
        float damage,radius;
        double began;
        CharacterMotor motor;
        Rigidbody rb;
        internal void Begin(CharacterBody source,HealthComponent victim,Vector3 direction,Rules.Punch punch,
            bool critical,float scale,bool boss,Vector3 point,float power,PunchRewards shared)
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
            speed=p.Knock*scale;
            distance=p.KnockDistance*scale;
            protect=boss && p.Overcharged;
            fixedTarget=scale==0 || (motor ? !motor.Motor || !motor.Motor.enabled : !rb || rb.isKinematic);
            if(fixedTarget) return;
            if(protect)
            {
                boundaries=UnityEngine.Object.FindObjectsOfType<MapZone>();
                halted=!Safe(start,speed*Time.fixedDeltaTime);
                if(halted) return;
            }
            if(motor) motor.Motor.ForceUnground(.1f);
            Push(speed);
            // Include targets already touching the wall at the moment of impact.
            CheckWall(start,0,0);
        }
        bool Safe(Vector3 pos,float step)
        {
            // Probe ahead of the next tick, including the target's leading edge.
            var to=pos+dir*(step+radius+.25f);
            foreach(var zone in boundaries)
            {
                if(!zone || !zone.isActiveAndEnabled || !zone.IsOutOfBoundsMapZone()) continue;
                if(zone.triggerType==MapZone.TriggerType.TriggerExit)
                {
                    if(zone.IsPointInsideMapZone(pos) && !zone.IsPointInsideMapZone(to)) return false;
                }
                else if(zone.IsPointInsideMapZone(to) || zone.Raycast(new Ray(pos,dir),step+radius+.25f,out _)) return false;
            }
            float offset=hp.body.corePosition.y-hp.body.footPosition.y;
            float depth=Mathf.Max(6,offset+4);
            if(hp.body.isFlying || hp.body.isFlier) depth+=70;
            return Physics.Raycast(to+Vector3.up,Vector3.down,depth,Combat.World,Combat.Ignore);
        }
        void Push(float speed)
        {
            if(p.Overcharged)
            {
                if(motor) motor.velocity=dir*speed;
                else if(rb && !rb.isKinematic) rb.velocity=dir*speed;
                return;
            }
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
            float remaining=Mathf.Min(distance-Vector3.Dot(pos-start,dir),speed*(Rules.WallWindow-age));
            float step=Mathf.Clamp(remaining,0,speed*Time.fixedDeltaTime);
            if(!halted && protect)
            {
                if(Combat.Scripted(hp.body)) { Push(0); halted=true; }
                else if(!Safe(pos,Mathf.Max(step,speed*Time.fixedDeltaTime))) { Push(0); halted=true; }
            }
            if(halted)
            {
                if(age+.000001f>=Rules.PunchDelay) { Direct(age,false); End(); }
                return;
            }
            // A carried last tick can extend past the timer's fractional step.
            float sweep=p.Overcharged && remaining>0 ? speed*Time.fixedDeltaTime : step;
            if((motor || rb) && CheckWall(pos,sweep,age)) return;
            Direct(age,false);
            if(!Valid()) { End(); return; }
            if(remaining<=0 || (!motor && !rb))
            {
                // Release the current velocity to the motor, including its vertical
                // component. Never write a zero final step for an overcharged hit.
                if(!p.Overcharged) Push(0);
                if(age+.000001f>=Rules.PunchDelay) End();
                return;
            }
            // A fractional last tick must not erase the outgoing momentum.
            Push(p.Overcharged ? speed : step/Time.fixedDeltaTime);
        }
        bool CheckWall(Vector3 pos,float step,float age)
        {
            if(!Physics.SphereCast(pos,radius*.97f,dir,out var wall,step+.03f,Combat.World,Combat.Ignore) ||
                wall.normal.y>=Mathf.Cos(50*Mathf.Deg2Rad) || -Vector3.Dot(dir,wall.normal)*speed<5) return false;
            if(p.Overcharged)
            {
                // The predictive sweep can fire before the physics collision.
                // Keep tangential motion but discard the inward component.
                var v=motor?motor.velocity:rb.velocity;
                v-=wall.normal*Mathf.Min(0,Vector3.Dot(v,wall.normal));
                if(motor) motor.velocity=v;
                else if(!rb.isKinematic) rb.velocity=v;
            }
            else Push(0);
            Wall(wall.point,age);
            return true;
        }
        void Wall(Vector3 point,float age)
        {
            if(!timing.TakeWall()) return;
            End();
            float stun=Mathf.Max(0,p.Stun-age)+p.Extra;
            if(p.Overcharged) SetStateOnHurt.SetStunOnObject(hp.gameObject,stun);
            else Combat.Stun(hp,stun,true);
            Direct(age,true);
            if(Valid()) Combat.Hit(owner,hp,point,damage*p.Wall,.5f,crit,DamageSource.Secondary);
        }
    }
}
