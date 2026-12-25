// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using static UnityEngine.Mathf;

namespace Doomfist
{
    internal sealed partial class StrikeArt
    {
        static readonly Color Violet=new Color(.49f,.15f,1);
        static readonly Color Rose=new Color(1,.045f,.39f);
        static readonly Color Fire=new Color(1,.09f,.015f);
        static readonly Color Lilac=new Color(.99f,.78f,1);
        bool radial;
        // Fade both ends of a stroke in texture space. A center vertex keeps
        // the hot core on the axis even when the tip is only a few pixels wide.
        void Stroke(Vector3 a,Vector3 b,Vector3 side,float wa,float wb,Color ca,Color cb)
        {
            var delta=b-a;
            var pad=delta.normalized*Min(wa*.85f,delta.magnitude*.35f);
            int n=vertices.Count;
            int steps=wb<wa*.4f?5:1;
            for(int i=0;i<=steps+2;i++)
            {
                float u=Clamp01((i-1f)/steps);
                var p=i==0?a-pad:i==steps+2?b+pad:Vector3.Lerp(a,b,u);
                var width=side*Lerp(wa,wb,u);
                var color=Color.Lerp(ca,cb,u);
                float v=i==0?-1:i==steps+2?1:0;
                Vertex(p-width,color,-1,v); Vertex(p,color,0,v); Vertex(p+width,color,1,v);
                if(i>0)
                {
                    for(int j=0;j<2;j++)
                    {
                        int k=n+(i-1)*3+j;
                        indices.Add(k); indices.Add(k+1); indices.Add(k+3);
                        indices.Add(k+3); indices.Add(k+1); indices.Add(k+4);
                    }
                }
            }
        }
        void Facet(Vector3 a,Vector3 b,Vector3 c,Color tint)
        {
            int n=vertices.Count;
            Vertex(a,tint); Vertex(b,tint); Vertex(c,tint);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
        }
        // Keep each torn wave crest tied to the same terrain lanes as the
        // damage front. Break the band at steps and blocked angular samples.
        void Breaker(float front,float t,float fade)
        {
            if(front<=.05f || fade<=0) return;
            for(int i=0;i<19;i++)
            {
                float start=Turn*(i+.42f*Noise(i+17))/19;
                float span=.19f+.29f*Noise(i+11);
                float height=(.41f+1.02f*Noise(i+14))*Clamp01(front*.19f)*fade;
                Vector3 last=Vector3.zero;
                bool split=true;
                for(int j=0;j<=26;j++)
                {
                    float u=j/26f;
                    float a=start+span*u;
                    float taper=Max(0,Sin(PI*u))*(1.56f-u);
                    float tooth=Noise(i*39+j);
                    float crest=height*taper*(.79f+.21f*tooth+.14f*Sin(15*u-31*t));
                    float r=front-.14f-.29f*Sin(a*7+t*16)-.31f*tooth*height;
                    if(r<.05f || !Surface(a,Min(r,front),out var p))
                    {
                        split=true;
                        continue;
                    }
                    if(!split && !Connect(p,last)) split=true;
                    last=p;
                    p.y+=.09f+crest*.16f;
                    var lip=Ray(a)*(.18f+.36f*tooth)+Vector3.up*(.24f+tooth*.15f);
                    Plume(p,lip*crest,fade,true,split);
                    split=false;
                    if(tooth>.69f && crest>.1f)
                    {
                        var tip=p-Ray(a)*crest*.86f+Vector3.up*(crest*.68f);
                        Facet(p,p+Ray(a+PI*.5f)*crest*.27f,tip,Tint(Iris,.64f*fade));
                        Beam(p,tip,Ray(a+PI*.5f),crest*.15f,0,Tint(Ice,fade),Tint(Violet,fade));
                    }
                }
            }
        }

        // Slabs break away in staggered groups. Their inner cut faces light
        // up first and recede into the ground after the wave has passed.
        void Rupture(float t,float front)
        {
            for(int i=0;i<23;i++)
            {
                float a=2.4f*i;
                float r=1.2f+Noise(i+43)*5.1f;
                float u=Clamp01((t-r/Rules.WaveSpeed)/(.31f+.28f*Noise(i+28)));
                if(u<=0 || u>=1 || r>front || !Surface(a,r,out var root)) continue;
                float rise=Clamp01(u*8)*(1-u)*(1-u);
                float height=(.61f+2.36f*Noise(i+63))*rise;
                var spoke=Ray(a);
                var side=Ray(a+PI*.5f);
                var v=(spoke*(.58f+Noise(i+52))+Vector3.up)*height;
                var tip=root+v;
                var left=root-side*height*.19f;
                var right=root+side*height*.33f;
                var cut=root+v*.64f-spoke*height*.21f;
                float fade=Clamp01(4*rise);
                Facet(left,right,tip,Tint(Ink,fade));
                Facet(left,cut,tip,Tint(Violet,fade));
                Facet(cut,right,tip,Tint(Iris,fade));
                Facet(cut,left,right,Tint(new Color(.08f,.065f,.18f),fade));
                Brush(cut,tip,side,height*.077f,0,Tint(Ice,fade));
                Brush(left,tip,side,height*.034f,0,Tint(Lilac,fade));
                Bloom(cut,.74f*height,Tint(Cobalt,.52f*fade),Vector3.up,side);
                var outer=tip+v*(.19f+.46f*Noise(i+35));
                Brush(tip,outer,side,height*.019f,0,Tint(Ice,fade));
            }
        }

