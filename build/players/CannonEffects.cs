using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Doomfist
{
    internal sealed partial class CannonEffects : IDisposable
    {
        struct Element
        {
            public Vector3 a, b;
            public Color color;
            public float width;
            public bool glow;
        }

        readonly Mesh mesh = new Mesh { name = "Cannon Effects" };
        readonly Transform root;
        readonly Element[][] flare, bolt;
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

        public CannonEffects(GameObject owner, Material material, byte[] flash, byte[] pulse)
        {
            root = owner.transform;
            flare = Read(flash);
            bolt = Read(pulse);
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.MarkDynamic();
            owner.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        Vector3 right, up, forward;

        public void Begin(Camera camera)
        {
            mesh.Clear();

            var view = camera ? Quaternion.Inverse(root.rotation)*camera.transform.rotation : Quaternion.identity;
            right = view * Vector3.right;
            up = view * Vector3.up;
            forward = view * Vector3.forward;
            vertices.Clear();
            triangles.Clear();
            uv.Clear();
            colors.Clear();
        }

        public void End()
        {
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
        }

        public void Dispose() { UnityEngine.Object.Destroy(mesh); }
    }
}
