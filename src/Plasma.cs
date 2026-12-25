// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using static UnityEngine.Mathf;

namespace Doomfist
{
    internal sealed partial class StrikeArt
    {
        static readonly Color Crimson=new Color(.84f,.012f,.092f);
        static readonly Color Plasma=new Color(1,.32f,.028f);
        static readonly Color Iris=new Color(.31f,.065f,1);

        void Flare(Vector3 p,Vector3 x,Vector3 y,float r,Color hue,Color core,float energy)
        {
            Bloom(p,r*1.94f,Tint(hue,.45f*energy),y,x);
            Bloom(p,r,Tint(hue,.9f*energy),y,x);
            Bloom(p,r*.39f,Tint(core,energy),y,x);
            Bloom(p,r*.17f,Tint(Color.white,energy),y,x);
            var axis=(x+y*.32f).normalized;
            var side=(y-x*.32f).normalized;
            var white=Tint(Color.white,energy);
            for(int i=-1;i<=1;i+=2)
            {
                Brush(p,p+axis*(r*1.46f*i),side,r*.045f,0,white);
                Brush(p,p+side*(r*.59f*i),axis,r*.055f,0,white);
            }
        }

        // A crescent of hot gas has a translucent belly, a torn dark lip
        // and a thin incandescent edge. Use actual 3D cross sections so
        // looking along the dash still reveals its central opening.
        int previousPlume;
        void Plume(Vector3 p,Vector3 offset,float light,bool cool,bool start)
        {
            var hue=cool?Iris:Crimson;
            var edge=cool?Violet:Plasma;
            var center=cool?Ice:Pearl;
            int n=vertices.Count;
            Vertex(p-offset*2.8f,Tint(hue,0));
            Vertex(p-offset*.83f,Tint(hue,.44f*light));
            Vertex(p+offset*.05f,Tint(hue,.94f*light));
            Vertex(p+offset*.48f,Tint(edge,light));
            Vertex(p+offset*.59f,Tint(center,light));
            Vertex(p+offset*.75f,Tint(Color.white,light));
            Vertex(p+offset*.9f,Tint(edge,.88f*light));
            Vertex(p+offset*1.1f,Tint(hue,.73f*light));
            Vertex(p+offset*1.32f,Tint(Carbon,.62f*light));
            Vertex(p+offset*2.8f,Tint(hue,0));
            // Splinters may have emitted additional vertices between sections.
            int last=previousPlume;
            previousPlume=n;
            if(start) return;
            for(int j=0;j<9;j++)
            {
                indices.Add(last+j); indices.Add(last+j+1); indices.Add(n+j);
                indices.Add(n+j); indices.Add(last+j+1); indices.Add(n+j+1);
            }
        }