        void Nova(float t)
        {
            float front=Rules.Front(t);
            float fade=Clamp01((.78f-t)*2.4f), crest=Clamp01((.52f-t)*7);
            float burst=Clamp01(1-t/.29f);
            float impulse=Clamp01(1-t/.42f);
            var y=Vector3.up;
            Bloom(y*.1f,Min(front,15)*1.36f,Tint(Iris,impulse*.74f),Vector3.right,Vector3.forward);
            for(int i=0;i<23;i++)
                Rift(i,i*2.4f,Min(front,6+Noise(i+6)*17),fade,true);
            Arc(front,3.5f,Tint(Iris,crest*.72f),-PI,Turn,0,.93f);
            Arc(front,1.1f,Tint(Cobalt,crest),-PI,Turn,0,.93f);
            Arc(front,.34f,Tint(Ice,crest),-PI,Turn,0,.93f);
            Breaker(front,t,crest);
            for(int i=0;i<9;i++)
            {
                float a=i*Turn/9+.55f*t+Noise(i+51)*.24f;
                Arc(front*(.81f+.13f*Noise(i+4)),1.3f,Tint(Lilac,crest*.82f),a,.22f+.38f*Noise(i+9),.31f,.78f,true);
                Arc(front*(.6f+.18f*Noise(i+7)),1.85f,Tint(Violet,crest),a+.17f,.24f+.32f*Noise(i+16),.16f,.84f,true);
            }
            Rupture(t,front);
            Bloom(y*.26f,10*burst,Tint(Violet,burst),Vector3.right,Vector3.forward);
            Bloom(y*.31f,6*burst,Tint(Ice,burst),Vector3.right,Vector3.forward);
            // Radial veins taper from a hot center into the receding edge.
            for(int i=0;i<39;i++)
            {
                float a=i*2.4f;
                float r=Min(front,.6f+Noise(i+31)*10);
                if(r<.1f || !Surface(a,r,out var end) || !Surface(a,r*.14f,out var start)
                    || !Rules.WaveStep(end.y-start.y)) continue;
                var side=Ray(a+PI*.5f);
                float w=(.04f+.25f*Noise(i+5))*impulse;
                Brush(start,end,side,w,0,Tint(Iris,impulse*.69f));
                Brush(start,end,side,w*.44f,0,Tint(i%3==1?Ice:Lilac,impulse));
            }
            for(int i=0;i<96 && impulse>0;i++)
            {
                float a=i*2.4f+Noise(i+61)*.15f;
                float u=Clamp01((t-.016f*Noise(i+19))/(.16f+.26f*Noise(i+13)));
                float r=(3+Noise(i+56)*11)*u;
                if(u>=1 || r>front || !Surface(a,r,out var p)) continue;
                p.y+=4*u*(1-u)*(.32f+Noise(i+21)*2.26f);
                var side=Ray(a+PI*.5f);
                var tail=p-(Ray(a)+y*.46f)*(.09f+Noise(i+22)*.83f);
                float light=Clamp01(4*(1-u));
                Bloom(p,.22f,Tint(Blue,.63f*light),side,y);
                Brush(p,tail,side,.024f+.035f*Noise(i+26),0,Tint(i%3==0?Lilac:Ice,light));
            }
            // A short pressure burst. Lit fragments follow individual ballistic arcs.
            for(int i=0;i<54;i++)
            {
                float a=i*2.4f;
                float u=Clamp01(t/(.38f+.38f*Noise(i+29)));
                float distance=(2+Noise(i+14)*9)*u;
                if(u>=1 || !Surface(a,distance,out var p)) continue;
                var side=Ray(a+PI*.5f);
                float altitude=4*u*(1-u)*(.42f+2.7f*Noise(i+52));
                p.y+=altitude;
                float size=(.062f+.24f*Noise(i+23))*Clamp01((1-u)*5);
                var axis=Ray(a+t*7)*size;
                var spike=(y*Cos(t*12+i)+Ray(a)*Sin(t*12+i))*size*1.52f;
                var tip=p+spike;
                var basePoint=p-spike*.68f;
                var l=p-axis;
                var r=p+side*size;
                var k=p+axis*.85f;
                Facet(tip,l,r,Tint(new Color(.18f,.16f,.29f),fade));
                Facet(tip,r,k,Tint(Ink,fade));
                Facet(basePoint,l,r,Tint(new Color(.3f,.29f,.48f),fade));
                Facet(basePoint,r,k,Tint(Ink,fade));
                Stroke(tip,l,side,size*.38f,.01f,Tint(Ice,fade),Tint(Violet,fade));
                if(burst<=0) continue;
                var q=Ray(a)*distance*.44f+y*.13f;
                Beam(q,p,side,.16f*burst,.012f,Tint(Violet,0),Tint(i%3==0?Lilac:Ice,burst));
                if(i%3==0)
                {
                    var b=Ray(a)*(.8f+distance*1.7f)+y*(.24f+altitude*.6f);
                    Stroke(y*.12f,b,side,.9f*burst,.01f,Tint(Pearl,burst),Tint(Violet,.12f*burst));
                    Bloom(b,.9f*burst,Tint(Blue,.75f*burst),side,y);
                }
            }
        }
    }
}
