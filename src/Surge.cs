// SPDX-License-Identifier: MPL-2.0
using UnityEngine;

namespace Doomfist
{
    internal sealed partial class Actor
    {
        StrikeRenderer surge,exhaust;
        bool heated,wasStored;
        float activation;

        void ResetPower()
        {
            if(surge) surge.gameObject.SetActive(false);
            if(exhaust) exhaust.gameObject.SetActive(false);
            if(heated && skin) Assets.Heat(skin,worn,false);
            heated=false;
        }

        void DrawPower(bool stored)
        {
            bool dash=hotPunch && action=="Dash";
            bool charging=hotPunch && action=="Charge";
            if(stored && !wasStored) activation=time;
            wasStored=stored;
            if(f.Hidden || !(stored || dash || charging))
            {
                ResetPower();
                return;
            }
            if(!heated)
            {
                Assets.Heat(skin,worn,true);
                heated=true;
            }
            var wrist=bones[50];
            if(!surge)
            {
                surge=Assets.Child(wrist,"Capacitors").gameObject.AddComponent<StrikeRenderer>();
                exhaust=Assets.Child(wrist.parent,"Thrusters").gameObject.AddComponent<StrikeRenderer>();
            }
            if(!surge.gameObject.activeSelf) surge.gameObject.SetActive(true);
            if(!exhaust.gameObject.activeSelf) exhaust.gameObject.SetActive(true);
            var cam=View;
            var view=cam?cam.transform.forward:transform.forward;
            float power=dash?1:charging?Mathf.Clamp01(f.ChargeTime):0;
            float age=time-activation;
            var nose=wrist.InverseTransformPoint(bones[57].position)*.76f;
            surge.art.Gauntlet(time,wrist.InverseTransformDirection(view),wrist.InverseTransformDirection(facing),
                power,dash,dashPhase,age,worn==2?.209f:.221f,nose);
            surge.Upload();
            var arm=wrist.parent;
            exhaust.art.Vents(time,arm.InverseTransformDirection(view),arm.InverseTransformDirection(facing),power,dash,age);
            exhaust.Upload();
        }

        // World space so the shock stays on contact if the player cancels recovery.
        internal void PunchContact(Vector3 point,Vector3 direction)
        {
            if(f.Hidden || Application.isBatchMode) return;
            var go=new GameObject("Overcharged punch impact");
            go.layer=gameObject.layer;
            go.transform.position=point;
            var hit=go.AddComponent<StrikeRenderer>();
            hit.key="Punch";
            hit.viewCamera=View;
            hit.direction=direction;
            if(Physics.Raycast(point+Vector3.up*.3f,Vector3.down,out var floor,3.1f,Combat.World,Combat.Ignore))
            {
                hit.ground=new GroundProjection();
                hit.ground.Begin(floor.point);
                hit.floorOffset=floor.point.y-point.y;
            }
            Destroy(go,.66f);
        }
    }
}
