using System;
using RoR2;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

namespace Doomfist
{
    // The lobby and the player use the same mesh and clip table. The player keeps
    // the template's invisible rig for item attachments, aim origin and hurtboxes.
    [DefaultExecutionOrder(800)]
    internal sealed class Actor : MonoBehaviour
    {
        static readonly string[] Runs={"RunF","RunFR","RunR","RunBR","RunB","RunBL","RunL","RunFL"};
        static readonly string[] Aim={"AimDown90","AimDown75","AimDown60","AimDown45","AimDown30","AimDown15",
            "AimFlat","AimUp15","AimUp30","AimUp45","AimUp60","AimUp75","AimUp90"};
        Fighter f;
        internal CharacterBody SoundBody => f ? f.Body : null;
        Transform[] bones;
        SkinnedMeshRenderer skin;
        bool bound;
        int shot,slam,refill,stock=-1;
        static readonly string[] Shots={"2AE3EC","2AE423","2AE3F7","2AE449","2AE3FA"};
        static readonly string[] Slams={"2AAD8D","2AAD18","2AACC8","2AACCB"};
        static readonly string[] Refills={"2AD471","2AD472","2AD46E","2AD470"};
        Empowered power;
        RocketJet jet;
        CannonEffects cannon;
        Transform jetRoot, muzzle;
        GameObject trail;
        StormMesh storm;
        float time,step,landing=10,stop=10;
        Rules.AirPose airborne;
        string lastRun,adjacentRun;
        float runFrame,runBlend;
        float yaw, twist;
        bool hasYaw;
        Rules.Pivot pivot;
        PostProcessVolume lobbyFocus;
        string action;
        int initial,frames;
        float frame,rate,elapsed,flash=10;
        Vector3 facing,fireOffset,shotOrigin;
        Quaternion shotRotation;
        Vector3[] pelletEnds;
        bool blue;
        float chargeFrom,dashFrom,dashTo,recoveryFrame,recoveryFade,punchStart;
        string recoveryClip;
        internal Camera View
        {
            get
            {
                foreach(var rig in CameraRigController.readOnlyInstancesList)
                    if(rig && rig.sceneCam && rig.localUserViewer!=null) return rig.sceneCam;
                return Camera.main;
            }
        }
        void Awake()
        {
            transform.localScale=Vector3.one*Assets.ModelScale;
            bones=Assets.Skin(transform,out skin);
            Sample("LobbyIntro",0);
        }
        void OnEnable() { time=0; }
        internal void Bind(Fighter fighter)
        {
            f=fighter;
            foreach(var render in transform.parent.GetComponentsInChildren<Renderer>(true))
                if(render && render!=skin && !render.transform.IsChildOf(transform)) render.forceRenderingOff=true;
            bound=true;
            var child=Assets.Child(transform,"Gauntlet").gameObject;
            child.SetActive(false);
            power=child.AddComponent<Empowered>();
            power.ion=Assets.Ion;
            power.wrist=bones[50];
            power.arc=Assets.Bytes["Arc"];
            power.vent=Assets.Bytes["Vent"];
            power.tremor=Assets.Bytes["Tremor"];
            child.SetActive(true);
            Sample("Cannon",20);
            var p=Assets.Bytes["CannonOffset"];
            fireOffset=new Vector3(BitConverter.ToSingle(p,0),BitConverter.ToSingle(p,4),BitConverter.ToSingle(p,8))
                       -transform.InverseTransformPoint(bones[22].position);
            Sample("IdleBreath",0);
        }

