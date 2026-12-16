using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Doomfist
{
    internal sealed class RocketJet : IDisposable
    {
        struct Element
        {
            public Vector3 a, b, c, d;
            public Color first, last;
            public float width;
            public bool glow;
        }

        readonly Mesh mesh = new Mesh { name = "Rocket Jet" };
        readonly Transform root;
        readonly Element[][] samples = new Element[191][];
        readonly List<Vector3> vertices = new List<Vector3>(10000);
        readonly List<Color> colors = new List<Color>(10000);
        readonly List<Vector2> uv = new List<Vector2>(10000);
        readonly List<int> triangles = new List<int>(15000);

        static Vector3 Point(BinaryReader r)
        {
            return new Vector3(-r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        }

        static Color Tint(BinaryReader r)
        {
            var rgb=new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            float light=rgb.maxColorComponent;
            if(light<.025f) return Color.clear;
            rgb/=light;
            rgb.a=Mathf.Min(.86f,light*.8f);
            return rgb;
        }

        public RocketJet(GameObject owner, Material material, byte[] bytes)
        {
            root = owner.transform;
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                for (int frame = 0; frame < samples.Length; frame++)
                {
                    var count = r.ReadInt32();
                    var lines = new Element[count];
                    for (int i = 0; i < count; i++)
                    {
                        lines[i].glow = r.ReadSingle() == 3;
                        lines[i].a = Point(r);
                        lines[i].b = Point(r);
                        lines[i].width = r.ReadSingle();
                        lines[i].first = lines[i].last = Tint(r);
                    }
                    int sheets = r.ReadInt32();
                    Array.Resize(ref lines, count + sheets);
                    for (int i = count; i < lines.Length; i++)
                    {
                        lines[i].a = Point(r);
                        lines[i].b = Point(r);
                        lines[i].first = Tint(r);
                        lines[i].c = Point(r);
                        lines[i].d = Point(r);
                        lines[i].last = Tint(r);
                    lines[i].first.a*=.48f;
                    lines[i].last.a*=.48f;
                    }
                    samples[frame] = lines;
                }
            }
            mesh.MarkDynamic();
            owner.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public void Draw(int frame, Camera camera)
        {
            mesh.Clear();
            if (frame >= 190) return;
            var view = camera ? Quaternion.Inverse(root.rotation)*camera.transform.rotation : Quaternion.identity;
            var right = view * Vector3.right;
            var up = view * Vector3.up;
            var forward = view * Vector3.forward;
            vertices.Clear();
            triangles.Clear();
            uv.Clear();
            colors.Clear();
            foreach (var item in samples[frame])
            {
                if(item.first.a==0 && item.last.a==0) continue;
                var e = item;
                if(e.width>0 && !e.glow && e.first.r>e.first.b)
                {
                    e.width*=2.25f;
                    e.first.g*=.65f;
                    e.last=Color.Lerp(e.last,Color.white,.62f);
                }
                var x = Vector2.zero;
                var y = Vector2.zero;
                if (e.glow)
                {
                    var center = e.a;
                    var side = right * e.width;
                    var height = up * e.width;
                    e.a = center - side - height;
                    e.b = center + side - height;
                    e.c = center - side + height;
                    e.d = center + side + height;
                    x = Vector2.right;
                    y = Vector2.up;
                }
                else if (e.width > 0)
                {
                    var along = (e.b-e.a).normalized;
                    var side = Vector3.Cross(forward,along).normalized * (1.24f*e.width);
                    var start = e.a - along*(e.width*.35f);
                    var end = e.b + along*(e.width*.35f);
                    e.a = start - side;
                    e.b = start + side;
                    e.c = end - side;
                    e.d = end + side;
                    x = Vector2.right;
                }
                int n = vertices.Count;
                vertices.Add(e.a);
                vertices.Add(e.b);
                vertices.Add(e.c);
                vertices.Add(e.d);
                colors.Add(e.first);
                colors.Add(e.first);
                colors.Add(e.last);
                colors.Add(e.last);
                uv.Add(Assets.IonUV(-x-y));
                uv.Add(Assets.IonUV(x-y));
                uv.Add(Assets.IonUV(-x+y));
                uv.Add(Assets.IonUV(x+y));
                triangles.Add(n);
                triangles.Add(n+1);
                triangles.Add(n+2);
                triangles.Add(n+1);
                triangles.Add(n+3);
                triangles.Add(n+2);
            }
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
        }

        public void Dispose() { UnityEngine.Object.Destroy(mesh); }
    }
}
