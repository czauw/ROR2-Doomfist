// SPDX-License-Identifier: MPL-2.0
using UnityEngine;

namespace Doomfist
{
    // Cursor height controls the camera and the next probe. A lower landing
    // can be selected without dragging either one below the lip of a cliff.
    internal sealed class MeteorAim
    {
        internal Vector3 Cursor { get; private set; }
        internal Vector3? Landing { get; private set; }
        Rules.Climb climb;

        internal MeteorAim(Vector3 start) { Cursor=start; }

        internal delegate bool Probe(Vector3 top,float distance,out Vector3 hit);

        internal bool Move(Vector3 step,bool high,float dt,Probe probe)
        {
            var cursor=Cursor+new Vector3(step.x,0,step.z);
            // In low view, keep searching above the held cursor plane as well.
            // After a deep gap the plane can be far below the next bank. Starting
            // only .75 m above it makes the ray pass underneath normal terrain,
            // leaving Landing stuck on the last point before the gap.
            float ceiling=high ? climb.ProbeHeight(cursor.y,true) : cursor.y+Rules.ClimbLimit;
            if(!high) climb.ProbeHeight(cursor.y,false);
            // Keep lower platforms within one overview height. Going farther
            // down must never select distant scenery or consume the last hit.
            float floor=cursor.y-Rules.ClimbLimit;
            var top=new Vector3(cursor.x,ceiling+.01f,cursor.z);
            bool found=probe(top,top.y-floor+.001f,out var hit) &&
                hit.y>=floor-.001f && hit.y<=ceiling+.001f;
            if(found)
            {
                Landing=hit;
                // Follow ramps and small steps. Hold this plane over sudden drops,
                // including while stationary and across right-button toggles.
                const float stepDown=6f;
                if(hit.y>=cursor.y-stepDown)
                    cursor.y=Mathf.Max(hit.y,cursor.y-25f*dt);
            }
            Cursor=cursor;
            return found;
        }
    }
}