        void Sample(string clip,float sample,float weight=1,bool upper=false)
        {
            var poses=Assets.Clips[clip];
            int count=poses.Length/bones.Length;
            sample=Mathf.Clamp(sample,0,count-1);
            int a=(int)sample,b=Math.Min(a+1,count-1);
            float blend=sample-a;
            for(int i=0;i<bones.Length;i++)
            {
                if(upper && !Assets.Upper[i]) continue;
                var one=poses[a*bones.Length+i];
                var two=poses[b*bones.Length+i];
                var t=bones[i];
                var p=Vector3.Lerp(one.p,two.p,blend);
                var q=Quaternion.Lerp(one.q,two.q,blend);
                t.localPosition=weight==1?p:Vector3.Lerp(t.localPosition,p,weight);
                t.localRotation=weight==1?q:Quaternion.Lerp(t.localRotation,q,weight);
            }
        }
        // Track the planted feet in world space. The template rig can rotate
        // underneath this actor every update, even while the player stands still.
        void Face(Vector3 dir,float dt)
        {
            if(dir.sqrMagnitude<.01f) return;
            float targetYaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            var motor=f.Body.characterMotor;
            var velocity=motor.velocity;
            velocity.y=0;
            bool free=action==null || action=="Charge" || action=="Cannon";
            if(!hasYaw || !free)
            {
                yaw=targetYaw;
                pivot=default;
                hasYaw=true;
            }
            else if(!motor.isGrounded || velocity.sqrMagnitude>1)
            {
                yaw=Mathf.MoveTowardsAngle(yaw,targetYaw,dt*720);
                pivot=default;
            }
            else
            {
                yaw+=pivot.Advance(Mathf.DeltaAngle(yaw,targetYaw),dt);
            }
            yaw=Mathf.DeltaAngle(0,yaw);
            transform.rotation=Quaternion.Euler(0,yaw,0);
            twist=Mathf.Clamp(Mathf.DeltaAngle(yaw,targetYaw),-55,55);
        }

        void Move(float dt)
        {
            var motor=f.Body.characterMotor;
            var v=transform.InverseTransformDirection(motor.velocity);
            float vertical=v.y;
            v.y=0;
            float speed=v.magnitude;
            if(!motor.isGrounded)
            {
                airborne.Advance(vertical,dt);
                if(airborne.Blend<1)
                {
                    if(airborne.Rise<10) Sample("JumpRise",airborne.Rise);
                    else Sample("AirPose",airborne.Rise-10);
                }
                if(airborne.Blend>0) Sample("FallPose",airborne.Fall,airborne.Blend);
                landing=0;
                stop=10;
                lastRun=null;
            }
            else
            {
                airborne=default;
                if(speed>1)
                {
                    bool sprint=f.Body.isSprinting && v.z>speed*.85f;
                    float i=Mathf.Repeat(Mathf.Atan2(v.x,v.z)*4/Mathf.PI,8);
                    // A tiny negative angle can round up to 8 after wrapping.
                    int sector=(int)i%Runs.Length;
                    float period=sprint?30:38;
                    step=Mathf.Repeat(step+dt*60/period*Mathf.Clamp(speed/(sprint?10:7),.45f,2.5f),1);
                    lastRun=sprint?"SprintF":Runs[sector];
                    adjacentRun=Runs[(sector+1)%Runs.Length];
                    runFrame=step*period;
                    runBlend=sprint?0:i-(int)i;
                    Sample(lastRun,runFrame);
                    if(runBlend>0) Sample(adjacentRun,runFrame,runBlend);
                    landing=10;
                    stop=10;
                }
                else if(landing<.55f) Sample("Land",6+landing*60);
                else
                {
                    // Retain the last directional stride until the stop clip takes over.
                    if(lastRun!=null && stop>=Rules.StopDuration) stop=0;
                    float run=Rules.RunWeight(stop);
                    if(run>0 && lastRun!=null)
                    {
                        Sample(lastRun,runFrame);
                        if(runBlend>0) Sample(adjacentRun,runFrame,runBlend);
                        Sample("StopF",stop*60,1-run);
                    }
                    else
                    {
                        lastRun=null;
                        Sample("IdleBreath",time*60%360);
                        if(stop<Rules.StopDuration) Sample("StopF",stop*60,Rules.BrakeWeight(stop));
                    }
                    if(pivot.Active)
                        Sample(pivot.Left?"TurnL":"TurnR",pivot.Frame,
                            Mathf.Clamp01(Mathf.Min(pivot.Frame/5,(60-pivot.Frame)/8))*(1-run));
                }
                landing+=dt; stop+=dt;
            }

        }

