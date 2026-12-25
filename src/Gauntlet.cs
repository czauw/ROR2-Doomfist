// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using static UnityEngine.Mathf;

namespace Doomfist
{
    internal sealed partial class StrikeArt
    {
        static readonly Color Carbon=new Color(.045f,.012f,.076f);
        static readonly Color Cobalt=new Color(.06f,.33f,1);
        static readonly Color Frost=new Color(.43f,.9f,1);
        static readonly Color Furnace=new Color(.63f,.025f,.065f);
        static readonly Color Amber=new Color(1,.42f,.035f);

        void Brush(Vector3 a,Vector3 b,Vector3 side,float start,float end,Color c)
        {
            Vertex(a-side*start,c); Vertex(a+side*start,c);
            Vertex(b-side*end,c); Vertex(b+side*end,c);
            Join(vertices.Count-2);
        }

        static Vector3 Side(Vector3 view,Vector3 line)
        {
            var side=Vector3.Cross(view,line);
            if(side.sqrMagnitude<.0000001f)
                side=Vector3.Cross(view,Abs(view.y)<.9f?Vector3.up:Vector3.right);
            return side.normalized;
        }

        // All four wrist rigs point along local X, with the knuckles on -Y.
        static Vector3 Shell(float x,float angle,float r)
            => new Vector3(x,-Cos(angle)*r,Sin(angle)*r);

        void Spark(Vector3 from,Vector3 to,Vector3 view,float width,float light)
        {
            var side=Side(view,to-from);
            Beam(from,to,side,width*3,width*2,Tint(Iris,.43f*light),Tint(Cobalt,.24f*light));
            Brush(from,to,side,width,width*.67f,Tint(Cobalt,light));
            Brush(from,to,side,width*.43f,width*.27f,Tint(Frost,light));
        }