        // Retain the four original plumes, with staggered, torn trailing edges.
        // Short fragments cross the gaps without enclosing the character.
        void Wake(float time,Vector3 view,Vector3 forward,float phase,Vector3 nose)
        {
            var x=Side(forward,Vector3.up);
            var y=Vector3.Cross(forward,x);
            var right=Side(view,Vector3.up);
            var up=Vector3.Cross(view,right);
            float launch=SmoothStep(0,1,phase*14);
            float length=4.9f*launch;
            if(launch>0)
            for(int k=0;k<4;k++)
            {
                bool cool=k==3;
                float angle=k==0?.25f:k==1?2.25f:k==2?4.42f:3.42f;
                float reach=length*(k==0?1.08f:k==1?.73f:k==2?.91f:.86f);
                const int columns=9;
                for(int j=0;j<=25;j++)
                {
                    float u=j/25f;
                    float envelope=Max(0,Sin(PI*u));
                    float r=.25f+.7f*Pow(Max(0,Sin(PI*Pow(u,.65f))),.85f)+
                        Sin(u*15-time*25+k)*(.03f+.055f*u);
                    float a=angle+.17f*Sin(u*5-time*9+k)+.22f*u*Sin(k*2.1f+u*4);
                    float span=(cool?.31f:.72f)*Pow(envelope,.35f)*
                        (1-.20f*SmoothStep(0,1,(u-.42f)*2));
                    for(int m=0;m<columns;m++)
                    {
                        float v=m*.25f-1;
                        float theta=a+v*span;
                        var spoke=x*Cos(theta)+y*Sin(theta);
                        float tear=(.18f*Sin(v*8+k+u*6-time*12)+.22f*Sin(v*15+k*3))*
                            SmoothStep(0,1,(u-.35f)/.65f);
                        var pos=nose+spoke*(r*(1+.12f*v*v))-forward*(reach*u-tear);
                        float near=SmoothStep(0,1,(-Vector3.Dot(view,spoke)-.05f)*1.55f);
                        float opacity=(1-.83f*near*SmoothStep(0,1,u*5))*
                            (1-SmoothStep(0,1,(u-.68f)/.32f));
                        float tearEnd=.74f+.12f*Sin(v*11+k*2.7f)+.10f*Sin(v*19-k);
                        opacity*=1-SmoothStep(0,1,(u-tearEnd)/.17f);
                        if(cool) opacity*=.78f;
                        float edge=Abs(v);
                        var body=cool?Cobalt:Crimson;
                        var rim=cool?Iris:k==2?Rose:Furnace;
                        var center=cool?Frost:Color.Lerp(Pearl,Amber,Clamp01(u*2));
                        var color=Color.Lerp(body,rim,edge);
                        if(edge<.72f) color=Color.Lerp(color,cool?Cobalt:Plasma,1-edge);
                        if(m==3) color=Color.Lerp(color,center,1-u*.93f);
                        int n=vertices.Count;
                        float feather=(1-.74f*edge*edge)*
                            (1-SmoothStep(.76f,1,edge)*SmoothStep(0,1,(u-.45f)/.4f));
                        Vertex(pos,Tint(color,launch*opacity*feather));
                        if(j==0 || m==0) continue;
                        indices.Add(n-columns-1); indices.Add(n-columns); indices.Add(n-1);
                        indices.Add(n-1); indices.Add(n-columns); indices.Add(n);
                    }
                }
                var prev=nose;
                for(int j=1;j<=7;j++)
                {
                    float a=angle+.39f*Sin(j*17+Floor(time*16));
                    var p=nose+(x*Cos(a)+y*Sin(a))*(.45f+.08f*j)-forward*(reach*j*.078f);
                    Spark(prev,p,view,.017f,launch*(1-j*.115f));
                    prev=p;
                }
            }
            // Independent tapered embers interrupt the fixed empty sectors.
            // Their roots, lengths and clocks differ, so they never form a ring.
            for(int i=0;i<9;i++)
            {
                float u=Repeat(time*(1.7f+.43f*Noise(i+31))+Noise(i+62),1);
                float life=Sin(PI*u);
                float a=i*2.4f+.45f+.20f*Sin(time*7+i);
                var spoke=x*Cos(a)+y*Sin(a);
                var p=nose+spoke*(.44f+.53f*u)-forward*(length*(.12f+.58f*u));
                var tip=p-forward*(.35f+.63f*Noise(i+37))+spoke*.10f;
                var side=Side(view,tip-p);
                float near=SmoothStep(0,1,-Vector3.Dot(view,spoke));
                float light=launch*life*(1-.67f*near)*(1-.48f*u);
                float w=(.10f+.085f*Noise(i+51))*life;
                Beam(p,tip,side,w*2,0,Tint(Crimson,.38f*light),Tint(Crimson,0));
                Brush(p,tip,side,w,0,Tint(i%5==0?Cobalt:Plasma,.77f*light));
                Brush(p,Vector3.Lerp(p,tip,.67f),side,w*.28f,0,Tint(i%5==0?Frost:Gold,.85f*light));
            }
            for(int i=0;i<17;i++)
            {
                float u=Repeat(time*(1.52f+Noise(i)*.61f)+Noise(i+9),1);
                var spoke=x*Cos(i*2.4f)+y*Sin(i*2.4f);
                var p=nose+spoke*(.71f+u*.94f)-forward*(u*length);
                Brush(p,p-forward*(.55f+.78f*Noise(i+8)),Side(view,forward),.047f*(1-u),0,
                    Tint(i%4==0?Frost:Gold,launch*(1-u)));
            }
            // Bright, compact leading mass with a broken, asymmetric edge.
            var front=nose+forward*.26f-view*.13f;
            Bloom(front,1.18f,Tint(Fire,.65f),up,right);
            for(int i=0;i<14;i++)
            {
                float a=i*Turn/14;
                var spoke=right*Cos(a)+up*Sin(a);
                float r=.38f+.10f*Sin(time*28+i*3);
                var side=up*Cos(a)-right*Sin(a);
                Brush(front,front+spoke*r,side,.21f,.065f,Plasma);
                Brush(front,front+spoke*(r*.76f),side,.154f,.02f,Gold);
            }
            Bloom(front,.72f,Pearl,up,right);
            Flare(front,right,up,.49f,Amber,Pearl,1);
        }

