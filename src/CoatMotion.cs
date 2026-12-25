// SPDX-License-Identifier: MPL-2.0
using UnityEngine;
using static UnityEngine.Mathf;

namespace Doomfist
{
    // One damped spring per original coat weight cluster. The belt stays on
    // the animated waist. Adjacent clusters share tension along and across it.
    internal sealed class CoatMotion
    {
        const int Columns=13,Rows=7;
        internal const int Count=Columns*Rows;
        internal readonly Vector3[] Points=new Vector3[Count];
        readonly Vector3[] velocity=new Vector3[Count];
        Vector3 wind;
        float phase;

        internal void Advance(Vector3[] rest,Vector3 speed,float dt,bool reset)
        {
            if(reset)
            {
                rest.CopyTo(Points,0);
                System.Array.Clear(velocity,0,Count);
                wind=Vector3.zero;
                return;
            }
            int steps=Clamp(CeilToInt(dt*120),1,12);
            float h=dt/steps;
            var drag=new Vector3(-Clamp(speed.x,-12,12)*.02f,
                Clamp(-speed.y*.009f,-.07f,.22f),-Clamp(speed.z,-4,14)*.032f);
            for(int tick=0;tick<steps;tick++)
            {
                wind=Vector3.Lerp(wind,drag,1-Exp(-h*11));
                phase=Repeat(phase+h*(3.6f+14*wind.magnitude),PI*2);
                for(int i=0;i<Count;i++)
                {
                    int row=i/Columns,col=i%Columns;
                    float t=(row+1f)/Rows;
                    float free=t*t;
                    float fold=Sin(phase-2.5f*t+col*.84f);
                    float edge=Abs(col-6)/6f;
                    float drift=(.012f+wind.magnitude*.14f)*fold;
                    var goal=rest[i]+free*(wind+new Vector3(drift*.45f,
                        wind.sqrMagnitude*.78f+Abs(drift)*.45f,drift-.018f*edge));
                    float k=30-18*t;
                    velocity[i]+=((goal-Points[i])*(k*k)-velocity[i]*(1.42f*k))*h;
                    Points[i]+=velocity[i]*h;
                }
                for(int pass=0;pass<3;pass++)
                {
                    for(int i=0;i<Count;i++)
                    {
                        if(i>=Columns) Link(i-Columns,i,rest,.78f);
                        if(i%Columns!=0) Link(i-1,i,rest,.51f);
                        float t=(i/Columns+1f)/Rows;
                        var d=Vector3.ClampMagnitude(Points[i]-rest[i],.025f+.46f*t*t);
                        d.z=Min(d.z,.10f*t);
                        Points[i]=rest[i]+d;
                        Points[i].y=Max(.045f,Points[i].y);
                    }
                }
            }
        }
        void Link(int a,int b,Vector3[] rest,float stiffness)
        {
            var line=Points[b]-Points[a];
            float length=line.magnitude;
            if(length<.00001f) return;
            var correction=line*((length-(rest[b]-rest[a]).magnitude)*stiffness/length);
            float weight=b-a==1?.5f:.24f;
            Points[a]+=correction*weight;
            Points[b]-=correction*(1-weight);
        }
    }
}
