using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Doomfist
{
    // One dynamic mesh per effect. Ground samples stay in the same local
    // coordinate frame as the radial strike or the forward damage lanes.
    internal sealed partial class StrikeArt
    {
        internal readonly List<Vector3> vertices=new List<Vector3>(6000);
        internal readonly List<Color> colors=new List<Color>(6000);
        internal readonly List<Vector2> uv=new List<Vector2>(6000);
        internal readonly List<int> indices=new List<int>(12000);
        static readonly Color Ice=new Color(.42f,.94f,1);
        static readonly Color Blue=new Color(.05f,.47f,1);
        static readonly Color Ember=new Color(1,.22f,.075f);
        static readonly Color Gold=new Color(1,.65f,.23f);
        static readonly Color Pearl=new Color(1,.98f,.84f);
        static readonly Color Ink=new Color(.055f,.055f,.11f);
        GroundProjection ground;
        Func<float,float> limit;
        Func<float,float,float> elevation;
        const float Turn=PI*2;
        static Vector3 Ray(float a) => new Vector3(Sin(a),0,Cos(a));
        static float Noise(int i) => ((i*7919+157)*((i*37)%137+1)%1009)/1009f;
        static Color Tint(Color c,float a) { c.a=Clamp01(a); return c; }
        void Clear()
        {
            vertices.Clear(); indices.Clear(); colors.Clear(); uv.Clear();
        }
        void Vertex(Vector3 p,Color c,float x=0,float y=0)
        {
            vertices.Add(p); colors.Add(c); uv.Add(Assets.IonUV(new Vector2(x,y)));
        }
        void Join(int i)
        {
            indices.Add(i-2); indices.Add(i-1); indices.Add(i);
            indices.Add(i); indices.Add(i-1); indices.Add(i+1);
        }
        void Beam(Vector3 a,Vector3 b,Vector3 side,float width,float tip,Color from,Color to)
        {
            Vertex(a-side*width,from,-1); Vertex(a+side*width,from,1);
            Vertex(b-side*tip,to,-1); Vertex(b+side*tip,to,1);
            Join(vertices.Count-2);
        }
        void Bloom(Vector3 p,float size,Color color,Vector3 up,Vector3 right)
        {
            var u=right*size;
            var v=up*size;
            Vertex(p-u-v,color,-1,-1); Vertex(p+u-v,color,1,-1);
            Vertex(p-u+v,color,-1,1); Vertex(p+u+v,color,1,1);
            Join(vertices.Count-2);
        }
        // Radial samples for the meteor, degree-indexed lanes for slam.
        bool Surface(float a,float r,out Vector3 p)
        {
            p=Ray(a)*r;
            if(ground!=null) return ground.Project(ref p);
            float d=a*Rad2Deg;
            if(r>limit(d)+.001f) return false;
            p.y=elevation(d,r)+.065f;
            return true;
        }
        void Arc(float radius,float width,Color color,float start=0,float length=Turn,
            float lift=0,float wobble=0,bool taper=false)
        {
            if(color.a<=0 || radius<.05f) return;
            bool prev=false;
            int count=ground==null?Max(8,CeilToInt(length*Rad2Deg)):Max(8,CeilToInt(radius*length*1.45f));
            for(int i=0;i<=count;i++)
            {
                float u=(float)i/count,a=start+length*u;
                float strength=taper?Sin(PI*u):1;
                float r=ground==null?Min(radius,limit(a*Rad2Deg)):radius;
                float noise=.56f+.26f*Sin(13*a+radius)+.18f*Sin(31*a-radius);
                if(radial) noise=.52f+.2f*Sin(7*a+radius*.12f)+.18f*Sin(19*a)+.12f*Sin(47*a-radius*.2f);
                r-=noise*wobble;
                float w=Min(r,width*strength);
                if(r<.06f || !Surface(a,r-w,out var inner) || !Surface(a,r,out var outer) ||
                    (ground==null?!Rules.WaveStep(inner.y-outer.y):Abs(inner.y-outer.y)>1.6f)) { prev=false;continue; }
                inner.y+=.04f;
                outer.y+=.04f+lift*noise*strength;
                var c=Tint(color,color.a*strength);
                int n=vertices.Count;
                Vertex(inner,c,-1);Vertex(outer,c,1);
                if(prev && Connect(vertices[n-2],inner) && Connect(vertices[n-1],outer)) Join(n);
                prev=true;
            }
        }
        bool Connect(Vector3 a,Vector3 b)
        {
            var d=a-b;
            if(ground!=null) return d.sqrMagnitude<2.56f;
            return Rules.WaveStep(d.y) && d.x*d.x+d.z*d.z<2.56f;
        }
        void Marker(float contraction,float opacity,bool aim,float phase)
        {
            var main=aim?Ice:Gold;
            var rim=aim?Blue:Ember;
            float pulse=.5f+.5f*Cos(phase*Turn);
            if(aim)
            {
                float u=Repeat(phase,1);
                float wave=Rules.PulseRadius(u);
                float glow=SmoothStep(0,1,u*9)*SmoothStep(0,1,(1-u)*7);
                // A soft wake behind the bright front, followed by a brief rim response.
                Arc(wave,Min(wave-Rules.Inner,3.4f),Tint(Blue,.54f*glow));
                Arc(wave,1.1f,Tint(Ice,.97f*glow));
                Arc(wave,.38f,Tint(Pearl,glow));
                float arrival=Clamp01(1-Abs(u-.91f)*11);
                Arc(Rules.Outer,2.25f,Tint(Ice,arrival*.64f));
            }
            Arc(Rules.Outer,1.25f,Tint(rim,.34f*opacity));
            Arc(Rules.Outer,.34f,Tint(main,.87f*opacity));
            Arc(Rules.Inner,1.8f,Tint(rim,.56f*opacity));
            Arc(Rules.Inner,.53f,Tint(Pearl,.93f*opacity));
            float r=Lerp(Rules.Outer-1,Rules.Inner+.65f,contraction);
            for(int i=0;i<4;i++)
            {
                float a=i*PI*.5f;
                float turn=aim?.05f*Sin(phase*Turn):.54f*contraction;
                Arc(r,1.22f,Tint(main,opacity),a+turn-.55f,1.1f,0,0,true);
                Arc(r,.48f,Tint(Pearl,opacity),a+turn-.32f,.64f,0,0,true);
                var side=Ray(a+PI*.5f);
                if(Surface(a,.25f,out var p) && Surface(a,2.65f+pulse*.58f,out var q) &&
                   Abs(p.y-q.y)<1.5f)
                    Beam(p,q,side,.48f,.01f,Tint(Pearl,opacity),Tint(main,opacity));
            }
            Bloom(Vector3.up*.18f,3.6f,Tint(rim,opacity*.68f),Vector3.forward,Vector3.right);
            Bloom(Vector3.up*.22f,1.25f,Tint(Pearl,opacity),Vector3.forward,Vector3.right);
        }
        // Tapered dark cut, hot seam, then a short luminous leading edge.
        void Rift(int seed,float angle,float reach,float fade,bool slam)
        {
            float r=.38f;
            if(!Surface(angle,r,out var p)) return;
            for(int j=0;j<32 && r<reach;j++)
            {
                int k=seed*37+j;
                float next=Min(reach,r+.55f+.84f*Noise(k));
                float a=angle+(Noise(k+17)-.5f)*Min(.16f,1.45f/next);
                if(slam && !radial && Abs(a)>Rules.WaveDegrees*.5f*Deg2Rad) break;
                if(!Surface(a,next,out var q) || (slam?!Rules.WaveStep(p.y-q.y):Abs(p.y-q.y)>1.4f)) break;
                var side=Vector3.Cross(Vector3.up,q-p).normalized;
                float w=(.21f+.22f*Noise(k+11))*(1-.75f*r/reach);
                var shadow=Tint(Ink,.96f*fade);
                Beam(p,q,side,w*1.85f,w*1.5f,shadow,shadow);
                var c=Tint(slam?(radial?Violet:Blue):Ember,fade);
                Beam(p,q,side,w*.95f,w*.58f,c,c);
                var edge=Tint(slam?Ice:Gold,fade*(.5f+.5f*Noise(k+7)));
                Beam(p,q,side,w*.37f,w*.08f,edge,edge);
                r=next;p=q;
            }
        }
        internal void Meteor(string key,float u,GroundProjection surface,Vector3 view,float height)
        {
            Clear();
            ground=surface;
            var right=Vector3.Cross(Vector3.up,view).normalized;
            if(right.sqrMagnitude<.1f) right=Vector3.right;
            var up=Vector3.Cross(view,right).normalized;
            if(key=="Target") { Marker(.78f,.95f,true,u); return; }
            if(key=="Lock") { Marker(1-(1-u)*(1-u),1,false,u);return; }
            if(key=="Fall" || key=="Rise")
            {
                bool fall=key=="Fall";
                float h=height;
                if(fall) Marker(1,1-u,false,u);
                else Arc(8*u,2,Tint(Ice,1-u));
                float fade=fall?1:Clamp01((1-u)*3)*Clamp01((u-.23f)*12);
                if(fade<=0) return;
                for(int i=0;i<6;i++)
                {
                    float a=Turn*i/6+u*1.1f;
                    var p=Ray(a)*.86f+Vector3.up*(h+.65f);
                    var q=Ray(a+.32f)*1.75f+Vector3.up*(fall?h+6+Noise(i)*7:Max(0,h-9));
                    var c=Tint(i%3==0?Gold:Ice,fade);
                    Beam(p,q,right,.48f,.01f,c,Tint(c,0));
                }
                return;
            }
            float t=u;
            float front=Min(Rules.Outer,t*Rules.WaveSpeed);
            float decay=Clamp01(1-t/.86f);
            float crest=Clamp01((.53f-t)*5);
            if(decay<=0)return;
            for(int i=0;i<11;i++)
                Rift(i,i*Turn/11+.08f*Noise(i),Min(front,5+Noise(i+12)*14),decay,false);
            Arc(front,3.25f,Tint(Ember,crest*.74f),0,Turn,1,.92f);
            Arc(front,.98f,Tint(Pearl,crest),0,Turn,.62f,.92f);
            for(int i=0;i<7;i++)
                Arc(front*.93f,1.5f,Tint(Gold,crest),i*Turn/7+t,.65f,1.4f,.5f,true);
            // A second, shorter shock lifts off the inner boundary.
            float echo=Clamp01((t-.075f)/.32f);
            float strength=Sin(echo*PI);
            if(strength>0)
            {
                float r=Rules.Inner*echo;
                Arc(r,2.1f,Tint(Ember,.75f*strength),0,Turn,.44f,.3f);
                for(int i=0;i<4;i++)
                    Arc(r,.86f,Tint(Gold,strength),i*Turn/4+echo*.45f,1.24f,.74f,.3f,true);
            }
            float flash=Clamp01(1-t/.24f);
            Bloom(Vector3.up*.45f,11*flash,Tint(Ember,flash),up,right);
            Bloom(Vector3.up*.65f,5*flash,Tint(Pearl,flash),up,right);
            for(int i=0;i<36;i++)
            {
                float a=i*2.4f;
                float f=Clamp01(t/(.26f+.39f*Noise(i+4)));
                if(f>=1)continue;
                float d=(4+Noise(i+45)*13)*f;
                if(!Surface(a,d,out var p))continue;
                float h=(1+Noise(i+22)*5)*4*f*(1-f);
                p.y+=h;
                var tail=p-(Ray(a)*d+Vector3.up*h)*(.12f+flash*.35f);
                Beam(tail,p,right,.015f,.09f+flash*.25f,Tint(Ember,0),Tint(i%4==0?Ice:Pearl,1-f));
            }
        }
        internal void Slam(float t,Func<float,float> reach,Func<float,float,float> height,bool super)
        {
            Clear();
            ground=null;limit=reach;elevation=height;radial=super;
            if(super) { Nova(t); return; }
            float front=Rules.Front(t);
            float fade=Clamp01((.78f-t)*2.6f);
            float crest=Clamp01((.49f-t)*8);
            float span=Rules.WaveDegrees*Deg2Rad;
            if(fade<=0)return;
            for(int i=0;i<7;i++)
                Rift(i,span*(i-3)/7,Min(front,13+Noise(i+2)*17),fade,true);
            // All three ground bands use the same clipped surface. No raised
            // crests, upward streaks or camera-facing blue sprites after contact.
            Arc(front,1.4f,Tint(Blue,crest*.84f),-span/2,span,0,.32f);
            Arc(front,.78f,Tint(Ice,crest),-span/2,span,0,.32f);
            Arc(front,.33f,Tint(Pearl,crest),-span/2,span,0,.32f);
        }
    }
}
