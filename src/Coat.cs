// SPDX-License-Identifier: MPL-2.0
using UnityEngine;

namespace Doomfist
{
    internal sealed class Coat
    {
        internal static int Waist => System.BitConverter.ToInt32(Assets.Bytes["Coat"],0);
        internal readonly Transform[] Rig;
        readonly Transform root,waist;
        readonly Matrix4x4 bind;
        readonly CoatMotion motion=new CoatMotion();
        readonly Vector3[] rest=new Vector3[CoatMotion.Count];
        readonly Vector3[] posed=new Vector3[CoatMotion.Count];
        readonly int first;
        Vector3 previous;
        bool ready;

        internal Coat(Transform root,Transform[] bones,Matrix4x4 bind)
        {
            this.root=root;
            this.bind=bind;
            waist=bones[Waist];
            first=bones.Length;
            Rig=new Transform[first+rest.Length];
            bones.CopyTo(Rig,0);
            using(var reader=new System.IO.BinaryReader(new System.IO.MemoryStream(Assets.Bytes["Coat"])))
            {
                reader.ReadInt32();
                for(int i=0;i<rest.Length;i++)
                {
                    rest[i]=Assets.Vector(reader);
                    Rig[first+i]=Assets.Child(waist,"Coat "+i);
                }
            }
        }
        internal void Reset() => ready=false;
        internal void Update(float dt)
        {
            if(dt<=0) return;
            var delta=root.position-previous;
            previous=root.position;
            bool reset=!ready || dt>.1f || delta.sqrMagnitude>36;
            ready=true;
            var speed=reset?Vector3.zero:root.InverseTransformVector(delta/dt);
            var waistToModel=root.worldToLocalMatrix*waist.localToWorldMatrix;
            var skin=waistToModel*bind;
            var toWaist=waistToModel.inverse;
            for(int i=0;i<rest.Length;i++) posed[i]=skin.MultiplyPoint3x4(rest[i]);
            motion.Advance(posed,speed,dt,reset);
            for(int i=0;i<rest.Length;i++)
                Rig[first+i].localPosition=toWaist.MultiplyVector(motion.Points[i]-posed[i]);
        }
    }
}
