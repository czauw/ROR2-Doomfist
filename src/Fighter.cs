using System;
using System.Reflection;
using HarmonyLib;
using RoR2;
using UnityEngine;
using UnityEngine.Networking;
using EntityStates;

namespace Doomfist
{
    // Per-master memory survives ordinary stage changes.
    internal sealed class Reserve : MonoBehaviour { internal bool Power,Punch,Leap; }

    // KCC runs at -100. Present the interpolated pose before the default-order
    // camera and character model read the same transform in LateUpdate.
    [DefaultExecutionOrder(-50)]
    internal sealed partial class Fighter : MonoBehaviour
    {
        internal CharacterBody Body;
        internal Actor Actor;
        internal bool DashBoost,LeapBoost;
        internal bool Charging, Dashing, Striking, Aiming, Hidden, Leaping;
        internal float Grace, ChargeTime, NextRound, ReloadAfter, AimRemaining;
        internal Vector3 Forward, AirVelocity;
        internal bool Blue => Body && Body.HasBuff(Plugin.Power);
        internal bool Locked => Dashing || Striking;
        internal Vector3 Flat
        {
            get
            {
                var v = Body.inputBank.aimDirection;
                v.y=0;
                if(v.sqrMagnitude>.0001f) Forward=v.normalized;
                return Forward;
            }
        }
        internal float Movement => Body.moveSpeed / (7 * (Body.isSprinting ? Body.sprintingSpeedMultiplier : 1));
        Reserve reserve;
        bool motorWasOn,interpolateDash;
        Rules.DashSamples<Vector3> dash;
        internal Ray Aim => new Ray(Body.aimOrigin,Body.inputBank.aimDirection);
        void Awake()
        {
            Body=GetComponent<CharacterBody>();
            Forward=transform.forward;
            var model=GetComponent<ModelLocator>().modelTransform;
            Actor=Assets.Child(model,"E729").gameObject.AddComponent<Actor>();
            Actor.Bind(this);
        }

        void Start()
        {
            if (!NetworkServer.active || !Body.master) return;
            reserve=Body.master.GetComponent<Reserve>() ?? Body.master.gameObject.AddComponent<Reserve>();
            if(reserve.Power) Empower(true);
            if(reserve.Punch) Store(true,true);
            if(reserve.Leap) Store(false,true);
        }
        internal void Empower(bool value)
        {
            if(!NetworkServer.active) return;
            if(reserve) reserve.Power=value;
            Body.SetBuffCount(Plugin.Power.buffIndex,value?1:0);
        }
        internal void LockMotion()
        {
            var motor=Body.characterMotor;
            motorWasOn=motor.Motor.enabled;
            motor.Motor.enabled=false;
            motor.velocity=Vector3.zero;
            motor.rootMotion=Vector3.zero;
        }
        internal void Place(Vector3 position)
        {
            Body.characterMotor.Motor.SetPosition(position,true);
            Body.characterMotor.velocity=Vector3.zero;
        }
        internal void BeginDashDisplay(Vector3 origin)
        {
            dash.Begin(Time.fixedTimeAsDouble,transform.position,origin);
            Place(origin);
            interpolateDash=true;
        }
        internal void PlaceDash(Vector3 to)
        {
            dash.Push(Time.fixedTimeAsDouble,to);
            Place(to);
        }
        internal float TickAlpha => Rules.FrameFraction(Time.timeAsDouble,Time.fixedTimeAsDouble,Time.fixedDeltaTime);
        internal Vector3 DisplayOffset { get; private set; }
        CameraTargetParams viewParams;
        Transform pivot,originalPivot;
        Vector3 shown,previousSpeed;
        bool tracking;