        internal void Sound(string key,bool loop=false,float gain=1,bool personal=false)
        {
            SkillAudio.Play(this,key,loop?1:0,gain,personal:personal);
        }
        internal void SlamSound()
        {
            Sound(Slams[slam++%Slams.Length]);
            Sound("2AF23C",false,.28f);
        }
        void UpdateAudio()
        {
            var primary=f.Body.skillLocator.primary;
            if(primary)
            {
                if(stock>=0 && primary.stock>stock) Sound(Refills[refill++%Refills.Length],false,.3f,true);
                stock=primary.stock;
            }
            // Re-enter audible range during an existing charge.
            if(f.Charging) Sound("326E88",true);
            else if(f.Aiming) Sound("Target",true,.3f,personal:true);
            if(f.Blue && !f.Hidden && !f.Dashing)
                SkillAudio.Play(this,"326E87",2,.28f,personal:true);
            else SkillAudio.Stop(this,2);
        }
        void OnDisable() => SkillAudio.Stop(this,-1);

        internal void Stop()
        {
            action=null;
            if(jetRoot) jetRoot.gameObject.SetActive(false);
            if(trail) trail.SetActive(false);
            SkillAudio.Stop(this,1);
        }
        internal void Fire(Vector3[] endpoints,float speed)
        {
            Stop();
            if(!muzzle)
            {
                muzzle=Assets.Child(transform,"HandCannon");
                muzzle.localScale=Vector3.one/Assets.ModelScale;
                cannon=new CannonEffects(muzzle.gameObject,Assets.Ion,Assets.Bytes["Flash"],Assets.Bytes["Bolt"]);
            }
            pelletEnds=endpoints;
            action="Cannon"; elapsed=0; rate=speed; flash=0;
            Sound(Shots[shot++%Shots.Length]);
        }
        internal void Charge(float t,Vector3 dir)
        {
            chargeFrom=action=="Charge"?frame:0;
            action="Charge"; facing=dir; frame=Mathf.Clamp01(t)*130; blue=f.Blue;
        }
        internal void Dash(float from,float to,Vector3 dir,bool empowered)
        {
            dashFrom=from; dashTo=to;
            action="Dash"; facing=dir; blue=empowered;
        }
        float leapLift,previousLift,previousLeap;
        internal void Leap(float key, Vector3 dir,float lift=0)
        {
            previousLeap=action=="Leap"?frame:key;
            previousLift=action=="Leap"?leapLift:lift;
            leapLift=lift;
            if(!trail)
            {
                trail=Assets.Child(transform,"Lightning").gameObject;
                storm=new StormMesh(trail,Assets.Bytes["Storm"],110,()=>View);
            }
            if(action!="Leap") storm.ResetTrail();
            action="Leap"; facing=dir; frame=key;
            trail.SetActive(true);
        }
        internal void Meteor(string clip,float progress,Vector3 dir)
        {
            action=clip; facing=dir; frame=progress*(clip=="Rise"?14:5);
        }
        internal void Recover(string key,int start,int duration,Vector3 dir)
        {
            Stop();
            action=key; initial=start; frames=duration; elapsed=0; facing=dir;
        }
        // Frame 239 is the settled hit pose. The miss track begins at 240.
        internal void RecoverPunch(bool impact,Vector3 dir)
        {
            punchStart=-1;
            Recover("Rocket",impact?190:240,impact?49:48,dir);
        }
        void RenderCharge(bool charge)
        {
            if(!jetRoot)
            {
                jetRoot=Assets.Child(bones[50],"Exhaust");
                jet=new RocketJet(jetRoot.gameObject,Assets.Ion,Assets.Bytes["Jet"]);
            }
            int key=charge?12+(int)frame:(int)frame;
            jetRoot.gameObject.SetActive(true);
            // Jet vertices are baked in Rocket model space. Undo the complete
            // reference wrist pose before applying the live wrist (including legs,
            // pelvis, aim blend and any later empowered shake).
            var origin=Vector3.zero;
            var rotation=Quaternion.identity;
            var rocket=Assets.Clips["Rocket"];
            for(int bone=50;bone>=0;bone=Assets.Parents[bone])
            {
                var pose=rocket[key*bones.Length+bone];
                origin=pose.p+pose.q*origin;
                rotation=pose.q*rotation;
            }
            jetRoot.localRotation=Quaternion.Inverse(rotation);
            jetRoot.localPosition=jetRoot.localRotation*(-origin);
            if(charge)
            {
                float pitch=Mathf.Asin(Mathf.Clamp(f.Aim.direction.y,-1,1))*Mathf.Rad2Deg;
                float i=Mathf.Clamp(6+pitch/15,0,12);
                Sample(Aim[(int)i],frame,1,true);
                Sample(Aim[Math.Min(12,(int)i+1)],frame,i-(int)i,true);
            }
            else Sample("Rocket",frame);
        }
        // Override depth of field only while the selection model is visible.
        // Keep the camera profile and the user's graphics preferences intact.
        void FocusDisplay()
        {
            if(lobbyFocus)
            {
                lobbyFocus.enabled=skin.isVisible && !Run.instance;
                return;
            }
            if(!skin.isVisible || Run.instance) return;
            foreach(var camera in Camera.allCameras)
            {
                if((camera.cullingMask & (1<<gameObject.layer))==0 ||
                   !camera.TryGetComponent(out PostProcessLayer layer) || !layer.enabled) continue;
                int mask=layer.volumeLayer.value;
                if(mask==0) continue;
                var obj=Assets.Child(transform,"Selection focus").gameObject;
                int index=0;
                while((mask & (1<<index))==0) index++;
                obj.layer=index;
                lobbyFocus=obj.AddComponent<PostProcessVolume>();
                lobbyFocus.priority=100000;
                lobbyFocus.isGlobal=true;
                lobbyFocus.profile.AddSettings<DepthOfField>().enabled.Override(false);
                break;
            }
        }

