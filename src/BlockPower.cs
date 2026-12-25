// SPDX-License-Identifier: MPL-2.0
using RoR2;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace Doomfist
{
    internal sealed partial class Fighter
    {
        internal bool Guarding { get; private set; }
        internal bool SuperPunch => Body.HasBuff(Plugin.SuperPunch);
        internal bool SuperLeap => Body.HasBuff(Plugin.SuperLeap);
        internal bool Overcharged => SuperPunch || SuperLeap;
        Rules.BlockMeter meter;
        float age;
        bool refillSignal;
        internal float BlockProgress
        {
            get
            {
                if(NetworkServer.active) return meter.Full ? 1 : Rules.BlockMeter.Progress(age,meter.DamageFraction);
                int damage=Body.GetBuffCount(Plugin.BlockCharge);
                return damage>=1000 ? 1 : Mathf.Min(.999f,Rules.BlockMeter.Progress(age,damage*.001f));
            }
        }

        static readonly HashSet<BuffDef> controls=new HashSet<BuffDef>();
        internal static bool IsControl(BuffDef buff) => buff && controls.Contains(buff);
        static void RegisterControls()
        {
            if(controls.Count>0) return;
            controls.UnionWith(new[]{
                Plugin.Slow,Plugin.HeavySlow,Plugin.Root,Plugin.SlamSlow,JunkContent.Buffs.Slow30,
                RoR2Content.Buffs.Slow50,RoR2Content.Buffs.Slow60,RoR2Content.Buffs.Slow80,
                RoR2Content.Buffs.ClayGoo,RoR2Content.Buffs.Cripple,RoR2Content.Buffs.Entangle,
                RoR2Content.Buffs.NullifyStack,RoR2Content.Buffs.Nullified,RoR2Content.Buffs.LunarSecondaryRoot,
                DLC1Content.Buffs.JailerSlow,DLC1Content.Buffs.JailerTether,DLC3Content.Buffs.Taunted,
                DLC3Content.Buffs.GravitySlow,DLC3Content.Buffs.VultureRoot,DLC3Content.Buffs.Jailed,
                DLC3Content.Buffs.NoGravity,DLC3Content.Buffs.Electrocuted,DLC3Content.Buffs.Slow10Stacking,
                DLC4Content.Buffs.MidasTouchFrozen,DLC4Content.Buffs.BogSlow
            });
        }
        internal void BeginBlock()
        {
            RegisterControls();
            Guarding=true;
            age=0;
            meter=default;
            if(NetworkServer.active)
            {
                foreach(var def in controls)
                {
                    if(def && Body.HasBuff(def))
                    {
                        Body.ClearTimedBuffs(def);
                        Body.SetBuffCount(def.buffIndex,0);
                    }
                }
            }
            Body.MarkAllStatsDirty();
        }
        internal void TickGuard(float elapsed)
        {
            if(!Guarding) return;
            age=elapsed;
            ChargeGuard(0);
            if(age+.000001f>=Rules.GuardHold) EndBlock();
        }
        internal void EndBlock()
        {
            if(!Guarding) return;
            Guarding=false;
            if(NetworkServer.active) Body.SetBuffCount(Plugin.BlockCharge.buffIndex,0);
            // A chained leap reads movement speed in OnEnter on this same tick.
            Body.RecalculateStats();
        }

        internal void ChargeGuard(float damage)
        {
            if(!NetworkServer.active || !Guarding || meter.Full) return;
            bool grant=meter.Advance(age,damage,Body.maxHealth);
            // Replicate only hits. The HUD advances passive charge locally.
            if(damage>0 || grant) Body.SetBuffCount(Plugin.BlockCharge.buffIndex,
                grant ? 1000 : Mathf.FloorToInt(meter.DamageFraction*1000));
            if(!grant) return;
            Store(true,true);
            Store(false,true);
            if(Body.HasBuff(Plugin.Haste))
                Body.SetTimedBuffDurationIfPresent(Plugin.Haste,Rules.HasteDuration,true);
            else Body.AddTimedBuff(Plugin.Haste,Rules.HasteDuration);
            // A toggle survives ending the block in the same network update.
            refillSignal=!refillSignal;
            Body.SetBuffCount(Plugin.Refill.buffIndex,refillSignal?1:0);
            Restock();
        }
        internal void Store(bool punch,bool value)
        {
            if(!NetworkServer.active) return;
            if(reserve)
            {
                if(punch) reserve.Punch=value;
                else reserve.Leap=value;
            }
            Body.SetBuffCount((punch?Plugin.SuperPunch:Plugin.SuperLeap).buffIndex,value?1:0);
        }
        void SyncBlock()
        {
            if(NetworkServer.active || !Body.hasEffectiveAuthority) return;
            bool signal=Body.HasBuff(Plugin.Refill);
            if(signal==refillSignal) return;
            refillSignal=signal;
            Restock();
        }
        void Restock()
        {
            var skills=Body.skillLocator;
            skills.primary.RestockToFull();
            RestoreOne(skills.secondary);
            RestoreOne(skills.utility);
        }
        static void RestoreOne(GenericSkill skill)
        {
            if(skill.stock>=skill.maxStock) return;
            skill.stock++;
            if(skill.stock==skill.maxStock) skill.rechargeStopwatch=0;
        }
    }
}
