using System;
using Path = System.IO.Path;
using BepInEx;
using EntityStates;
using HarmonyLib;
using R2API;
using RoR2;
using RoR2.Skills;
using UnityEngine;
using UnityEngine.AddressableAssets;

namespace Doomfist
{
    [BepInPlugin(Guid, "Doomfist", "1.0.0")]
    [BepInDependency(PrefabAPI.PluginGUID)]
    [BepInDependency(LanguageAPI.PluginGUID)]
    [BepInDependency("com.bepis.r2api.content_management")]
    public sealed class Plugin : BaseUnityPlugin
    {
        const string Guid = "local.e729.doomfist";
        internal static BuffDef Power, Slow, HeavySlow, Root;
        internal static Color Blue = new Color(.13f,.73f,1f);
        internal static Color Gold = new Color(1,.53f,.16f);

        void Awake()
        {
            SkillAudio.Volume=Config.Bind("Audio","Volume",.65f,"Skill volume multiplier from 0 to 1, applied with in-game master and SFX volumes.");
            Assets.Load(Path.Combine(Path.GetDirectoryName(Info.Location),"E729.dat"));
            var template = Addressables.LoadAssetAsync<GameObject>("RoR2/Base/Commando/CommandoBody.prefab").WaitForCompletion();
            var body = template.InstantiateClone("E729DoomfistBody",true);
            var cb = body.GetComponent<CharacterBody>();
            cb.baseNameToken = "E729_NAME";
            cb.subtitleNameToken = "E729_TITLE";
            cb.bodyColor = Gold;
            cb.portraitIcon = Assets.Icons["Portrait"].texture;
            cb.baseMaxHealth = 160; cb.levelMaxHealth = 48;
            cb.baseDamage = 12; cb.levelDamage = 2.4f;
            cb.baseRegen = 2.5f; cb.levelRegen = .5f;
            cb.baseArmor = 20; cb.levelArmor = 0;
            cb.baseMoveSpeed = 7; cb.baseAttackSpeed = 1;
            cb.baseCrit = 1; cb.baseJumpCount = 1; cb.baseJumpPower = 15;
            cb.preferredPodPrefab = null;
            cb.levelMoveSpeed=cb.levelAttackSpeed=cb.levelCrit=cb.levelJumpPower=0;
            cb.preferredInitialStateType = new SerializableEntityStateType(typeof(GenericCharacterMain));
            var model = body.GetComponent<ModelLocator>().modelTransform;
            foreach (var render in model.GetComponentsInChildren<Renderer>(true)) render.forceRenderingOff=true;
            var skins = model.GetComponent<ModelSkinController>();
            if (skins) DestroyImmediate(skins);
            body.AddComponent<Fighter>();
            Text("NAME","末日铁拳");
            Text("FULL","满蓄力");
            Text("TITLE","雷霆重拳");
            Text("BIO","末日铁拳是一名来去自如的近战斗士，能冲进敌阵，一拳将数名敌人砸向墙壁。<style=cSub>\n\n< ! > 敌人越密集，最佳防守提供的屏障就越厚。瞄准人群中央！\n\n< ! > 火箭重拳把敌人打得太远了？试着绕到侧面，让他们背靠墙壁。\n\n< ! > 在火箭重拳冲刺途中使出裂地重拳，借着冲势跃过峡谷。\n\n< ! > 被包围时，用毁天灭地脱身。等敌人聚到一起，再从天而降！</style>");
            Text("OUT","他离开了，准备迎接下一次冲突。");
            Text("LOST","只剩碎石间逐渐消散的电弧。");
            Text("PASSIVE","最佳防守");
            Text("PASSIVE_DESC","除手炮外，技能每命中一名敌人，获得相当于最大生命值 <style=cIsHealing>5%</style> 的临时屏障。");
            var locator = body.GetComponent<SkillLocator>();
            foreach(var slot in body.GetComponents<GenericSkill>()) DestroyImmediate(slot);
            locator.primary = Skill<Cannon>(body,"Primary","手炮","从指关节射出一簇霰弹，造成 <style=cIsDamage>11 × 60%</style> 伤害。停火后自动装填。",.5f,4);
            locator.secondary = Skill<Charge>(body,"Secondary","火箭重拳","按住蓄力，松开后向前冲拳，造成 <style=cIsDamage>600%–1600%</style> 伤害并击退敌人。敌人撞墙时额外受到 <style=cIsDamage>200%–600%</style> 伤害。",4,1);
            locator.utility = Skill<Leap>(body,"Utility","裂地重拳","跃起并猛击地面，向前释放冲击波，击飞敌人并造成 <style=cIsDamage>600%–1800%</style> 伤害。滞空越久，伤害越高。",6,1);
            locator.special = Skill<Meteor>(body,"Special","毁天灭地","跃上高空，选定落点后砸向地面。对周围敌人造成 <style=cIsDamage>1600%</style> 伤害，中心伤害提升至 <style=cIsDamage>4000%</style>。强化下一次<style=cIsUtility>火箭重拳</style>。",20,1);
            locator.passiveSkill = new SkillLocator.PassiveSkill {enabled=true,skillNameToken="E729_PASSIVE",
                skillDescriptionToken="E729_PASSIVE_DESC",icon=Assets.Icons["Passive"]};
            foreach(var state in new[]{typeof(Dash),typeof(Impact),typeof(Land),typeof(Fall)})
                ContentAddition.AddEntityState(state,out _);
            Power = Buff("Empowered","Secondary",false);
            Root = Buff("Root","Utility",true);
            Slow = Buff("Slow","Special",true);
            HeavySlow = Buff("HeavySlow","Special",true);
            var display = new GameObject("E729Display");
            display.SetActive(false);
            var prefab = display.InstantiateClone("E729DoomfistDisplay",false);
            Destroy(display);
            prefab.AddComponent<Actor>();
            prefab.SetActive(true);
            var survivor = ScriptableObject.CreateInstance<SurvivorDef>();
            survivor.cachedName="E729Doomfist";
            survivor.bodyPrefab=body;
            survivor.displayPrefab=prefab;
            survivor.primaryColor=Gold;
            survivor.displayNameToken="E729_NAME";
            survivor.descriptionToken="E729_BIO";
            survivor.outroFlavorToken="E729_OUT";
            survivor.mainEndingEscapeFailureFlavorToken="E729_LOST";
            survivor.desiredSortPosition=21;
            var aiTemplate=Addressables.LoadAssetAsync<GameObject>("RoR2/Base/Commando/CommandoMonsterMaster.prefab").WaitForCompletion();
            var ai=aiTemplate.InstantiateClone("E729DoomfistMonsterMaster",true);
            ai.GetComponent<CharacterMaster>().bodyPrefab=body;
            ContentAddition.AddBody(body);
            ContentAddition.AddMaster(ai);
            ContentAddition.AddSurvivorDef(survivor);
            Hooks.Install(new Harmony(Guid));
            Logger.LogInfo("E729 character and skills registered");
        }

