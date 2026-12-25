using RoR2;
using RoR2.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Doomfist
{
    // One display per native crosshair container, including split-screen HUDs.
    internal sealed class FistHud : MonoBehaviour
    {
        static readonly Color Ink=new Color(.035f,.05f,.08f,.84f);
        static readonly Color Dim=new Color(.5f,.59f,.68f,.33f);
        static readonly Color Ready=new Color(1,.89f,.64f);
        readonly Image[] ammo=new Image[Rules.AmmoSlots];
        readonly Image[] charge=new Image[5];
        RectTransform root,meter,caption,block;
        Image energy;
        TMP_Text label;
        int lastTime=-1;
        bool lastAim;

        internal static void Sync(CrosshairManager __instance,CharacterBody __0)
        {
            var manager=__instance;
            manager.TryGetComponent(out FistHud hud);
            if(!manager.container || !manager.crosshairController || !__0 ||
                !__0.TryGetComponent(out Fighter fighter) || !__0.healthComponent || !__0.healthComponent.alive)
            {
                if(hud) hud.Hide();
                return;
            }
            if(!hud) hud=manager.gameObject.AddComponent<FistHud>();
            if(!hud.root) hud.Create(manager.container);
            if(hud.root.parent!=manager.container) hud.root.SetParent(manager.container,false);
            var cross=(RectTransform)manager.crosshairController.transform;
            hud.root.anchorMin=cross.anchorMin;
            hud.root.anchorMax=cross.anchorMax;
            hud.root.pivot=cross.pivot;
            hud.root.anchoredPosition=cross.anchoredPosition;
            hud.Draw(fighter);
        }
        void Hide() { if(root) root.gameObject.SetActive(false); }
        void OnDisable() => Hide();
        void OnDestroy() { if(root) Destroy(root.gameObject); }

        static RectTransform Node(Transform parent,string name,float x,float y,float width,float height)
        {
            var obj=new GameObject(name,typeof(RectTransform));
            obj.layer=parent.gameObject.layer;
            var rect=(RectTransform)obj.transform;
            rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            rect.sizeDelta=new Vector2(width,height);
            rect.anchoredPosition=new Vector2(x,y);
            return rect;
        }
        static Image Box(Transform parent,string name,float x,float y,float width,float height,Color color)
        {
            var image=Node(parent,name,x,y,width,height).gameObject.AddComponent<Image>();
            image.raycastTarget=false;
            image.color=color;
            return image;
        }
        void Create(RectTransform parent)
        {
            root=Node(parent,"E729 HUD",0,0,0,0);
            for(int i=0;i<ammo.Length;i++)
            {
                var slot=Box(root,"Round",(i-1.5f)*19,-42,17,10,Ink).rectTransform;
                slot.localRotation=Quaternion.Euler(0,0,9);
                ammo[i]=Box(slot,"Stock",0,0,13,6,Ready);
            }
            block=Box(root,"Power Block",51,0,11,90,Ink).rectTransform;
            energy=Box(block,"Energy",0,0,7,86,Plugin.Blue);
            energy.rectTransform.pivot=new Vector2(.5f,0);
            energy.rectTransform.anchoredPosition=new Vector2(0,-43);
            for(int i=1;i<5;i++) Box(block,"Tick",0,-43+17.2f*i,9,1,Ink);
            meter=Node(root,"Rocket Punch",0,-60,0,0);
            for(int i=0;i<charge.Length;i++)
            {
                var slot=Box(meter,"Segment",(i-2)*26,0,26,10,Ink).rectTransform;
                var fill=charge[i]=Box(slot,"Charge",0,0,23,6,Plugin.Gold);
                fill.rectTransform.pivot=new Vector2(0,.5f);
                fill.rectTransform.anchoredPosition=new Vector2(-11.5f,0);
            }
            caption=Box(root,"Time",0,-78,112,24,Ink).rectTransform;
            label=Node(caption,"Seconds",0,0,110,24).gameObject.AddComponent<HGTextMeshProUGUI>();
            label.raycastTarget=false;
            label.alignment=TextAlignmentOptions.Center;
            label.fontSize=17;
            label.enableWordWrapping=false;
        }
        void Draw(Fighter f)
        {
            root.gameObject.SetActive(true);
            var primary=f.Body.skillLocator.primary;
            int count=primary && primary.skillDef is FistSkill ? Rules.VisibleAmmo(primary.stock) : 0;
            for(int i=0;i<ammo.Length;i++)
                ammo[i].color=i<count ? Ready : Dim;
            block.gameObject.SetActive(f.Guarding);
            if(f.Guarding)
            {
                float fraction=f.BlockProgress;
                energy.rectTransform.sizeDelta=new Vector2(7,86*fraction);
                energy.color=fraction>=1?new Color(1,.24f,.63f):Plugin.Blue;
            }
            meter.gameObject.SetActive(f.Charging);
            bool full=f.Charging && f.ChargeTime>=1;
            if(f.Charging)
            {
                Color tint=f.SuperPunch ? new Color(1,.22f,.38f) : f.Blue ? Plugin.Blue : Plugin.Gold;
                if(full) tint=Color.Lerp(tint,Color.white,.48f);
                for(int i=0;i<charge.Length;i++)
                {
                    charge[i].color=tint;
                    charge[i].rectTransform.sizeDelta=new Vector2(23*Mathf.Clamp01(f.ChargeTime*charge.Length-i),6);
                }
            }
            caption.gameObject.SetActive(f.Aiming || full);
            if(!f.Aiming && !full) { lastTime=-1; return; }
            float remaining=f.Aiming ? f.AimRemaining : (1.3f-f.ChargeTime)/Mathf.Max(.01f,f.Body.attackSpeed);
            int units=Mathf.CeilToInt(Mathf.Max(0,remaining)*(f.Aiming?10:100));
            if(lastTime==units && lastAim==f.Aiming) return;
            lastTime=units;
            lastAim=f.Aiming;
            caption.anchoredPosition=new Vector2(0,f.Aiming?-66:-82);
            caption.sizeDelta=new Vector2(f.Aiming?64:112,24);
            label.color=f.Aiming && units<=10 ? new Color(1,.39f,.24f) : Color.white;
            label.text=f.Aiming ? (units*.1f).ToString("0.0")+" s" :
                Language.GetString("E729_FULL")+"  "+(units*.01f).ToString("0.00");
        }
    }
}
