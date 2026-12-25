using EntityStates;
using RoR2;
using RoR2.CameraModes;
using UnityEngine;
using UnityEngine.Networking;

namespace Doomfist
{
    // CameraModePlayerBasic casts the override to UnityEngine.Object before
    // collecting look input. An EntityState alone cannot satisfy that cast.
    internal sealed class StrikeCamera : MonoBehaviour, ICameraStateProvider
    {
        internal ICameraStateProvider Source;
        internal CameraRigController Rig;
        public void GetCameraState(CameraRigController rig,ref CameraState state)
            => Source.GetCameraState(rig,ref state);
        public bool IsUserLookAllowed(CameraRigController rig)=>true;
        public bool IsUserControlAllowed(CameraRigController rig)=>true;
        public bool IsHudAllowed(CameraRigController rig)=>true;
        internal void Release(float duration)
        {
            if(Rig && Rig.IsOverrideCam(this)) Rig.SetOverrideCam(null,duration);
            Destroy(this);
        }
    }

    internal static class DrawZone
    {
        internal static StrikeRenderer Effect(string key,Vector3 pos,GroundProjection ground=null)
        {
            var obj=new GameObject("E729 "+key);
            obj.SetActive(false);
            obj.transform.position=pos;
            var fx=obj.AddComponent<StrikeRenderer>();
            fx.ground=ground ?? new GroundProjection();
            fx.key=key;
            obj.SetActive(true);
            return fx;
        }
        internal static StrikeCamera Follow(CharacterBody body,ICameraStateProvider provider)
        {
            foreach(var rig in CameraRigController.readOnlyInstancesList)
                if(rig && rig.targetBody==body && rig.localUserViewer!=null)
                {
                    var camera=rig.gameObject.AddComponent<StrikeCamera>();
                    camera.Rig=rig;
                    camera.Source=provider;
                    rig.SetOverrideCam(camera,.12f);
                    return camera;
                }
            return null;
        }
        // Keep both the landing marker and the airborne player inside the frame.
        internal static void FlightView(ref CameraState state,Vector3 anchor,float height,bool freeLook=false)
        {
            float tilt=freeLook ? Mathf.DeltaAngle(0,state.rotation.eulerAngles.x) : 0;
            var rotation=Quaternion.Euler(Mathf.Clamp(15+tilt,-45,80),state.rotation.eulerAngles.y,0);
            state.position=anchor+Vector3.up*(1.2f+.5f*height)
                -rotation*Vector3.forward*(7+.65f*height);
            state.rotation=rotation;
            state.fov=72;
        }
        internal static float Height(string key,float t)
        {
            var data=Assets.Bytes[key+"Height"];
            float frame=Mathf.Clamp01(t)*(data.Length/4-1);
            int i=(int)frame;
            return Mathf.Lerp(System.BitConverter.ToSingle(data,i*4),
                System.BitConverter.ToSingle(data,Mathf.Min(data.Length-4,i*4+4)),frame-i);
        }
    }