        internal void Gauntlet(float time,Vector3 view,Vector3 forward,float power,
            bool dash,float phase,float activation,float radius,Vector3 nose)
        {
            Clear();
            float burst=1-SmoothStep(0,1,activation/.24f);
            var right=Side(view,Vector3.up);
            var up=Vector3.Cross(view,right);
            // Four pressure points brighten together, then settle into a slow pulse.
            for(int i=0;i<4;i++)
            {
                var p=new Vector3(.295f,-.158f,(i-1.5f)*.092f);
                float pulse=.5f+.5f*Sin(time*7+i*.63f);
                float r=.098f+.034f*pulse+.067f*power;
                Bloom(p,2*r,Tint(Fire,.27f+.15f*pulse),up,right);
                Bloom(p,r,Tint(Amber,.43f+.31f*power),up,right);
                Bloom(p,r*.42f,Tint(Pearl,.3f+.65f*power),up,right);
            }
            if(burst>0)
            {
                float reach=.36f+.29f*SmoothStep(0,1,activation/.12f);
                Bloom(nose,.81f,Tint(Amber,.63f*burst),up,right);
                for(int i=0;i<12;i++)
                {
                    float a=i*2.4f;
                    var start=Shell(.19f,a,.14f);
                    var tip=Shell(.18f+Noise(i+5)*.22f,a,reach*(.68f+.43f*Noise(i)));
                    var side=Side(view,tip-start);
                    Brush(start,tip,side,.064f*burst,0,Tint(Fire,burst));
                    Brush(start,Vector3.Lerp(start,tip,.8f),side,.035f*burst,0,Tint(Pearl,burst));
                }
            }
            for(int i=0;i<7;i++)
            {
                float u=Repeat(time*(1.16f+.68f*Noise(i))+Noise(i+73),1);
                float pulse=Sin(PI*u);
                float size=pulse*pulse;
                float angle=2.4f*i+.17f;
                float x=-.15f+.49f*Noise(i+43);
                float l=(.08f+.14f*Noise(i+13))*(size+.54f*power+burst);
                var root=Shell(x,angle,radius*.76f);
                var bend=Shell(x-l*.53f,angle+.08f,radius+.026f*size);
                var tip=Shell(x-l,angle+.06f,radius+.064f*size);
                Facet(root,Shell(x-.04f,angle+.27f,radius),tip,Tint(Carbon,size));
                Facet(root,bend,tip,Tint(Furnace,size));
                // Share the middle of a single tapered flame. Two independent
                // camera-facing quads can separate into rectangles at grazing angles.
                var side=Side(view,tip-root);
                Beam(root,tip,side,.055f*size,.001f,Tint(Crimson,size),Tint(Plasma,0));
                Brush(root,tip,side,.018f*size,0,Tint(Amber,.83f*size));
            }
            for(int i=0;i<5;i++)
            {
                float clock=time*(1.33f+.14f*i)+Noise(i+92);
                float light=Clamp01((.24f+.14f*power-Repeat(clock,1))*19);
                if(i%3==0) light=Max(light,burst);
                if(light<=0) continue;
                int seed=FloorToInt(clock)%101+i*41;
                float a=i*2.4f+.67f+1.2f*Noise(seed+20);
                float r=radius+.044f+.046f*power+.022f*Sin(time*46+i);
                float w=.011f+.006f*power;
                var start=Shell(-.2f,a,.17f);
                var b=Shell(-.11f,a+.2f,r);
                var c=Shell(.035f,a+.16f,r+.06f*Noise(seed+1));
                var d=Shell(.066f,a+.36f,r);
                var e=Shell(.21f,a+.29f,r+.055f);
                Spark(start,b,view,w,light);
                Spark(b,c,view,w,light);
                Spark(c,d,view,w*1.4f,light);
                Spark(d,e,view,w,light);
                Spark(e,Shell(.302f,a+.19f,.136f),view,w,light);
                var branch=Shell(.09f,a-.18f,r+.05f);
                Spark(c,branch,view,.006f,light);
                Spark(branch,Shell(.18f,a-.13f,r+.14f),view,.004f,light);
            }
            for(int i=0;i<27;i++)
            {
                float u=Repeat(time*(1.1f+Noise(i)*1.36f)+Noise(i+11),1);
                float a=i*2.4f,x=.27f-.5f*Noise(i+100);
                var from=Shell(x,a,radius*.92f);
                var p=Shell(x-u*.22f,a+.06f*u,radius+u*(.04f+.22f*Noise(i+22)));
                float size=Sin(PI*u)*(.004f+.008f*Noise(i+1));
                Brush(p,Vector3.Lerp(p,from,.18f),Side(view,from-p),size,0,i%3==0?Carbon:i%3==1?Amber:Pearl);
            }
            if(dash) Wake(time,view,forward,phase,nose);
        }

        // Recorded nozzle centres are in elbow space and remain fixed during wrist tremor.
        internal void Vents(float time,Vector3 view,Vector3 forward,float power,bool dash,float activation)
        {
            Clear();
            for(int i=0;i<3;i++)
            {
                var p=i==0?new Vector3(.156f,-.193f,.054f):i==1?
                    new Vector3(.175f,.081f,-.137f):new Vector3(.192f,.169f,.089f);
                float u=Repeat(time*(1.04f+i*.16f)+.33f*i,1);
                float pressure=Max(Sin(PI*Clamp01(u/.4f)),Max(1-Clamp01(activation/.25f),power*.65f));
                if(pressure<.025f) continue;
                var dir=dash?-forward:new Vector3(-1,p.y*2,p.z*2).normalized;
                var side=Side(view,dir);
                float reach=.09f+.28f*pressure+(dash?.62f:0);
                for(int j=0;j<6;j++)
                {
                    var start=p+side*((j-2.5f)*.02f);
                    var end=start+dir*(reach*(.48f+.30f*Noise(i*17+j)+.28f*Sin(j*PI/5)+.10f*Sin(44*time+7*j)));
                    float w=.018f+.009f*pressure;
                    Brush(start,end,side,w,0,Tint(j%3==0?Furnace:Fire,pressure));
                    Brush(start,Vector3.Lerp(start,end,.66f),side,w*.66f,0,Tint(Amber,pressure));
                    Brush(start,Vector3.Lerp(start,end,.36f),side,w*.35f,0,Tint(Pearl,pressure));
                }
            }
        }
    }
}
