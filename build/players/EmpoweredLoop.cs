using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Doomfist
{
    internal sealed class EmpoweredLoop : IDisposable
    {
        struct Element
        {
            public Vector3 a, b, c, d;
            public Color color;
            public float width;
            public bool glow;
        }

        readonly Mesh mesh = new Mesh { name = "Empowered" };
        readonly Transform root;
        readonly Element[][] frames;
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
            return new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        }

        static Element[][] Read(byte[] asset)
        {
            byte[] bytes = asset;
            using (var r = new BinaryReader(new MemoryStream(bytes)))
            {
                var samples = new Element[r.ReadInt32()][];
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
                        lines[i].color = Tint(r);
                    }
                    samples[frame] = lines;
                }
                return samples;
            }
        }

        public GameObject Owner { get; private set; }

        public EmpoweredLoop(Transform parent, Material material, byte[] asset)
        {
            Owner = new GameObject("Arc") { layer = parent.gameObject.layer };
            root = Owner.transform;
            root.SetParent(parent, false);
            frames = Read(asset);
            mesh.MarkDynamic();
            Owner.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = Owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        Vector3 right, up, forward;

        public void Draw(float time, Camera camera, float amount)
        {
            Owner.SetActive(true);
            mesh.Clear();

            var view = camera ? Quaternion.Inverse(root.rotation)*camera.transform.rotation : Quaternion.identity;
            right = view * Vector3.right;
            up = view * Vector3.up;
            forward = view * Vector3.forward;
            vertices.Clear();
            triangles.Clear();
            uv.Clear();
            colors.Clear();
            var samples = frames[(int)(time * 60) % frames.Length];
            foreach (var item in samples)
            {
                var e = item;
                e.color *= amount;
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
                colors.Add(e.color);
                colors.Add(e.color);
                colors.Add(e.color);
                colors.Add(e.color);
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

        public void Hide()
        {
            if (Owner) Owner.SetActive(false);
        }

        public void Dispose()
        {
            Hide();
            UnityEngine.Object.Destroy(mesh);
            if (Owner) UnityEngine.Object.Destroy(Owner);
        }
    }
}
