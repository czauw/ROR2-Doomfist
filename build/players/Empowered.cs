using System.IO;
using UnityEngine;

namespace Doomfist
{
    [DefaultExecutionOrder(9000)]
    public sealed class Empowered : MonoBehaviour
    {
        public Transform wrist;
        public Camera viewCamera;
        public byte[] tremor, arc, vent;
        public Material ion;
        public bool active;
        [Min(0)] public float fadeIn = .2f, fadeOut = .3f;
        [Range(0, 2)] public float shake = 1, glow = 1, jets = 1;
        [Range(.1f, 2)] public float shakeSpeed = 1;

        readonly Quaternion[,] keys = new Quaternion[49, 2];
        readonly Offset forearm = new Offset();
        readonly Offset fist = new Offset();
        EmpoweredLoop arcs, vents;
        Light lightSource;
        Transform bound;
        float weight, motionTime, fxTime, nextSearch;

        sealed class Offset
        {
            Transform bone;
            Quaternion basis, applied;

            public void Apply(Transform target, Quaternion delta)
            {
                bone = target;
                basis = target.localRotation;
                target.localRotation = basis * delta;
                applied = target.localRotation;
            }

            public void Restore()
            {
                if (bone && bone.localRotation.Equals(applied))
                    bone.localRotation = basis;
                bone = null;
            }
        }

        public void SetEmpowered(bool value)
        {
            active = value;
        }

        void Awake()
        {
            using (var reader = new BinaryReader(new MemoryStream(tremor)))
            {
                for (int i = 0; i < 49; i++)
                    for (int j = 0; j < 2; j++)
                        keys[i,j] = new Quaternion(reader.ReadSingle(), -reader.ReadSingle(),
                                                   -reader.ReadSingle(), reader.ReadSingle());
            }
        }

        bool Bind()
        {
            if (!wrist && transform.parent && Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + .5f;
                foreach (var child in transform.parent.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "Wrist_R" || child.name == "Bone_50")
                    {
                        wrist = child;
                        break;
                    }
                }
            }
            if (wrist && wrist.parent && bound == wrist && arcs != null &&
                vents.Owner && vents.Owner.transform.parent == wrist.parent)
                return true;

            Release();
            if (!wrist || !wrist.parent) return false;
            bound = wrist;
            arcs = new EmpoweredLoop(wrist, ion, arc);
            vents = new EmpoweredLoop(wrist.parent, ion, vent);
            lightSource = arcs.Owner.AddComponent<Light>();
            lightSource.color = new Color(.04f, .5f, 1);
            lightSource.range = 1.3f;
            return true;
        }

        Quaternion Sample(int channel, float amount)
        {
            float frame = motionTime * 30;
            int index = Mathf.Min(47, (int)frame);
            var rotation = Quaternion.Lerp(keys[index,channel], keys[index+1,channel], frame-index);
            return Quaternion.SlerpUnclamped(Quaternion.identity, rotation, amount);
        }

        void Update()
        {
            // Remove only offsets still present after other pose writers have run.
            fist.Restore();
            forearm.Restore();
        }

        bool wasSuper;
        public void RenderOverlay(bool super)
        {
            if (!active && weight <= 0) return;
            if (active) wasSuper=super;
            else super=wasSuper;
            if (!Bind()) return;
            float duration = active ? fadeIn : fadeOut;
            float target = active ? 1 : 0;
            weight = duration <= 0 ? target : Mathf.MoveTowards(weight, target, Time.deltaTime / duration);
            if (weight <= 0)
            {
                ResetState();
                return;
            }
            float amount = Mathf.SmoothStep(0, 1, weight);
            forearm.Apply(wrist.parent, Sample(0, shake * amount));
            fist.Apply(wrist, Sample(1, shake * amount));
            var camera = viewCamera ? viewCamera : Camera.main;
            if(super)
            {
                arcs.Hide();
                vents.Hide();
            }
            else
            {
                arcs.Draw(fxTime, camera, amount * glow);
                vents.Draw(fxTime, camera, amount * jets);
            }
            lightSource.intensity = .85f * amount * glow;
            motionTime = Mathf.Repeat(motionTime + Time.deltaTime * shakeSpeed, 1.6f);
            fxTime = Mathf.Repeat(fxTime + Time.deltaTime, 2);
        }

        void ResetState()
        {
            fist.Restore();
            forearm.Restore();
            weight = motionTime = fxTime = 0;
            arcs?.Hide();
            vents?.Hide();
        }

        void Release()
        {
            arcs?.Dispose();
            vents?.Dispose();
            arcs = vents = null;
            bound = null;
        }

        void OnDisable() { ResetState(); }
        void OnDestroy() { Release(); }
    }
}