    public sealed class Meteor : ActionState, ICameraStateProvider
    {
        internal bool Aiming => F && F.Aiming;
        float rise,zoom,height,footOffset;
        MeteorAim aim;
        static readonly MeteorAim.Probe probe=ProbeGround;
        static bool ProbeGround(Vector3 top,float distance,out Vector3 hit)
        {
            bool found=Physics.Raycast(top,Vector3.down,out var ground,distance,Combat.World,Combat.Ignore);
            hit=ground.point;
            return found && ground.normal.y>.35f;
        }
        Rules.StrikeLook view;
        bool hasLook;
        // Consume the local rig's processed deltas once. RoR2 has already
        // applied sensitivity, inversion, gamepad scaling and cursor restrictions.
        internal static void ReadLook(ref CameraModeBase.CameraModeContext __0,
                                      ref CameraModeBase.ApplyLookInputArgs __1)
        {
            if(!(__0.cameraInfo.overrideCam is StrikeCamera active) || !(active.Source is Meteor m) ||
               !m.Aiming || m.camera!=active || active.Rig!=__0.cameraInfo.cameraRigController ||
               Time.timeScale<=0) return;
            var delta=__1.lookInput;
            if(delta.sqrMagnitude==0) return;
            m.view.Turn(delta.x,m.inputBank.skill2.down ? 0 : delta.y);
            m.hasLook=true;
        }
        Vector3 start,dir;
        StrikeRenderer fx;
        StrikeCamera camera;
        bool transfer;
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;
        public override void OnEnter()
        {
            base.OnEnter();
            A.Stop();
            F.Strike(true);
            start=B.footPosition;
            dir=F.Flat;
            footOffset=transform.position.y-start.y;
            rise=Mathf.Max(.45f,.65f/Rate);
            fx=DrawZone.Effect("Rise",start);
            A.Sound("2AF2D8");
            A.Meteor("Rise",0,dir);
            if(isAuthority) camera=DrawZone.Follow(B,this);
        }
        void Aim()
        {
            Object.Destroy(fx.gameObject);
            aim=new MeteorAim(start);
            // Sample before movement, even when the first input crosses the edge.
            aim.Move(Vector3.zero,false,Dt,probe);
            fx=DrawZone.Effect("Target",start);
            F.Hidden=F.Aiming=true;
            B.MarkAllStatsDirty();
            A.Sound("Target",true,.3f,personal:true);
            zoom=25;
            if(camera)
            {
                view.Yaw=camera.Rig.currentCameraState.rotation.eulerAngles.y;
                view.Pitch=55;
            }
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if(outer.HasPendingState()) return;
            float time=fixedAge-rise;
            if(time<0)
            {
                float u=fixedAge/rise;
                A.Meteor("Rise",u,dir);
                height=DrawZone.Height("Rise",u);
                fx.Sample(u,height);
                if(isAuthority) F.Place(start+Vector3.up*(height+footOffset));
                return;
            }
            if(!Aiming) Aim();
            F.AimRemaining=Rules.AimLeft(time);
            bool high=inputBank.skill2.down;
            if(isAuthority && high) inputBank.skill2.hasPressBeenClaimed=true;
            zoom=Mathf.MoveTowards(zoom,high?25+Rules.ClimbLimit:25,Dt*100);
            var move=inputBank.moveVector;
            move.y=0;
            var step=Vector3.ClampMagnitude(move,1)*(25*Rules.Growth(F.Movement,2)*Dt);
            aim.Move(step,high,Dt,probe);
            // The ring shows the actual destination even when crossing a void.
            fx.transform.position=aim.Landing ?? aim.Cursor;
            fx.viewCamera=A.View;
            fx.Sample(time/Rules.PulsePeriod);
            if(!isAuthority || (F.AimRemaining>0 && !inputBank.skill1.justPressed && !inputBank.skill4.justPressed)) return;
            if(!aim.Landing.HasValue)
            {
                F.Place(start+Vector3.up*footOffset);
                Finish();
                return;
            }
            outer.SetNextState(new Fall {point=aim.Landing.Value,direction=F.Flat});
        }
        public override void ModifyNextState(EntityState state)
        {
            transfer=state is Fall;
            base.ModifyNextState(state);
        }
        public override void OnExit()
        {
            if(camera) camera.Release(.12f);
            if(fx) Object.Destroy(fx.gameObject);
            A.Stop();
            F.Aiming=false;
            F.AimRemaining=0;
            F.Hidden=transfer;
            B.MarkAllStatsDirty();
            if(!transfer) F.Strike(false);
            base.OnExit();
        }
        public void GetCameraState(CameraRigController rig,ref CameraState state)
        {
            if(!Aiming)
            {
                DrawZone.FlightView(ref state,start,height,true);
                return;
            }
            if(!hasLook) view.Yaw=state.rotation.eulerAngles.y;
            float overview=Mathf.SmoothStep(0,1,Mathf.InverseLerp(25,25+Rules.ClimbLimit,zoom));
            float pitch=Mathf.Lerp(view.Pitch,75,overview);
            // Keep the camera above the strike. Looking toward the horizon
            // or into the sky must not swing the camera underneath the floor.
            float boom=Mathf.Max(50,pitch)*Mathf.Deg2Rad;
            var forward=Quaternion.Euler(0,view.Yaw,0)*Vector3.forward;
            state.position=aim.Cursor+Vector3.up*zoom-forward*(zoom/Mathf.Tan(boom));
            state.rotation=Quaternion.Euler(pitch,view.Yaw,0);
            state.fov=72;
        }
        public bool IsUserLookAllowed(CameraRigController rig)=>true;
        public bool IsUserControlAllowed(CameraRigController rig)=>true;
        public bool IsHudAllowed(CameraRigController rig)=>true;
    }