        internal void PunchBurst(float age,Vector3 view,Vector3 forward,GroundProjection surface,float floorOffset)
        {
            Clear();
            float hot=1-SmoothStep(0,1,age/.23f);
            float fade=1-SmoothStep(0,1,age/.64f);
            if(fade<=0) return;
            var right=Side(view,Vector3.up);
            var up=Vector3.Cross(view,right);
            float reach=.52f+2.42f*SmoothStep(0,1,age/.125f);
            var center=-view*.07f;
            if(hot>0)
            {
                Bloom(center,3.1f,Tint(Plasma,hot*.72f),up,right);
                for(int i=0;i<12;i++)
                {
                    float a=Turn*i/12+.14f;
                    var axis=right*Cos(a)+up*Sin(a);
                    var side=up*Cos(a)-right*Sin(a);
                    var p=center+axis*(reach*(.66f+.68f*Noise(73+i)));
                    float w=(.22f+.19f*Noise(i+8))*hot;
                    Brush(center,p,side,w,0,Tint(i%5==0?Cobalt:Plasma,hot*1.7f));
                    Brush(center,Vector3.Lerp(center,p,.78f),side,w*.46f,0,Tint(i%5==0?Ice:Pearl,hot));
                }
                Bloom(center,1.74f,Tint(Pearl,hot),up,right);
                Flare(center,right,up,1.67f,Amber,Pearl,hot);
            }
            for(int i=0;i<20;i++)
            {
                float a=i*2.4f;
                var d=(right*Cos(a)+up*Sin(a))*(4+10*Noise(i+43))+forward*(Noise(i+81)*9);
                var p=center+d*age-Vector3.up*(11*age*age);
                Brush(p,p-d*.065f,Side(view,d),.083f*fade,0,Tint(i%4==0?Frost:Gold,fade));
            }
            if(surface==null) return;
            // Only draw the broken skirt where there is terrain beneath the strike.
            float radius=.46f+age*11;
            for(int i=0;i<48;i++)
            {
                if(i%8>4) continue;
                var a=Ray(i*Turn/48)*radius;
                var b=Ray((i+1)*Turn/48)*radius;
                if(!surface.Project(ref a) || !surface.Project(ref b) || Abs(a.y-b.y)>.66f) continue;
                a.y+=floorOffset;
                b.y+=floorOffset;
                var side=Ray((i+.5f)*Turn/48);
                Brush(a,b,side,.139f*fade,.125f*fade,Tint(Iris,fade));
                Brush(a,b,side,.057f*fade,.043f*fade,Tint(Ice,fade));
                if(i%4==0) Facet(a,b,a+side*.33f+Vector3.up*(.53f*fade),Tint(Ink,.86f*fade));
            }
        }
    }
}
