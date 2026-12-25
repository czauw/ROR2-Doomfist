using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Doomfist
{
    internal static class Assets
    {
        internal static readonly Dictionary<string, byte[]> Bytes = new Dictionary<string, byte[]>();
        internal static readonly Dictionary<string, Pose[]> Clips = new Dictionary<string, Pose[]>();
        internal static readonly Dictionary<string, short[]> Sounds = new Dictionary<string, short[]>();
        internal static readonly Dictionary<string, Sprite> Icons = new Dictionary<string, Sprite>();
        internal static Material Ion;
        internal const float ModelScale = 1.15f;
        internal static string[] Names;
        internal static int[] Parents;
        internal static bool[] Upper;
        static Mesh mesh;
        static Material[] materials;
        internal static Vector3 Vector(BinaryReader b) => new Vector3(b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
        internal struct Pose
        {
            internal Vector3 p;
            internal Quaternion q;
            internal Pose(BinaryReader b)
            {
                p = Vector(b);
                p.x = -p.x;
                q = new Quaternion(b.ReadSingle(), -b.ReadSingle(), -b.ReadSingle(), b.ReadSingle());
            }
            internal void Apply(Transform t)
            {
                t.localPosition = p;
                t.localRotation = q;
            }
        }

        internal static void Load(string path)
        {
            using (var b = new BinaryReader(File.OpenRead(path)))
            {
                if (Encoding.ASCII.GetString(b.ReadBytes(4)) != "E729") throw new InvalidDataException(path);
                int count = b.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    string key = b.ReadString();
                    int size = b.ReadInt32();
                    if (key[0] == '@')
                    {
                        var frames = Clips[key.Substring(1)] = new Pose[size/28];
                        for (int j = 0; j < frames.Length; j++) frames[j] = new Pose(b);
                    }
                    else if (key.EndsWith(".pcm"))
                    {
                        var samples=new short[size/2];
                        Buffer.BlockCopy(b.ReadBytes(size),0,samples,0,size);
                        Sounds[Path.GetFileNameWithoutExtension(key)]=samples;
                    }
                    else Bytes[key] = b.ReadBytes(size);
                }
            }
            Names = Encoding.UTF8.GetString(Bytes["Skeleton"]).Split('\n');
            foreach (string name in new[]{"Primary","Secondary","Utility","Special","Charged","SuperPunch","SuperLeap","Passive","Portrait","Guard"})
            {
                var t = Texture(name);
                Icons[name] = Sprite.Create(t,new Rect(0,0,t.width,t.height),Vector2.one*.5f);
            }
            var fx = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
            Ion = new Material(fx) { name="E729 Ion", mainTexture=GlowTexture() };
            // E729's color atlases already contain highlights and contact shadows.
            // Keep them readable independent of the scene's deferred light buffers.
            var shader = Shader.Find("Unlit/Texture") ?? Shader.Find("Standard") ?? fx;
            materials = new[]{SkinMaterial(shader,"Body"), SkinMaterial(shader,"Gauntlet")};
        }

        static Material SkinMaterial(Shader shader,string key)
        {
            var atlas=Texture(key);
            // Formal stores the gauntlet in the preceding U tile.
            atlas.wrapMode=TextureWrapMode.Repeat;
            atlas.anisoLevel=4;
            atlas.mipMapBias=-.4f;
            var material=new Material(shader) { name="E729 "+key, mainTexture=atlas };
            if(material.HasProperty("_Color")) material.SetColor("_Color",Color.white);
            if(material.HasProperty("_EmissionMap") && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetTexture("_EmissionMap",atlas);
                material.SetColor("_EmissionColor",Color.white*.6f);
            }
            return material;
        }

        // The handoff Ion shaders use signed UVs. Sample their radial falloff
        // with one shared alpha texture, including a transparent outer edge.
        internal static Vector2 IonUV(Vector2 signed) => (signed+Vector2.one)*.5f;

        // The source effects fade by reducing additive RGB. On alpha-blended
        // geometry preserve the hue and move the fade into the alpha channel.
        internal static Color Pulse(Color rgb)
        {
            float energy=rgb.maxColorComponent;
            if(energy<.01f) return Color.clear;
            rgb/=energy;
            rgb.a=Mathf.Min(.92f,energy*1.3f);
            return rgb;
        }

        static Texture2D GlowTexture()
        {
            const int size=129;
            var tex=new Texture2D(size,size,TextureFormat.RGBA32,false,true)
            {
                name="E729 radial falloff", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear
            };
            var pixels=new Color32[size*size];
            float edge=Mathf.Exp(-4.5f);
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float u=2f*x/(size-1)-1, v=2f*y/(size-1)-1;
                float alpha=Mathf.Clamp01((Mathf.Exp(-4.5f*(u*u+v*v))-edge)/(1-edge));
                pixels[y*size+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(255*alpha));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false,false);
            return tex;
        }

        static Texture2D Texture(string key)
        {
            var t = new Texture2D(2,2,TextureFormat.RGBA32,true);
            if (!t.LoadImage(Bytes[key+".png"])) throw new InvalidDataException(key);
            return t;
        }

        internal static Transform Child(Transform parent, string name)
        {
            var obj = new GameObject(name);
            obj.layer = parent.gameObject.layer;
            obj.transform.SetParent(parent,false);
            return obj.transform;
        }

        static Mesh ReadMesh(BinaryReader b,int n,Matrix4x4[] bind,string key,int slots)
        {
            var v = new Vector3[n];
            var normals = new Vector3[n];
            var uv = new Vector2[n];
            var weights = new BoneWeight[n];
            for(int i=0;i<n;i++) { v[i]=Vector(b); v[i].x *= -1; }
            for(int i=0;i<n;i++) { normals[i]=Vector(b); normals[i].x *= -1; }
            for(int i=0;i<n;i++) uv[i]=new Vector2(b.ReadSingle(),b.ReadSingle());
            for(int i=0;i<n;i++) weights[i]=new BoneWeight {
                boneIndex0=b.ReadInt32(),boneIndex1=b.ReadInt32(),boneIndex2=b.ReadInt32(),boneIndex3=b.ReadInt32()};
            for(int i=0;i<n;i++)
            {
                weights[i].weight0=b.ReadSingle(); weights[i].weight1=b.ReadSingle();
                weights[i].weight2=b.ReadSingle(); weights[i].weight3=b.ReadSingle();
            }
            var mesh = new Mesh {name=key,vertices=v,normals=normals,uv=uv,boneWeights=weights,bindposes=bind,subMeshCount=slots};
            for(int k=0;k<slots;k++)
            {
                int[] tri = new int[b.ReadInt32()];
                for(int j=tri.Length-1;j>=0;j--) tri[j]=b.ReadInt32();
                mesh.SetTriangles(tri,k);
            }
            mesh.RecalculateTangents();
            return mesh;
        }

        static readonly Mesh[] variants=new Mesh[4];
        static readonly Material[][] outfits=new Material[4][];
        // Only swap the gauntlet slot. Never mutate the shared normal outfit.
        static readonly Material[][] heated=new Material[4][];
        internal static void Heat(SkinnedMeshRenderer target,int index,bool active)
        {
            var normal=index==0?materials:outfits[index];
            if(active && heated[index]==null)
            {
                string key="Overload"+(index==0?"Skin":Wardrobe.Keys[index]);
                if(!Bytes.ContainsKey(key+".png")) return;
                var copy=(Material[])normal.Clone();
                copy[1]=SkinMaterial(normal[1].shader,key);
                heated[index]=copy;
            }
            target.sharedMaterials=active?heated[index]:normal;
        }

        internal static void Dress(SkinnedMeshRenderer target,int index)
        {
            if(index==0)
            {
                target.sharedMesh=mesh;
                target.sharedMaterials=materials;
                return;
            }
            if(!variants[index])
            {
                string key=Wardrobe.Keys[index];
                var mats=new Material[3];
                for(int i=0;i<mats.Length;i++) mats[i]=SkinMaterial(materials[0].shader,key+i);
                using(var b=new BinaryReader(new MemoryStream(Bytes[key])))
                    {
                    var bind=mesh.bindposes;
                    if(index==1)
                    {
                        var waist=bind[Coat.Waist];
                        int count=bind.Length;
                        Array.Resize(ref bind,count+CoatMotion.Count);
                        for(int j=count;j<bind.Length;j++) bind[j]=waist;
                    }
                    variants[index]=ReadMesh(b,b.ReadInt32(),bind,key,3);
                }
                outfits[index]=mats;
            }
            target.sharedMesh=variants[index];
            target.sharedMaterials=outfits[index];
        }

        internal static Transform[] Skin(Transform root, out SkinnedMeshRenderer renderer)
        {
            using (var b = new BinaryReader(new MemoryStream(Bytes["Skin"])))
            {
                int count = b.ReadInt32(), n = b.ReadInt32();
                var bones = new Transform[count];
                Parents = new int[count];
                Upper = new bool[count];
                for (int i=0;i<count;i++)
                {
                    Parents[i] = b.ReadInt32();
                    bones[i] = Child(root,Names[i]);
                }
                for (int i=0;i<count;i++)
                {
                    if (Parents[i]>=0) bones[i].SetParent(bones[Parents[i]],false);
                    for(int j=i;j>=0;j=Parents[j]) if(j==15) Upper[i]=true;
                    new Pose(b).Apply(bones[i]);
                }
                if (!mesh)
                {
                    var bind = new Matrix4x4[count];
                    for (int i=0;i<count;i++) bind[i] = bones[i].worldToLocalMatrix * root.localToWorldMatrix;
                    mesh=ReadMesh(b,n,bind,"E729",2);
                }
                renderer = root.gameObject.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = mesh;
                renderer.sharedMaterials = materials;
                renderer.bones = bones;
                renderer.rootBone = bones[0];
                renderer.localBounds = new Bounds(Vector3.up,Vector3.one*7);
                renderer.quality = SkinQuality.Bone4;
                renderer.updateWhenOffscreen = true;
                return bones;
            }
        }
    }
}
