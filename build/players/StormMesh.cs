using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Doomfist
{
    // Each sample stores line segments, chips, dust, light sprites and ground fissures.
    internal sealed class StormMesh : IDisposable
    {
        struct Element
        {
            public int kind;
            public Vector3 a, b;
            public float width;
            public Color color;
        }

        readonly Element[][] frames;
        readonly Mesh mesh = new Mesh { name = "Thunder Storm" };
        readonly List<Vector2> uv = new List<Vector2>(18000);
        readonly List<Vector3> vertices = new List<Vector3>(18000);
        readonly List<Color> colors = new List<Color>(18000);
        readonly List<int> indices = new List<int>(54000);
        
        Vector3 right, up, view;
        
        
        readonly Func<Camera> cameraProvider;
        readonly Vector3[] history = new Vector3[30];
        int samples;
        float previousTime;

        public void ResetTrail() { samples = 0; }

        void Record(Vector3 feet)
        {
            int steps = samples == 0 ? 1 : Mathf.Clamp(Mathf.FloorToInt((Time.time-previousTime)*60),0,30);
            if (steps == 0) return;
            Vector3 last = samples == 0 ? feet : history[0];
            Array.Copy(history,0,history,steps,history.Length-steps);
            for (int i=0; i<steps; i++) history[i] = Vector3.Lerp(feet,last,i/(float)steps);
            previousTime = samples == 0 ? Time.time : previousTime + steps/60f;
            samples = Mathf.Min(30,samples+steps);
        }

        Vector3 TrailCorrection(int frame, int age, Quaternion inverse)
        {
            var movement = inverse * (history[Mathf.Min(age,samples-1)] - history[0]);
            return (movement - (Path(frame-age)-Path(frame))) * Mathf.SmoothStep(0,1,age/8f);
        }

        public StormMesh(GameObject owner, byte[] data, int count, Func<Camera> provider)
        {
            cameraProvider = provider;
            frames = new Element[count][];
            using (var r = new BinaryReader(new MemoryStream(data)))
            {
                for (int i = 0; i < count; i++)
                {
                    var row = frames[i] = new Element[r.ReadInt32()];
                    for (int j = 0; j < row.Length; j++)
                    {
                        row[j].kind = (int)r.ReadSingle();
                        row[j].a = Assets.Vector(r);
                        row[j].b = Assets.Vector(r);
                        row[j].width = r.ReadSingle();
                        row[j].color = new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    }
                }
            }
            mesh.MarkDynamic();
            owner.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = owner.AddComponent<MeshRenderer>();
            renderer.receiveShadows = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            
            renderer.sharedMaterial = Assets.Ion;
            transform = owner.transform;
        }

        readonly Transform transform;
        public static Vector3 Path(int frame)
        {
            float u = Mathf.Clamp01((frame - 15) / 95f);
            return new Vector3(0, 11.6f*u*(1-u), -7.5f*Mathf.Pow(1-u,1.22f));
        }

        void Vertex(Vector3 p, Color color, Vector2 coord=default)
        {
            vertices.Add(p); uv.Add(Assets.IonUV(coord));
            colors.Add(color);
        }

        void Triangle(int a, int b, int c)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        void Ribbon(Vector3 a, Vector3 b, float width, Color tint)
        {
            var side = Vector3.Cross(view, b-a).normalized * width;
            int n = vertices.Count;
            Vertex(a-side,tint,Vector2.left); Vertex(b-side,tint,Vector2.left);
            Vertex(b+side,tint,Vector2.right); Vertex(a+side,tint,Vector2.right);
            Triangle(n,n+1,n+2); Triangle(n,n+2,n+3);
        }

        void Puff(Vector3 p, float width, Color tint)
        {
            int n = vertices.Count;
            Vertex(p,tint);
            
            for (int j = 0; j < 10; j++)
            {
                float a = j * Mathf.PI * .2f;
                Vertex(p + width * (right*Mathf.Cos(a)+up*Mathf.Sin(a)),tint,new Vector2(Mathf.Cos(a),Mathf.Sin(a)));
                Triangle(n,n+1+j,n+1+(j+1)%10);
            }
        }

        void Chip(Vector3 p, Vector3 angles, float size)
        {
            var q = Quaternion.Euler(angles * Mathf.Rad2Deg);
            Vector3 x = q * Vector3.right * size, y = q * Vector3.up * size;
            Vector3 z = q * Vector3.forward * size;
            int n = vertices.Count;
            Color dark = new Color(.25f,.43f,.62f,.78f), light = new Color(.41f,.53f,.69f);
            Vertex(p+y*1.45f,light); Vertex(p-y,dark);
            Vertex(p+x,dark); Vertex(p+z,light); Vertex(p-x,dark); Vertex(p-z,dark);
            for (int j=0;j<4;j++)
            {
                Triangle(n,n+2+j,n+2+(j+1)%4);
                Triangle(n+1,n+2+j,n+2+(j+1)%4);
            }
        }

        public void Draw(float pose, Vector3 basePoint, Quaternion direction, float radius, float angle, bool follow = false, bool super = false)
        {
            Clear();
            int frame = (int)pose;
            if (frame >= frames.Length) return;
            float blend = super ? pose-frame : 0;
            var next = frames[Mathf.Min(frame+1,frames.Length-1)];
            transform.SetPositionAndRotation(basePoint,direction);
            var camera = cameraProvider != null ? cameraProvider() : Camera.main;
            var local = Quaternion.Inverse(direction) * (camera ? camera.transform.rotation : direction);
            right = local * Vector3.right;
            up = local * Vector3.up;
            view = local * Vector3.forward;
            if (follow) Record(basePoint);
            int index = -1;
            int age = 0, branches = 0;
            var inverse = Quaternion.Inverse(direction);
            foreach (var source in frames[frame])
            {
                index++;
                var e=source;
                if(blend>0 && index<73 && index<next.Length && next[index].kind==e.kind)
                {
                    var target=next[index];
                    e.a=Vector3.Lerp(e.a,target.a,blend);
                    e.b=Vector3.Lerp(e.b,target.b,blend);
                    e.width=Mathf.Lerp(e.width,target.width,blend);
                    e.color=Color.Lerp(e.color,target.color,blend);
                }
                Vector3 a = e.a, b = e.b;
                a.x = -a.x;
                bool line = e.kind == 0 || e.kind == 4;
                if (line) b.x = -b.x;
                // Air samples start with a halo and four 18-segment coils.
                if (follow && index >= 73)
                {
                    if (branches > 0)
                    {
                        var shift = TrailCorrection(frame,age,inverse);
                        a += shift;
                        b += shift;
                        branches--;
                    }
                    else
                    {
                        if (age >= Mathf.Min(29,frame-13)) age = 0;
                        a += TrailCorrection(frame,age,inverse);
                        age++;
                        b += TrailCorrection(frame,age,inverse);
                        if (age == 8 || age == 17 || age == 21) branches = 5;
                    }
                }
                Color c = e.color;
                if (e.kind == 1) Chip(a,b,e.width);
                else if (e.kind == 2) Puff(a,e.width,new Color(.61f,.52f,.44f,c.r));
                else if (e.kind == 3) Puff(a,e.width,new Color(.12f,.61f,1,Mathf.Clamp01(c.b*.41f)));
                else if (e.kind == 4) Ribbon(a,b,e.width,new Color(.18f,.71f,1f,.83f));
                else
                {
                    Color glow = c.b > c.r ? new Color(.06f,.41f,1,.24f) : new Color(1,.49f,.09f,.32f);
                    Ribbon(a,b,e.width*2.7f,glow);
                    c = Assets.Pulse(c);
                    Ribbon(a,b,e.width*1.15f,c);
                }
            }
            mesh.SetVertices(vertices);
            if(super)
            {
                for(int i=0;i<colors.Count;i++)
                {
                    var c=colors[i];
                    float k=Mathf.Clamp01(c.r+.32f*c.g);
                    var hue=Color.Lerp(new Color(.38f,.09f,1),new Color(.3f,.93f,1),k);
                    hue.a=c.a;
                    colors[i]=hue;
                }
            }
            mesh.SetColors(colors); mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
        }

        public void Clear()
        {
            vertices.Clear(); uv.Clear();
            colors.Clear();
            indices.Clear();
            mesh.Clear();
        }

        public void Dispose()
        {
            
            UnityEngine.Object.Destroy(mesh);
        }
    }
}
