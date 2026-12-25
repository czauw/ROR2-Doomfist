// SPDX-License-Identifier: MPL-2.0
using RoR2;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Doomfist
{
    public sealed class PowerBlock : ActionState
    {
        bool released;
        public override void OnEnter()
        {
            base.OnEnter();
            F.BeginBlock();
            A.BeginGuard();
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            F.TickGuard(fixedAge);
            if(!inputBank.skill4.down) released=true;
            bool cancel=released && inputBank.skill4.justPressed;
            if(isAuthority && cancel) inputBank.skill4.hasPressBeenClaimed=true;
            if(fixedAge+.000001f>=Rules.GuardHold || cancel) Finish();
        }
        public override void OnExit()
        {
            if(F) F.EndBlock();
            if(F && A)
            {
                A.EndGuard();
                A.ReleaseGuard();
            }
            base.OnExit();
        }
    }

    internal sealed partial class Actor
    {
        static readonly string[] Openings={"2AF21C","2AF223"};
        static readonly string[] Impacts={
            "2AF214","2AF225","2AF231","2AF248","2AF2D7","2AF216",
            "2AF2F7","2AF219","2AF22B","2AF227","2AF2E1"};
        static readonly System.Random blockRandom=new System.Random();
        int nextOpening=blockRandom.Next(Openings.Length),lastImpact=-1;
        StrikeRenderer guard;
        Rules.GuardGate guardGate;
        readonly float[] hits=new float[Rules.RippleLimit];
        readonly Vector2[] offsets=new Vector2[Rules.RippleLimit];
        int cursor;
        float recoil;
        internal void BeginGuard()
        {
            Stop();
            if(!guard) guard=Assets.Child(transform,"Guard").gameObject.AddComponent<StrikeRenderer>();
            guard.gameObject.SetActive(true);
            action="Guard";
            Sound(Openings[nextOpening]);
            nextOpening=(nextOpening+1)%Openings.Length;
            guardPhase=step;
            guardAirTime=guardAirWeight=0;
            System.Array.Clear(strides,0,strides.Length);
            elapsed=0;
            recoil=-1;
            cursor=0;
            guardGate=default;
            for(int i=0;i<hits.Length;i++) hits[i]=-1;
            GlobalEventManager.onClientDamageNotified+=GuardHit;
        }
        internal void ReleaseGuard()
        {
            recoveryClip="GuardExit";
            recoveryFrame=0;
            recoveryFade=elapsed<.16f?0:.12f;
        }
        internal void EndGuard()
        {
            GlobalEventManager.onClientDamageNotified-=GuardHit;
            if(guard) guard.gameObject.SetActive(false);
            if(action=="Guard") action=null;
        }
        void GuardHit(DamageDealtMessage hit)
        {
            if(action!="Guard" || !f || hit.victim!=f.gameObject || hit.damage<=0 || !guardGate.Accept(elapsed)) return;
            // Share the ripple rate limit and keep consecutive impacts distinct.
            int index=blockRandom.Next(lastImpact<0?Impacts.Length:Impacts.Length-1);
            if(lastImpact>=0 && index>=lastImpact) index++;
            lastImpact=index;
            Sound(Impacts[index],gain:.76f);
            var p=transform.InverseTransformPoint(hit.position);
            offsets[cursor]=Vector2.ClampMagnitude(new Vector2(p.x,p.y-1.39f),.28f);
            hits[cursor]=elapsed;
            cursor=(cursor+1)%hits.Length;
            if(elapsed-recoil>.46f) recoil=elapsed;
        }
        static readonly string[] GuardSteps={"GuardStepF","GuardStepFR","GuardStepR","GuardStepBR",
            "GuardStepB","GuardStepBL","GuardStepL","GuardStepFL"};
        readonly float[] strides=new float[8];
        float guardPhase,guardAirTime,guardAirWeight;

        void DrawGuard()
        {
            float dt=Time.deltaTime;
            var motor=f.Body.characterMotor;
            Vector3 v=transform.InverseTransformDirection(motor.velocity);
            float speed=Sqrt(v.x*v.x+v.z*v.z);
            float lower=elapsed-Rules.GuardLower;
            float blend=SmoothStep(0,1,Min(elapsed/.18f,(Rules.GuardEnd-elapsed)/.22f));
            string pose=elapsed<Rules.GuardEnter?"GuardEnter":lower<0?"GuardHold":"GuardExit";
            float sample=elapsed<Rules.GuardEnter?elapsed*60:lower<0?Repeat(elapsed-Rules.GuardEnter,1.2f)*60:lower*60;
            // Move has already provided the ordinary pose for entry and release.
            // Build a weighted mixture without overwriting the residual motion on a reversal.
            float angle=Repeat(Atan2(v.x,v.z)*4/PI,8);
            int first=FloorToInt(angle)%8;
            float fraction=angle-Floor(angle);
            float walk=motor.isGrounded?SmoothStep(0,1,(speed-.15f)/1.7f):0;
            float smoothing=1-Exp(-dt/.075f);
            float sum=0;
            for(int i=0;i<8;i++)
            {
                float goal=i==first?1-fraction:i==(first+1)%8?fraction:0;
                strides[i]=Lerp(strides[i],goal*walk,smoothing);
                sum+=strides[i];
            }
            guardPhase=Repeat(guardPhase+dt*Clamp(speed/2.5f,.65f,2.65f)*Clamp01(sum*4),1);
            guardAirWeight=MoveTowards(guardAirWeight,motor.isGrounded?0:1,dt/.13f);
            if(!motor.isGrounded) guardAirTime+=dt;
            else if(guardAirWeight==0) guardAirTime=0;
            float ground=blend*(1-guardAirWeight);
            float total=1-blend;
            float idle=ground*(1-Clamp01(sum));
            total+=idle;
            if(idle>0) Sample(pose,sample,idle/total);
            for(int i=0;i<8;i++)
            {
                float contribution=ground*strides[i];
                if(contribution<.0001f) continue;
                total+=contribution;
                Sample(GuardSteps[i],guardPhase*30,contribution/total);
            }
            if(guardAirWeight>0)
            {
                float air=guardAirWeight*blend;
                float jump=1-SmoothStep(0,1,(guardAirTime-.065f)/.1f);
                float drop=SmoothStep(0,1,(guardAirTime-.21f)/.15f)*SmoothStep(0,1,-v.y/5);
                float rise=air*jump;
                float hang=air*(1-jump)*(1-drop);
                total+=rise;
                if(rise>0) Sample("GuardStepJump",guardAirTime*30,rise/total);
                total+=hang;
                if(hang>0) Sample("GuardStepAir",(guardAirTime-.1f)*30,hang/total);
                if(air*drop>0) Sample("GuardStepDrop",.5f,air*drop);
            }
            // Preserve the raised fist and let the legs continue through recoil.
            Sample(pose,sample,blend,true);
            float age=elapsed-recoil;
            if(age<28f/60 && lower<0)
                Sample("GuardRecoil",age*60,Clamp01(-lower*10)*SmoothStep(0,1,age/.055f),true);
            var fist=transform.InverseTransformPoint(Vector3.Lerp(bones[50].position,bones[57].position,.75f));
            guard.art.Guard(elapsed,fist,hits,offsets);
            guard.Upload();
        }
    }

    internal sealed partial class StrikeArt
    {
        internal void Guard(float time,Vector3 fist,float[] hits,Vector2[] offsets)
        {
            Clear();
            var x=Vector3.right;
            var y=Vector3.up;
            float fade=Clamp01(Min(time/.35f,1-(time-Rules.GuardLower)/.28f));
            float pulse=.32f+.04f*Sin(time*7);
            Bloom(fist,.67f,Tint(Blue,pulse*fade),y,x);
            Bloom(fist,.55f,Tint(Blue,pulse*fade),y,Vector3.forward);
            Bloom(fist,.52f,Tint(Ice,.18f*fade),x,Vector3.forward);
            for(int i=0;i<hits.Length;i++)
            {
                float u=(time-hits[i])/Rules.RippleLife;
                if(u<0 || u>=1) continue;
                Vector3 center=new Vector3(offsets[i].x,1.39f+offsets[i].y,1.21f);
                float a=(1-u)*(1-u);
                float r=.07f+.67f*(1-a);
                Bloom(center,.46f,Tint(Ice,.8f*a*a),y,x);
                for(int j=0;j<=48;j++)
                {
                    float angle=j*Turn/48;
                    Vector3 d=x*Cos(angle)+y*Sin(angle);
                    Vertex(center+d*(r-.062f),Tint(Blue,1-u),-1);
                    Vertex(center+d*(r+.03f),Tint(Ice,1-u),1);
                    if(j>0) Join(vertices.Count-2);
                }
                for(int j=0;j<10;j++)
                {
                    float angle=(j+Noise(j+i*17))*Turn/10+i;
                    Vector3 d=x*Cos(angle)+y*Sin(angle);
                    var tip=center+d*(.09f+(1-a)*(.52f+.48f*Noise(j+7)))-y*(u*u*.4f);
                    Beam(tip-d*.17f*a,tip,Vector3.Cross(Vector3.forward,d),.008f,.026f,
                        Tint(Blue,a),Tint(j%3==0?Gold:Ice,1-u));
                }
            }
        }
    }
}
