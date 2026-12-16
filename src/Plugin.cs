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
    [BepInPlugin(Guid, "Doomfist", "0.1.16")]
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
            Text("BIO","冲入敌群，将敌人击向墙壁。用裂地重拳调整位置，在空中蓄力可保持视野，释放时水平出拳。毁天灭地可脱险、恢复生命并强化下一拳。");
            Text("OUT","他离开了，准备迎接下一次冲突。");
            Text("LOST","只剩碎石间逐渐消散的电弧。");
            Text("PASSIVE","最佳防守");
            Text("PASSIVE_DESC","重拳、裂地和毁天灭地每击中一名敌人获得最大生命值 <style=cIsHealing>5%</style> 的屏障，每次最多 40%。");
            var locator = body.GetComponent<SkillLocator>();
            foreach(var slot in body.GetComponents<GenericSkill>()) DestroyImmediate(slot);
            locator.primary = Skill<Cannon>(body,"Primary","手炮","发射 11 颗各造成 <style=cIsDamage>60%</style> 伤害的弹丸。四发弹药。停火 0.5 秒后开始装填，每 0.5 秒恢复一发。开火会重置装填进度。",.5f,4);
            locator.secondary = Skill<Charge>(body,"Secondary","火箭重拳","按住蓄力，松开水平冲刺。冲刺中按跳跃提前收拳起跳，接裂地重拳可超级跳。先击退并眩晕敌人，0.15 秒后造成 <style=cIsDamage>600–1600%</style> 伤害。撞墙追加 200–600% 伤害，并立即结算尚未生效的拳伤。强化时伤害提高 50%。",4,1);
            locator.utility = Skill<Leap>(body,"Utility","裂地重拳","向上跃起，空中可反向减速或左右转向。落地向前释放 28.6 米冲击波，先击飞、定身敌人，0.1 秒后造成 <style=cIsDamage>600–1800%</style> 伤害。滞空 2 秒达到满伤害。",6,1);
            locator.special = Skill<Meteor>(body,"Special","毁天灭地","净化并升空，4 秒内移动选点，自由转动视角，每次按住右键最多向上选取 50 米内的落点，左键或再次按 R 锁定，预警 0.5 秒后用 0.2 秒砸地。中心 <style=cIsDamage>4000%</style>、外围 1600% 伤害，减速 3 秒并强化下一拳。",20,1);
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