        void ResetFollow()
        {
            if(viewParams && pivot && viewParams.cameraPivotTransform==pivot)
                viewParams.cameraPivotTransform=originalPivot;
            tracking=false;
            DisplayOffset=Vector3.zero;
        }
        void LateUpdate()
        {
            PresentMovement();
            var motor=Body ? Body.characterMotor : null;
            if(!motor || !Body.hasEffectiveAuthority || Striking || !Body.healthComponent ||
                !Body.healthComponent.alive || (!interpolateDash && (!motor.Motor || !motor.Motor.enabled)))
            {
                ResetFollow();
                return;
            }
            float dt=Time.deltaTime;
            bool air=interpolateDash || !motor.isGrounded;
            if(!air && !tracking) return;
            if(!viewParams) viewParams=GetComponent<CameraTargetParams>();
            if(!viewParams || dt>.08f || Time.fixedDeltaTime<=0)
            {
                ResetFollow();
                return;
            }
            if(!pivot)
            {
                pivot=new GameObject("E729 Air Follow").transform;
                pivot.SetParent(transform,false);
            }
            if(viewParams.cameraPivotTransform!=pivot)
            {
                originalPivot=viewParams.cameraPivotTransform;
                viewParams.cameraPivotTransform=pivot;
                tracking=false;
            }
            // Filter brief positional errors without lagging behind steady flight.
            var raw=transform.position;
            var speed=interpolateDash ? (dash.To-dash.From)/Time.fixedDeltaTime : motor.velocity;
            if(!tracking)
            {
                shown=raw;
                previousSpeed=speed;
                tracking=true;
                DisplayOffset=Vector3.zero;
            }
            else if(dt>0)
            {
                float weight=Rules.FollowWeight(dt);
                var error=shown+previousSpeed*dt-raw;
                if(!air) DisplayOffset*=weight;
                else if(error.sqrMagnitude>1.44f) DisplayOffset=Vector3.zero;
                else DisplayOffset=Vector3.ClampMagnitude(error*weight,.4f);
                shown=raw+DisplayOffset;
                previousSpeed=speed;
            }
            if(!air && DisplayOffset.sqrMagnitude<.000001f)
            {
                ResetFollow();
                return;
            }
            pivot.position=(originalPivot ? originalPivot.position : raw)+DisplayOffset;
        }
        void PresentMovement()
        {
            if(interpolateDash)
            {
                transform.position=Vector3.Lerp(dash.From,dash.To,TickAlpha);
                return;
            }
            // Native interpolation subtracts two float clocks. At high speed
            // after long runs the rounding error can become visible. Only
            // refine the local airborne pose if it still matches KCC's sample.
            if(!Body || !Body.hasEffectiveAuthority || Striking) return;
            var motor=Body.characterMotor;
            if(!motor || motor.isGrounded || !motor.Motor || !motor.Motor.enabled) return;
            var k=motor.Motor;
            var from=k.InitialTickPosition;
            var to=k.TransientPosition;
            float step=Time.fixedDeltaTime;
            if(step<=0 || (to-from).sqrMagnitude<400*step*step) return;
            float native=Mathf.Clamp01((Time.time-Time.fixedTime)/step);
            float alpha=TickAlpha;
            if(Mathf.Abs(native-alpha)<.0001f ||
                (transform.position-Vector3.Lerp(from,to,native)).sqrMagnitude>.000001f) return;
            transform.position=Vector3.Lerp(from,to,alpha);
        }
        internal void EndDashDisplay()
        {
            if(!interpolateDash) return;
            transform.position=dash.Latest;
            // Re-enable the motor with the outgoing segment intact. Its next
            // pre-simulation pass will use the exact physical endpoint.
            if(Body && Body.characterMotor && Body.characterMotor.Motor)
                Body.characterMotor.Motor.InitialTickPosition=dash.Handoff(Time.fixedTimeAsDouble);
            interpolateDash=false;
        }
        internal void FreeMotion(Vector3 velocity)
        {
            var motor=Body.characterMotor;
            motor.Motor.enabled=motorWasOn;
            motor.velocity=velocity;
        }
        internal void Strike(bool value)
        {
            if(Striking==value) return;
            Striking=value;
            if(value) LockMotion();
            else
            {
                // The native button stays claimed until PushState(false), including
                // presses made during the warning or descent just before landing.
                if(Body.hasEffectiveAuthority && Body.inputBank && Body.inputBank.skill2.down)
                    Body.inputBank.skill2.hasPressBeenClaimed=true;
                FreeMotion(Vector3.zero);
                Hidden=Aiming=false;
                Body.MarkAllStatsDirty();
            }
            if(!NetworkServer.active) return;
            if(value)
            {
                CleanseSystem.CleanseBodyServer(Body,true,false,false,true,true,false);
                Body.AddBuff(RoR2Content.Buffs.HiddenInvincibility);
                Body.AddBuff(DLC3Content.Buffs.Untargetable);
                DropTargets();
            }
            else
            {
                Body.RemoveBuff(RoR2Content.Buffs.HiddenInvincibility);
                Body.RemoveBuff(DLC3Content.Buffs.Untargetable);
            }
        }
        void DropTargets()
        {
            foreach(var master in CharacterMaster.readOnlyInstancesList)
                if(master && master.AiComponents!=null)
                    foreach(var ai in master.AiComponents)
                        if(ai && ai.currentEnemy.gameObject==gameObject)
                        {
                            ai.currentEnemy.Reset();
                            ai.enemyAttention=0;
                        }
        }
        void FixedUpdate()
        {
            if(interpolateDash) transform.position=dash.Latest;
            SyncBlock();
            if(Grace>0)
            {
                Grace-=Time.fixedDeltaTime;
                if(Body.characterMotor.isGrounded) Grace=0;
            }
            if(Striking && NetworkServer.active) DropTargets();
            if(reserve && Body.healthComponent && !Body.healthComponent.alive) reserve.Power=reserve.Punch=reserve.Leap=false;
        }
        void OnDisable()
        {
            ResetFollow();
            EndDashDisplay();
            if(Body && Body.healthComponent && !Body.healthComponent.alive && reserve) reserve.Power=reserve.Punch=reserve.Leap=false;
            if(Body && Body.characterMotor && Striking) Strike(false);
        }

    }

