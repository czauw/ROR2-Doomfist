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
    [BepInPlugin(Guid, "Doomfist", "2.0.0")]
    [BepInDependency(PrefabAPI.PluginGUID)]
    [BepInDependency(LanguageAPI.PluginGUID)]
    [BepInDependency("com.bepis.r2api.content_management")]
    public sealed class Plugin : BaseUnityPlugin
    {
        const string Guid = "local.e729.doomfist";
        internal static BuffDef SuperPunch, SuperLeap, Haste, BlockCharge, Refill, Power, Slow, HeavySlow, Root, SlamArmor, SlamSlow;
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
            if (!skins) skins=model.gameObject.AddComponent<ModelSkinController>();
            Wardrobe.Register(skins);
            body.AddComponent<Fighter>();
            Text("NAME","末日铁拳");
            Text("FULL","满蓄力");
            Text("TITLE","冲突的信徒");
            Text("BIO","末日铁拳是一名能将整群怪物一拳打飞的近战幸存者。运气好的话，它们飞不了多远。<style=cSub>\n\n< ! > 用火箭重拳瞄准最前面的怪物。它身后的怪物也会被击退，撞上墙还得再挨一下！\n\n< ! > 最佳防守可不挑对手。打中一只甲壳虫和打中一只石傀儡获得的屏障一样多。可甲壳虫通常不止一只。\n\n< ! > 有时候，火箭重拳打空了反倒更好。试着在冲刺途中使出裂地重拳，看看你能跳多远！\n\n< ! > 攻击速度和移动速度都能提高火箭重拳和毁天灭地的伤害。来杯摩卡？</style>");
            Text("OUT","……于是他走了，确信这场争斗使他更加强大。");
            Text("LOST","……于是他就这样消逝了，留下了一个更强大的对手。");
            Text("PASSIVE","最佳防守");
            Text("PASSIVE_DESC","火箭重拳、裂地重拳和毁天灭地每击中一名敌人，获得相当于最大生命值 <style=cIsHealing>5%</style> 的<style=cIsHealing>临时屏障</style>。每次施放最多获得 <style=cIsHealing>40%</style>。");
            var locator = body.GetComponent<SkillLocator>();
            foreach(var slot in body.GetComponents<GenericSkill>()) DestroyImmediate(slot);
            locator.primary = Skill<Cannon>(body,"Primary","手炮",
                "从指关节射出 <style=cIsDamage>11</style> 颗霰弹，每颗造成 <style=cIsDamage>60% 伤害</style>。停止射击后自动装填。",.5f,4);
            locator.secondary = Skill<Charge>(body,"Secondary","火箭重拳",
                "<style=cIsDamage>眩晕</style>。按住蓄力，松开后向前猛冲，一拳击退目标及其身后的敌人，造成 <style=cIsDamage>495%–1320% 伤害</style>。撞上墙的敌人额外受到 <style=cIsDamage>165%–495% 伤害</style>。",4,1,
                Text("KEYWORD_PUNCH_SCALING","<style=cKeywordName>火箭重拳 · 伤害成长</style><style=cSub>每有 1% 额外攻击速度，两段伤害提高 1%。每有 1% 额外移动速度，两段伤害提高 0.5%。两项加成相加，疾跑加成不计入。</style>"));
            locator.utility = Skill<Leap>(body,"Utility","裂地重拳",
                "跃起并猛击地面，向前发出一道冲击波，将敌人<style=cIsUtility>击飞</style>并造成 <style=cIsDamage>450%–1350% 伤害</style>。在空中停留得越久，伤害越高。",6,1,
                Text("KEYWORD_SLAM_CONTROL","<style=cKeywordName>裂地重拳 · 空中转向</style><style=cSub>在空中可以侧移、后退或斜后退。按住前进键时，所有移动输入均无效。你仍可转动视角瞄准冲击波。</style>"));
            locator.special = Skill<Meteor>(body,"Special","毁天灭地",
                "<style=cIsHealing>无敌</style>。跃上高空，选择落点。砸向地面，<style=cIsUtility>减速</style>周围的敌人并造成 <style=cIsDamage>5000% 伤害</style>。落点中心的敌人受到 <style=cIsDamage>10000% 伤害</style>。\n\n<style=cIsUtility>强化</style>下一次火箭重拳。",20,1,
                Text("KEYWORD_METEOR_TARGETING","<style=cKeywordName>毁天灭地 · 选点</style><style=cSub>你有 4 秒选择落点。按住次要技能键拉远视角，按主要技能键或再次按特殊技能键确认。时间耗尽时自动确认。</style>"),
                Text("KEYWORD_METEOR_IMPACT","<style=cKeywordName>毁天灭地 · 命中</style><style=cSub>距落点 8 米以内的敌人受到 10000% 伤害并减速 80%。其余 25 米以内的敌人受到 5000% 伤害并减速 50%。减速持续 3 秒。内外圈均继承火箭重拳攻速和移速增伤的 75%。</style>"),
                Text("KEYWORD_EMPOWERED_PUNCH","<style=cKeywordName>强化 · 火箭重拳</style><style=cSub>毁天灭地使下一次火箭重拳冲得更远，击退范围更大，直接伤害和撞墙伤害提高 50%。</style>"));
            locator.passiveSkill = new SkillLocator.PassiveSkill {enabled=true,skillNameToken="E729_PASSIVE",
                skillDescriptionToken="E729_PASSIVE_DESC",icon=Assets.Icons["Passive"]};
            foreach(var state in new[]{typeof(Dash),typeof(Impact),typeof(Land),typeof(Fall)})
                ContentAddition.AddEntityState(state,out _);
            Power = Buff("Empowered","Secondary",false);
            SuperPunch=Buff("SuperPunch","SuperPunch",false);
            SuperLeap=Buff("SuperLeap","SuperLeap",false);
            Haste=Buff("Haste","Guard",false);
            SuperPunch.buffColor=SuperLeap.buffColor=Color.white;
            BlockCharge=Buff("BlockCharge","Guard",false);
            Refill=Buff("Refill","Guard",false);
            BlockCharge.canStack=BlockCharge.isHidden=Refill.isHidden=true;
            BlockCharge.ignoreGrowthNectar=Refill.ignoreGrowthNectar=true;
            Root = Buff("Root","Utility",true);
            Slow = Buff("Slow","Special",true);
            HeavySlow = Buff("HeavySlow","Special",true);
            SlamArmor = Buff("SlamArmor","SuperLeap",true);
            SlamSlow = Buff("SlamSlow","Utility",true);
            SlamArmor.canStack=SlamSlow.canStack=false;
            var display = new GameObject("E729Display");
            display.SetActive(false);
            var prefab = display.InstantiateClone("E729DoomfistDisplay",false);
            Destroy(display);
            prefab.AddComponent<CharacterModel>().enabled=false;
            prefab.AddComponent<ModelSkinController>().skins=skins.skins;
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

        static string Text(string token,string value)
        {
            var key="E729_"+token;
            LanguageAPI.Add(key,English.Text[token]);
            LanguageAPI.Add(key,English.Text[token],"en");
            LanguageAPI.Add(key,value,"zh-CN");
            return key;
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

        static FistSkill Define<T>(string key,string title,string description,float cooldown,int stock,params string[] keywords)
            where T:EntityState
        {
            var def=ScriptableObject.CreateInstance<FistSkill>();
            Text(key,title); Text(key+"_DESC",description);
            ((ScriptableObject)def).name=def.skillName="E729"+key;
            def.skillNameToken="E729_"+key;
            def.skillDescriptionToken=def.skillNameToken+"_DESC";
            def.keywordTokens=keywords;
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
            return def;
        }

        static SkillFamily.Variant Variant(SkillDef def) => new SkillFamily.Variant {
            skillDef=def, viewableNode=new ViewablesCatalog.Node(def.skillName,false,null) };

        static GenericSkill Skill<T>(GameObject body,string key,string title,string description,float cooldown,int stock,params string[] keywords)
            where T:EntityState
        {
            var def=Define<T>(key,title,description,cooldown,stock,keywords);
            var family=ScriptableObject.CreateInstance<SkillFamily>();
            ((ScriptableObject)family).name=def.skillName+"Family";
            family.variants=typeof(T)==typeof(Meteor)
                ? new[]{Variant(def),Variant(Define<PowerBlock>("Guard","强力格挡",
                    "举起拳套，<style=cIsHealing>免疫控制</style>，来自正面的伤害降低 <style=cIsHealing>90%</style>，其余方向降低 <style=cIsHealing>75%</style>，最多持续 <style=cIsUtility>3 秒</style>。格挡时持续充能，受到攻击可加快充能。\n\n充满后，手炮立即装满，火箭重拳和裂地重拳各恢复 <style=cIsUtility>1 次</style>。下次使用这两种重拳时，分别获得<style=cIsUtility>超强化</style>。",Rules.GuardCooldown,1,
                    Text("KEYWORD_BLOCK_CHARGE","<style=cKeywordName>强力格挡 · 充能</style><style=cSub>再次施放或使用其他技能可结束格挡。充满时，手炮装填和两种重拳的冷却恢复速度提高 30%，持续 8 秒。两种超强化可分开使用。</style>"),
                    Text("KEYWORD_SUPER_PUNCH","<style=cKeywordName>超强化 · 火箭重拳</style><style=cSub>可瞄准空中的敌人向上冲刺，也可俯冲。直接伤害和撞墙伤害翻倍，暴击率额外提高 50 个百分点。</style>"),
                    Text("KEYWORD_SUPER_SLAM","<style=cKeywordName>超强化 · 裂地重拳</style><style=cSub>跃得更高，向四周释放冲击波。命中的敌人护甲降低 50 点，移动速度降低 40%，持续 5 秒。再次命中刷新时间，效果不叠加。</style>")))}
                : new[]{Variant(def)};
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
            if(slot && slot.characterBody)
            {
                var body=slot.characterBody;
                if(activationState.stateType==typeof(Charge))
                {
                    if(body.HasBuff(Plugin.SuperPunch)) return Assets.Icons["SuperPunch"];
                    if(body.HasBuff(Plugin.Power)) return Assets.Icons["Charged"];
                }
                if(activationState.stateType==typeof(Leap) && body.HasBuff(Plugin.SuperLeap))
                    return Assets.Icons["SuperLeap"];
            }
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
            if(slot.characterBody && slot!=slot.characterBody.skillLocator.special &&
                slot.characterBody.HasBuff(Plugin.Haste)) rate*=Rules.HasteRate;
            return rate;
        }
        public override bool CanExecute(GenericSkill slot)
        {
            var current=slot.stateMachine?.state;
            if ((current is Charge || current is Leap) && current.GetType()==activationState.stateType) return false;
            if (current is PowerBlock && activationState.stateType==typeof(PowerBlock)) return false;
            if (current is Meteor || current is Fall || current is Dash && activationState.stateType==typeof(Charge))
                return false;
            if (activationState.stateType==typeof(Cannon) && slot.TryGetComponent(out Fighter f) &&
                Time.fixedTime<f.NextRound) return false;
            return base.CanExecute(slot);
        }
    }
}
