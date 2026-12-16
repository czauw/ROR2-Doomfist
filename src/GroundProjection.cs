using System.Collections.Generic;
using UnityEngine;

namespace Doomfist
{
    // Cache a local tangent plane per metre of terrain. Lock and descent
    // share a cache. Moving the reticle only samples newly exposed cells.
    internal sealed class GroundProjection
    {
        struct Surface
        {
            internal Vector3 point,normal;
            internal bool valid;
        }
        readonly Dictionary<Vector2Int,Surface> cells=new Dictionary<Vector2Int,Surface>();
        Vector3 center,anchor;
        internal void Begin(Vector3 origin)
        {
            center=origin;
            if(cells.Count==0 || Mathf.Abs(origin.y-anchor.y)>1 || (origin-anchor).sqrMagnitude>64)
            {
                cells.Clear();
                anchor=origin;
            }
        }

        bool Height(Vector3 point,out float y)
        {
            var world=center+point;
            var key=new Vector2Int(Mathf.RoundToInt(world.x),Mathf.RoundToInt(world.z));
            if(!cells.TryGetValue(key,out var surface))
            {
                float dx=key.x-anchor.x,dz=key.y-anchor.z;
                float span=Mathf.Min(Rules.Outer,2+Mathf.Sqrt(dx*dx+dz*dz));
                // Try the floor nearest the landing plane first under bridges.
                var top=new Vector3(key.x,anchor.y+1.5f,key.y);
                if(Physics.Raycast(top,Vector3.down,out var hit,span+1.5f,Combat.World,Combat.Ignore) ||
                   Physics.Raycast(top+Vector3.up*(span-1.5f),Vector3.down,out hit,span,Combat.World,Combat.Ignore))
                {
                    surface.point=hit.point;
                    surface.normal=hit.normal;
                    surface.valid=hit.normal.y>.35f;
                }
                cells.Add(key,surface);
            }
            y=0;
            if(!surface.valid) return false;
            var n=surface.normal;
            y=surface.point.y-center.y-((world.x-surface.point.x)*n.x+(world.z-surface.point.z)*n.z)/n.y;
            return true;
        }

        internal bool Project(ref Vector3 p)
        {
            // Combat.Meteor tests from half a metre above impact. Shorten
            // the projected radii on sloping ground to match that sphere.
            float distance=Mathf.Sqrt(p.x*p.x+p.z*p.z);
            if(distance<.01f) { p.y+=.09f; return true; }
            float radius=Mathf.Min(Rules.Outer,distance);
            var flat=p;
            if(!Height(p,out float ground)) return false;
            if(radius>1)
            {
                // Intersect a locally planar slope with each radial sample.
                // Solve x² + (slope*x - .5)² = radius², then refine on uneven ground.
                float run=distance;
                for(int i=0;i<3;i++)
                {
                    float slope=ground/run;
                    float k=1+slope*slope;
                    float next=(.5f*slope+Mathf.Sqrt(k*radius*radius-.25f))/k;
                    p.x=flat.x*(next/distance);
                    p.z=flat.z*(next/distance);
                    if(!Height(p,out ground)) return false;
                    if(Mathf.Abs(run-next)<.025f) break;
                    run=next;
                }
                float dy=ground-.5f;
                if(p.x*p.x+p.z*p.z+dy*dy>(Rules.Outer+.1f)*(Rules.Outer+.1f)) return false;
            }
            p.y+=ground+.09f;
            return true;
        }
    }
}
