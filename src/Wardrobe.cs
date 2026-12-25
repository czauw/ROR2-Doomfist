// SPDX-License-Identifier: MPL-2.0
using RoR2;
using UnityEngine;
using R2API;

namespace Doomfist
{
    internal static class Wardrobe
    {
        internal static readonly string[] Keys={"Thunder","Commander","Formal","Karate"};

        internal static void Register(ModelSkinController controller)
        {
            string[] cn={"雷霆重拳","战地指挥官","正装","空手道"};
            string[] en={"Thunder","Strike Commander","Formal","Karate"};
            string[] palette={"3C4059 D9AC57 4855BA 262331","2857A1 D2DEEA 30E3FC 233349",
                              "F2EFE5 C49A5A B42C34 303134","224AC3 FAF3E1 E4B359 181C32"};
            var defs=new SkinDef[Keys.Length];
            for(int i=0;i<defs.Length;i++)
            {
                var def=defs[i]=ScriptableObject.CreateInstance<SkinDef>();
                def.name="E729Skin"+Keys[i];
                def.nameToken="E729_SKIN_"+Keys[i].ToUpperInvariant();
                LanguageAPI.Add(def.nameToken,en[i]);
                LanguageAPI.Add(def.nameToken,en[i],"en");
                LanguageAPI.Add(def.nameToken,cn[i],"zh-CN");
                def.rootObject=controller.gameObject;
                def.skinDefParams=ScriptableObject.CreateInstance<SkinDefParams>();
                def.icon=Swatch(palette[i]);
            }
            controller.skins=defs;
        }

        static Sprite Swatch(string palette)
        {
            var hex=palette.Split(' ');
            var colors=new Color[4];
            for(int i=0;i<4;i++) ColorUtility.TryParseHtmlString("#"+hex[i],out colors[i]);
            var tex=new Texture2D(128,128,TextureFormat.RGBA32,true);
            for(int y=0;y<128;y++)
            for(int x=0;x<128;x++)
            {
                float a=x-63.5f,b=y-63.5f;
                int side=Mathf.Abs(a)>Mathf.Abs(b) ? (a>0 ? 1 : 3) : (b>0 ? 0 : 2);
                tex.SetPixel(x,y,Mathf.Abs(Mathf.Abs(a)-Mathf.Abs(b))<2 ? Color.black : colors[side]);
            }
            tex.Apply();
            return Sprite.Create(tex,new Rect(0,0,128,128),Vector2.one*.5f);
        }
    }
}