        void LateUpdate()
        {
            if(!f)
            {
                if(bound) return;
                FocusDisplay();
                time+=Time.unscaledDeltaTime;
                if(time<100f/60) Sample("LobbyIntro",time*60);
                else Sample("LobbyIdle",(time*60-100)%190);
                return;
            }
            var body=f.Body;
            if(!body || !body.healthComponent) return;
            if(!body.healthComponent.alive)
            {
                Ragdoll();
                return;
            }
            float dt=Time.deltaTime;
            time+=dt;
            if(action=="Rocket")
            {
                // A long frame before the first visible pose must not shorten recovery.
                if(punchStart<0) punchStart=time;
                elapsed=time-punchStart;
            }
            else elapsed+=dt;
            UpdateAudio();
            skin.enabled=!f.Hidden;
            bool recovering=action=="Thunder" || action=="Rocket" || action=="Impact";
            var motor=body.characterMotor;
            var velocity=motor.velocity;
            velocity.y=0;
            if(recovering && Rules.CanBlendToMovement(action=="Rocket",elapsed) && (!motor.isGrounded || velocity.sqrMagnitude>1 ||
                body.inputBank.moveVector.sqrMagnitude>.01f))
            {
                landing=stop=10;
                recoveryClip=action;
                recoveryFrame=initial+elapsed*60;
                recoveryFade=.12f;
                action=null;
            }
            var dir=action==null || action=="Cannon" || action=="Leap"?f.Flat:facing;
            Face(dir,dt);
            transform.position=body.footPosition+f.DisplayOffset;
            if(action==null || action=="Cannon" || action=="Charge") Move(dt);
            else { lastRun=null; stop=10; airborne=default; }
            switch(action)
            {
                case "Cannon":
                    float t=elapsed*rate;
                    if(t<.25f) Sample("Cannon",20+t*60,1,true);
                    else if(t<.75f) Sample("Cannon",36+(t-.25f)*60,1,true);
                    else if(t<1.25f) Sample("Cannon",97+(t-.75f)*60,1,true);
                    else action=null;
                    break;
                case "Charge":
                    float chargeTarget=frame;
                    frame=Mathf.Lerp(chargeFrom,chargeTarget,f.TickAlpha);
                    RenderCharge(true);
                    frame=chargeTarget;
                    break;
                case "Dash":
                    // Display continuously between fixed physics samples.
                    frame=153+36*Mathf.Lerp(dashFrom,dashTo,f.TickAlpha);
                    RenderCharge(false);
                    break;
                case "Leap":
                    float alpha=f.TickAlpha;
                    transform.position+=Vector3.up*Mathf.Lerp(previousLift,leapLift,alpha);
                    float pose=Rules.LeapFrame(previousLeap,frame,alpha);
                    // Early contact or a shortened ascent can skip most of the windup.
                    // Blend the endpoint poses instead of replaying it in one tick.
                    if(Mathf.Abs(frame-previousLeap)>8 && !(previousLeap>=80 && previousLeap<88 && frame>=48 && frame<56))
                    {
                        Sample("Thunder",previousLeap);
                        Sample("Thunder",frame,alpha);
                        pose=alpha<.5f?previousLeap:frame;
                    }
                    else Sample("Thunder",pose);
                    storm.Draw((int)pose,transform.position,transform.rotation,Rules.WaveRadius,Rules.WaveDegrees,true);
                    break;
                case "Rise": case "Fall": Sample(action,frame); break;
                case null: break;
                default:
                    Sample(action,initial+elapsed*60);
                    if(elapsed*60>=frames) action=null;
                    break;
            }
            if(recoveryFade>0)
            {
                recoveryFade=action==null ? Mathf.Max(0,recoveryFade-dt) : 0;
                if(recoveryFade>0)
                {
                    recoveryFrame+=60*dt;
                    Sample(recoveryClip,recoveryFrame,recoveryFade/.12f,true);
                }
            }
            if(twist!=0)
                bones[15].rotation=Quaternion.AngleAxis(twist,Vector3.up)*bones[15].rotation;
            if(muzzle && flash<CannonEffects.Lifetime)
            {
                // Snapshot the firing pose once so turning or dashing cannot drag the pellets.
                if(flash==0)
                {
                    muzzle.gameObject.SetActive(true);
                    shotOrigin=bones[22].position+Quaternion.AngleAxis(twist,Vector3.up)*transform.TransformVector(fireOffset);
                    var d=pelletEnds[0]-shotOrigin;
                    shotRotation=d.sqrMagnitude>.001f?Quaternion.LookRotation(d):transform.rotation;
                }
                muzzle.SetPositionAndRotation(shotOrigin,shotRotation);
                cannon.Begin(View);
                cannon.Draw(flash+Mathf.Min(dt*.5f,.012f),pelletEnds);
                cannon.End();
                flash+=dt;
            }
            else if(muzzle && muzzle.gameObject.activeSelf) muzzle.gameObject.SetActive(false);

            power.viewCamera=View;
            power.SetEmpowered(!f.Hidden && (f.Blue || (action=="Dash" && blue)));
            power.RenderOverlay();
            if(action=="Charge" || action=="Dash") jet.Draw(action=="Charge"?12+(int)Mathf.Lerp(chargeFrom,frame,f.TickAlpha):(int)frame,View);
        }
        void Ragdoll()
        {
            Stop();
            power.enabled=false;
            enabled=false;
            transform.SetParent(null,true);
            var parts=new Rigidbody[bones.Length];
            for(int i=0;i<bones.Length;i++)
            {
                string n=Assets.Names[i];
                if(!n.StartsWith("Arm_") && !n.StartsWith("Elbow_") && !n.StartsWith("Thigh_") &&
                    !n.StartsWith("Knee_") && n!="Pelvis" && n!="Head" && n!="Spine_3" && n!="Wrist_R") continue;
                if(n.Contains("Pin")) continue;
                var go=bones[i].gameObject;
                go.layer=LayerIndex.debris.intVal;
                var rb=parts[i]=go.AddComponent<Rigidbody>();
                rb.mass=n=="Pelvis"?12:4;
                rb.velocity=f.Body.characterMotor.velocity;
                go.AddComponent<SphereCollider>().radius=n=="Wrist_R"?.23f:.115f;
                int parent=Assets.Parents[i];
                while(parent>=0 && !parts[parent]) parent=Assets.Parents[parent];
                if(parent>=0) go.AddComponent<CharacterJoint>().connectedBody=parts[parent];
            }
            Destroy(gameObject,6);
        }
        void OnDestroy()
        {
            if(lobbyFocus)
            {
                var profile=lobbyFocus.profile;
                foreach(var settings in profile.settings) Destroy(settings);
                Destroy(profile);
            }
            jet?.Dispose(); cannon?.Dispose(); storm?.Dispose();
        }
    }
}