    public sealed class Fall : ActionState, ICameraStateProvider
    {
        StrikeCamera camera;
        float height,footOffset,scale;
        internal Vector3 point,direction;
        StrikeRenderer mark,flight;
        bool done;
        public override InterruptPriority GetMinimumInterruptPriority() => InterruptPriority.Death;
        public override void OnEnter()
        {
            base.OnEnter();
            F.Strike(true);
            F.Hidden=true;
            footOffset=transform.position.y-B.footPosition.y;
            scale=DrawZone.Height("Rise",1)/DrawZone.Height("Fall",0);
            mark=DrawZone.Effect("Lock",point);
            mark.viewCamera=A.View;
            mark.Sample(0);
            // The caster can be far from the strike. Attenuate at the marker for peers.
            SkillAudio.Play(A,"2AF303",0,1,point);
            if(isAuthority) camera=DrawZone.Follow(B,this);
        }
        public void GetCameraState(CameraRigController rig,ref CameraState state)
        {
            float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(Rules.WarningTime-.14f,Rules.WarningTime+.025f,fixedAge));
            var top=Quaternion.Euler(69,state.rotation.eulerAngles.y,0);
            var above=point-top*Vector3.forward*39;
            // Hold a wide shot during the short dive so the camera does not plunge with the body.
            DrawZone.FlightView(ref state,point,DrawZone.Height("Rise",1));
            state.rotation=Quaternion.Slerp(top,state.rotation,blend);
            state.position=Vector3.Lerp(above,state.position,blend);
        }
        public bool IsUserLookAllowed(CameraRigController rig)=>true;
        public bool IsUserControlAllowed(CameraRigController rig)=>true;
        public bool IsHudAllowed(CameraRigController rig)=>true;
        void Sample(float u)
        {
            if(!flight)
            {
                flight=DrawZone.Effect("Fall",point,mark.ground);
                flight.viewCamera=mark.viewCamera;
                mark.gameObject.SetActive(false);
                F.Hidden=false;
            }
            A.Meteor("Fall",u,direction);
            height=DrawZone.Height("Fall",u*.8f)*scale;
            flight.Sample(u,height);
            if(isAuthority) F.Place(point+Vector3.up*(footOffset+height));
        }
        public override void FixedUpdate()
        {
            base.FixedUpdate();
            if(done) return;
            if(fixedAge+.00001f<Rules.WarningTime)
            {
                mark.Sample(fixedAge/Rules.WarningTime);
                return;
            }
            float u=Rules.Descent(fixedAge);
            Sample(u);
            if(fixedAge+.00001f>=Rules.WarningTime+Rules.FallTime) Resolve();
        }
        void Resolve()
        {
            if(done) return;
            done=true;
            Combat.Meteor(B,point,F.Movement);
            F.Empower(true);
            SkillAudio.Play(A,"2AD720",0,1,point);
            A.Recover("Impact",0,14,direction);
            var impact=DrawZone.Effect("Impact",point,mark.ground);
            impact.viewCamera=A.View;
            Object.Destroy(impact.gameObject,.87f);
            F.Strike(false);
            Finish();
        }
        public override void OnExit()
        {
            // The server may receive the owner's exit just before its final simulation tick.
            if(!done && !isAuthority && fixedAge>=Rules.WarningTime && B && B.healthComponent.alive) { Sample(1); Resolve(); }
            if(camera) camera.Release(.15f);
            if(mark) Object.Destroy(mark.gameObject);
            if(flight) Object.Destroy(flight.gameObject);
            F.Strike(false);
            base.OnExit();
        }
        public override void OnSerialize(NetworkWriter w)
        {
            base.OnSerialize(w); w.Write(point); w.Write(direction);
        }
        public override void OnDeserialize(NetworkReader r)
        {
            base.OnDeserialize(r); point=r.ReadVector3(); direction=r.ReadVector3();
        }
    }
}
