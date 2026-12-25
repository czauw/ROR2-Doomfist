using UnityEngine;
using UnityEngine.Rendering;

namespace Doomfist
{
    internal sealed class StrikeRenderer : MonoBehaviour
    {
        internal readonly StrikeArt art=new StrikeArt();
        internal GroundProjection ground;
        internal Camera viewCamera;
        internal string key;
        internal Vector3 direction;
        internal float floorOffset;
        Mesh mesh;
        float elapsed;
        void Awake()
        {
            mesh=new Mesh{name="E729 Strike"};
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=Assets.Ion;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }
        internal void Upload()
        {
            mesh.Clear();
            if(art.vertices.Count==0) return;
            mesh.SetVertices(art.vertices);
            mesh.SetColors(art.colors);
            mesh.SetUVs(0,art.uv);
            mesh.SetTriangles(art.indices,0);
        }
        internal void Sample(float u,float height=0)
        {
            var cam=viewCamera?viewCamera:Camera.main;
            ground.Begin(transform.position);
            art.Meteor(key,u,ground,cam?cam.transform.forward:Vector3.forward,height);
            Upload();
        }
        void LateUpdate()
        {
            if(key=="Punch")
            {
                var cam=viewCamera?viewCamera:Camera.main;
                art.PunchBurst(elapsed,cam?cam.transform.forward:direction,direction,ground,floorOffset);
                Upload();
                elapsed+=Time.deltaTime;
                return;
            }
            if(key!="Impact") return;
            Sample(elapsed);
            elapsed+=Time.deltaTime;
        }
        void OnDestroy() { if(mesh) Destroy(mesh); }
    }
}
