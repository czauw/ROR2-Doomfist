using UnityEngine;

namespace Doomfist
{
    // Share the handoff player's dynamic mesh, camera basis and muzzle flash.
    internal sealed partial class CannonEffects
    {
        internal const float Lifetime=.17f;

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tail,Color tip,bool glow)
        {
            int n=vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            colors.Add(tail); colors.Add(tail); colors.Add(tip); colors.Add(tip);
            var v=glow?Vector2.up:Vector2.zero;
            uv.Add(Assets.IonUV(Vector2.left-v)); uv.Add(Assets.IonUV(Vector2.right-v));
            uv.Add(Assets.IonUV(Vector2.left+v)); uv.Add(Assets.IonUV(Vector2.right+v));
            triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
            triangles.Add(n+1); triangles.Add(n+3); triangles.Add(n+2);
        }

        void Glow(Vector3 center,float radius,Color color)
        {
            var w=right*radius;
            var h=up*radius;
            Quad(center-w-h,center+w-h,center-w+h,center+w+h,color,color,true);
        }

        internal void Draw(float age,Vector3[] endpoints)
        {
            int frame=(int)(age*60);
            if(frame<flare.Length)
            {
                foreach(var e in flare[frame])
                {
                    var color=Assets.Pulse(e.color);
                    if(e.glow) Glow(e.a,e.width*1.65f,color);
                    else
                    {
                        var edge=Vector3.Cross(forward,e.b-e.a).normalized*(e.width*3);
                        Quad(e.a-edge,e.a+edge,e.b-edge*.2f,e.b+edge*.2f,color,color,false);
                    }
                }
            }
            float flash=Mathf.Clamp01(1-age/.065f);
            if(flash>0) Glow(Vector3.forward*.16f,.26f*flash,new Color(1,.96f,.81f,flash));

            // Hits are instant. Compress the tracer travel at long range so even a
            // distant pellet reaches its own ray hit before the mesh fades out.
            float fade=Mathf.Clamp01((Lifetime-age)/.07f);
            for(int i=0;i<endpoints.Length;i++)
            {
                var end=root.InverseTransformPoint(endpoints[i]);
                float distance=end.magnitude;
                if(distance<.01f) continue;
                float speed=Mathf.Max(300+17*(i%4),distance/.105f);
                float travel=.6f+age*speed;
                var dir=end/distance;
                var head=dir*Mathf.Min(distance,travel);
                var side=Vector3.Cross(forward,dir).normalized;
                if(side.sqrMagnitude<.1f) side=right;
                float length=Mathf.Min(distance,3.4f+i%3+distance*.043f);
                var tail=dir*Mathf.Max(0,Mathf.Min(distance,travel)-length);
                float size=1+Mathf.Min(head.magnitude,80)*.024f;
                float linger=Mathf.Clamp01(1-(travel-distance)/(speed*.085f));
                float alpha=fade*linger;
                if(alpha<=0) continue;
                var tint=i%3==0?new Color(1,.29f,.065f,alpha):new Color(.06f,.74f,1,alpha);
                var white=new Color(1,.99f,.89f,alpha);
                var w=side*(bolt[0][0].width*size*2.1f);
                Quad(tail-w*.25f,tail+w*.25f,head-w,head+w,Color.clear,tint,false);
                w*=.43f;
                Quad(tail-w*.12f,tail+w*.12f,head-w,head+w,tint,white,false);
                float radius=bolt[0][1].width*size;
                Glow(head,radius*1.85f,tint);
                Glow(head,radius*.86f,white);
            }
        }
    }
}
