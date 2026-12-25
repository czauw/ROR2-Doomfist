// Offline exercise of the production geometry with the game math assembly.
using System;
using System.IO;
using UnityEngine;

namespace Doomfist
{
    static class Assets
    {
        internal static Vector2 IonUV(Vector2 signed) => (signed+Vector2.one)*.5f;
    }
    class GroundProjection
    {
        public bool Project(ref Vector3 v) { v.y=.09f; return true; }
    }
    static class OverloadCheck
    {
        static Vector3 Read(BinaryReader b) => new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
        static void Check(StrikeArt art,BinaryWriter file=null)
        {
            int n=art.vertices.Count;
            if(n>=65536 || art.uv.Count!=n || art.colors.Count!=n || art.indices.Count%3!=0)
                throw new InvalidDataException("Invalid mesh dimensions");
            file?.Write(n);
            file?.Write(art.indices.Count);
            for(int i=0;i<n;i++)
            {
                var p=art.vertices[i];
                var c=art.colors[i];
                var uv=art.uv[i];
                if(!float.IsFinite(p.sqrMagnitude+c.r+c.g+c.b+c.a+uv.x+uv.y) || p.sqrMagnitude>225 ||
                   c.a<0 || c.a>1) throw new InvalidDataException("Invalid vertex");
                if(file==null) continue;
                file.Write(p.x);file.Write(p.y);file.Write(p.z);
                file.Write(c.r);file.Write(c.g);file.Write(c.b);file.Write(c.a);
                file.Write(uv.x);file.Write(uv.y);
            }
            foreach(int i in art.indices)
            {
                if(i<0 || i>=n) throw new InvalidDataException("Index outside mesh");
                file?.Write(i);
            }
        }

        static void CheckMeteorAim()
        {
            float? terrain=100;
            bool Probe(Vector3 top,float distance,out Vector3 hit)
            {
                hit=new Vector3(top.x,terrain ?? 0,top.z);
                return terrain.HasValue && top.y>=hit.y && top.y-hit.y<=distance;
            }
            var aim=new MeteorAim(new Vector3(0,100,0));
            void Step(float? y,bool high,float x,float cameraBase,float? landingX,float? landingY)
            {
                terrain=y;
                aim.Move(Vector3.right*x,high,.02f,Probe);
                if(aim.Cursor.y!=cameraBase || aim.Landing?.x!=landingX || aim.Landing?.y!=landingY)
                    throw new Exception($"Meteor camera or landing lost at terrain {y}, high {high}, x {x}. Cursor ({aim.Cursor.x},{aim.Cursor.y},{aim.Cursor.z}), landing {aim.Landing?.x}/{aim.Landing?.y}, expected {cameraBase}/{landingX}/{landingY}");
            }
            Step(100,false,0,100,0,100);
            // Deep floor, empty space, zoom in midair, then a higher far bank.
            for(int i=0;i<60;i++) Step(i%2==0 ? -90f : (float?)null,i>20,.5f,100,0,100);
            Step(150,true,.5f,150,30.5f,150);
            Step(151,true,.5f,150,30.5f,150);
            Step(150,false,-.5f,150,30.5f,150);
            Step(115,false,1,150,31.5f,115);
            for(int i=0;i<40;i++) Step(115,i%2==0,0,150,31.5f,115);
            Step(150,false,-1,150,30.5f,150);
            Step(148,false,1,149.5f,31.5f,148);
            Step(148,false,0,149,31.5f,148);
            aim=new MeteorAim(new Vector3(0,100,0));
            Step(null,false,1,100,null,null);
            Step(-100,true,1,100,null,null);
            Step(100,false,1,100,3,100);
            // Return from a void to a bank above the held cursor while zoomed in.
            aim=new MeteorAim(new Vector3(0,100,0));
            Step(null,false,1,100,null,null);
            Step(-120,false,1,100,null,null);
            Step(145,false,1,145,3,145);
            Step(146,false,1,146,4,146);
            Console.WriteLine("Meteor cliff, void, zoom, return and step checks passed");
        }

        static void Main(string[] args)
        {
            CheckMeteorAim();
            var art=new StrikeArt();
            var floor=new GroundProjection();
            for(int i=0;i<=120;i++)
            {
                float t=i/120f;
                var d=i%2==0?Vector3.up:Vector3.forward;
                var view=i%3==0?d:i%3==1?-d:Vector3.right;
                art.Gauntlet(t,view,d,t,true,t,t,.221f,d*.2f);
                Check(art);
                art.Vents(t,view,d,t,true,t);Check(art);
                art.PunchBurst(t,view,d,floor,-1.3f);Check(art);
                if(t>=.64f && art.indices.Count!=0) throw new Exception("Lingering flash");
            }
            Console.WriteLine("363 mesh checks passed");
            if(args.Length<2) return;
            using var b=new BinaryReader(File.OpenRead(args[0]));
            using var dest=new BinaryWriter(File.Create(args[1]));
            while(b.BaseStream.Position<b.BaseStream.Length)
            {
                int k=b.ReadInt32();
                float time=b.ReadSingle(),age=b.ReadSingle(),power=b.ReadSingle(),phase=b.ReadSingle();
                float radius=b.ReadSingle();
                var view=Read(b);var facing=Read(b);var nose=Read(b);
                if(k==0) art.Gauntlet(time,view,facing,power,phase>=0,phase,age,radius,nose);
                if(k==1) art.Vents(time,view,facing,power,phase>=0,age);
                if(k==2) art.PunchBurst(age,view,facing,floor,-1.5f);
                Check(art,dest);
            }
        }
    }
}