        void Update() => SkillAudio.Update();
        void OnDestroy() => SkillAudio.Close();

        static void Text(string token,string value)
        {
            var key="E729_"+token;
            LanguageAPI.Add(key,English.Text[token]);
            LanguageAPI.Add(key,English.Text[token],"en");
            LanguageAPI.Add(key,value,"zh-CN");
        }
        static BuffDef Buff(string name,string icon,bool debuff)
        {
            var buff=ScriptableObject.CreateInstance<BuffDef>();
            buff.name="E729"+name;
            buff.iconSprite=Assets.Icons[icon];
            buff.buffColor=Blue;
            buff.isDebuff=debuff;
            ContentAddition.AddBuffDef(buff);
            return buff;
        }

        static GenericSkill Skill<T>(GameObject body,string key,string title,string description,float cooldown,int stock)
            where T:EntityState
        {
            var def=ScriptableObject.CreateInstance<FistSkill>();
            Text(key,title); Text(key+"_DESC",description);
            ((ScriptableObject)def).name=def.skillName="E729"+key;
            def.skillNameToken="E729_"+key;
            def.skillDescriptionToken=def.skillNameToken+"_DESC";
            def.icon=Assets.Icons[key];
            def.activationStateMachineName="Weapon";
            def.activationState=ContentAddition.AddEntityState(typeof(T),out _);
            def.interruptPriority=InterruptPriority.Skill;
            def.baseMaxStock=stock;
            def.baseRechargeInterval=cooldown;
            def.rechargeStock=def.requiredStock=def.stockToConsume=1;
            def.fullRestockOnAssign=true;
            def.resetCooldownTimerOnUse=typeof(T)==typeof(Cannon);
            def.beginSkillCooldownOnSkillEnd=stock==1;
            def.mustKeyPress=stock==1;
            def.cancelSprintingOnActivation=true;
            def.canceledFromSprinting=false;
            def.isCombatSkill=true;
            ContentAddition.AddSkillDef(def);
            var family=ScriptableObject.CreateInstance<SkillFamily>();
            ((ScriptableObject)family).name=def.skillName+"Family";
            family.variants=new[]{ new SkillFamily.Variant {skillDef=def,
                viewableNode=new ViewablesCatalog.Node(def.skillName,false,null)} };
            ContentAddition.AddSkillFamily(family);
            var slot=body.AddComponent<GenericSkill>();
            slot.skillName=key;
            AccessTools.Field(typeof(GenericSkill),"_skillFamily").SetValue(slot,family);
            return slot;
        }
    }

    public sealed class FistSkill : SkillDef
    {
        public override Sprite GetCurrentIcon(GenericSkill slot)
        {
            if (activationState.stateType==typeof(Charge) && slot && slot.characterBody &&
                slot.characterBody.HasBuff(Plugin.Power)) return Assets.Icons["Charged"];
            return base.GetCurrentIcon(slot);
        }

        public override float GetRechargeRate(GenericSkill slot)
        {
            var s=slot.stateMachine?.state;
            if ((s is Dash && slot.skillDef.activationState.stateType==typeof(Charge)) ||
                (s is Fall && slot.skillDef.activationState.stateType==typeof(Meteor))) return 0;
            float rate=base.GetRechargeRate(slot);
            if (activationState.stateType==typeof(Cannon) && slot.characterBody)
            {
                // The native 0.5 s floor would otherwise swallow all reload cooldown reduction.
                if(slot.TryGetComponent(out Fighter f) && Time.fixedTime<f.ReloadAfter) return 0;
                float interval=Rules.Reload(slot.cooldownScale,slot.flatCooldownReduction);
                rate*=slot.characterBody.attackSpeed*(slot.cooldownOverride>0?1:.5f/interval);
            }
            if (s is Meteor m && m.Aiming && activationState.stateType!=typeof(Meteor)) rate*=3;
            return rate;
        }
        public override bool CanExecute(GenericSkill slot)
        {
            var current=slot.stateMachine?.state;
            if ((current is Charge || current is Leap) && current.GetType()==activationState.stateType) return false;
            if (current is Meteor || current is Fall || current is Dash && activationState.stateType==typeof(Charge))
                return false;
            if (activationState.stateType==typeof(Cannon) && slot.TryGetComponent(out Fighter f) &&
                Time.fixedTime<f.NextRound) return false;
            return base.CanExecute(slot);
        }
    }
}