    internal static class Hooks
    {
        static readonly Action<CharacterBody,float> SetSpeed = Setter("moveSpeed");
        static readonly Action<CharacterBody,float> SetRegen = Setter("regen");
        static readonly Action<CharacterBody,float> SetArmor = Setter("armor");
        static Action<CharacterBody,float> Setter(string property) =>
            (Action<CharacterBody,float>)Delegate.CreateDelegate(typeof(Action<CharacterBody,float>),
                AccessTools.PropertySetter(typeof(CharacterBody),property));

        internal static void Install(Harmony h)
        {
            void Before(Type t,string method,string handler,Type[] args=null)
            {
                h.Patch(AccessTools.Method(t,method,args),prefix:new HarmonyMethod(typeof(Hooks),handler));
            }
            h.Patch(AccessTools.Method(typeof(RoR2.CameraModes.CameraModeBase),"ApplyLookInput"),
                postfix:new HarmonyMethod(typeof(Meteor),nameof(Meteor.ReadLook)));
            h.Patch(AccessTools.Method(typeof(RoR2.UI.CrosshairManager),"UpdateCrosshair"),
                postfix:new HarmonyMethod(typeof(FistHud),nameof(FistHud.Sync)));
            Before(typeof(HealthComponent),"TakeDamage",nameof(Damage));
            h.Patch(AccessTools.Method(typeof(HealthComponent),"TakeDamageProcess"),
                prefix:new HarmonyMethod(typeof(Hooks),nameof(Process)),
                postfix:new HarmonyMethod(typeof(Hooks),nameof(CountHit)));
            Before(typeof(CharacterMotor),"ApplyForceImpulse",nameof(AllowForce));
            foreach(string method in new[]{"SetStun","OverrideStun","SetPain","SetFrozen","SetShock",
                "SetImmobilize","SetMidasTouchFrozen","SetTaunt"})
            {
                Before(typeof(SetStateOnHurt),method,nameof(AllowControl));
                Before(typeof(SetStateOnHurt),method+"Internal",nameof(AllowControl));
            }
            Before(typeof(HealthComponent),"Suicide",nameof(Suicide),
                new[]{typeof(GameObject),typeof(GameObject),typeof(DamageTypeCombo)});
            Before(typeof(CharacterBody),"SetBuffCount",nameof(Buffs));
            Before(typeof(CharacterBody),"AddTimedBuffInternal",nameof(AllowTimed));
            Before(typeof(DotController),"InflictDot",nameof(Dot),new[]{typeof(InflictDotInfo).MakeByRefType()});
            Before(typeof(CharacterMotor),"PreMove",nameof(Move));
            Before(typeof(EntityStateMachine),"SetInterruptState",nameof(Interrupt));
            h.Patch(AccessTools.Method(typeof(CharacterBody),"RecalculateStats"),postfix:new HarmonyMethod(typeof(Hooks),nameof(Stats)));
        }
        static bool Damage(HealthComponent __instance,DamageInfo __0)
        {
            if(!__instance.TryGetComponent(out Fighter f)) return true;
            if(f.Striking || ((f.Leaping || f.Grace>0) && (__0.damageType.damageType & DamageType.FallDamage)!=0))
            {
                __0.rejected=true;
                return false;
            }
            if(f.Dashing) __0.force=Vector3.zero;
            return true;
        }
        static bool AllowForce(CharacterMotor __instance) => !__instance.TryGetComponent(out Fighter f) || !f.Guarding;
        static bool AllowControl(SetStateOnHurt __instance) => !__instance.TryGetComponent(out Fighter f) || !f.Guarding;
        static bool Process(HealthComponent __instance,DamageInfo __0,out float __state)
        {
            __state=0;
            if(!Damage(__instance,__0)) return false;
            if(!NetworkServer.active || !__instance.TryGetComponent(out Fighter f) || !f.Guarding ||
                __0.rejected || __instance.godMode || f.Body.HasBuff(DLC2Content.Buffs.HiddenRejectAllDamage)) return true;
            __0.force=Vector3.zero;
            var source=__0.attacker ? __0.attacker.transform.position : __0.position;
            var delta=source-f.Body.corePosition;
            __state=__0.damage;
            __0.damage*=Rules.GuardFactor(Vector3.Dot(delta,f.Flat));
            return true;
        }
        static void CountHit(HealthComponent __instance,DamageInfo __0,float __state)
        {
            if(__state>0 && !__0.rejected && __instance.alive && __instance.TryGetComponent(out Fighter f))
                f.ChargeGuard(__state);
        }
        static bool Suicide(HealthComponent __instance) => !__instance.TryGetComponent(out Fighter f) || !f.Striking;
        static bool Dot(ref InflictDotInfo __0) => !__0.victimObject || !__0.victimObject.TryGetComponent(out Fighter f) || !f.Striking;
        static bool AllowTimed(CharacterBody __instance,BuffDef __0) =>
            !__instance.TryGetComponent(out Fighter f) || !f.Guarding || !Fighter.IsControl(__0);
        static bool Buffs(CharacterBody __instance,BuffIndex __0,int __1) =>
            !__instance.TryGetComponent(out Fighter f) || (!f.Striking && !f.Guarding) ||
            __1<=__instance.GetBuffCount(__0) ||
            !(f.Striking ? BuffCatalog.GetBuffDef(__0).isDebuff : Fighter.IsControl(BuffCatalog.GetBuffDef(__0)));
        static bool Interrupt(EntityStateMachine __instance, InterruptPriority __1)
        {
            if(__1==InterruptPriority.Skill || __1<InterruptPriority.Pain || !__instance.TryGetComponent(out Fighter f) || (!f.Locked && !f.Guarding)) return true;
            return __1>=InterruptPriority.Death && !f.Striking;
        }
        static bool Move(CharacterMotor __instance)
        {
            if(!__instance.TryGetComponent(out Fighter f)) return true;
            if(f.Locked) return false;
            if(!f.Leaping) return true;
            __instance.velocity=f.AirVelocity;
            return false;
        }
        static void Stats(CharacterBody __instance)
        {
            var b=__instance;
            if(!b || !Plugin.Root || Plugin.Root.buffIndex==BuffIndex.None) return;
            float speed=b.HasBuff(Plugin.Root)?0:b.HasBuff(Plugin.HeavySlow)?.2f:b.HasBuff(Plugin.Slow)?.5f:
                b.HasBuff(Plugin.SlamSlow)?Rules.SlamSlowMultiplier:1;
            if(b.HasBuff(Plugin.SlamArmor)) SetArmor(b,b.armor-Rules.SlamArmorReduction);
            if(b.TryGetComponent(out Fighter f))
            {
                if(f.Guarding) speed*=.8f;
                if(f.Charging) speed*=.65f;
                if(f.Aiming) SetRegen(b,b.regen*8);
            }
            if(speed!=1) SetSpeed(b,b.moveSpeed*speed);
        }
    }

    public abstract class ActionState : BaseSkillState
    {
        internal Fighter F;
        internal CharacterBody B => characterBody;
        internal CharacterMotor Motor => characterMotor;
        internal Actor A => F.Actor;
        internal float Dt => Time.fixedDeltaTime;
        internal float Rate => Mathf.Max(.01f,attackSpeedStat);
        public override void OnEnter()
        {
            base.OnEnter();
            F=GetComponent<Fighter>();
            B.SetAimTimer(.3f);
        }
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Skill;
        internal void Finish() { if(isAuthority && !outer.HasPendingState()) outer.SetNextStateToMain(); }
    }
}
