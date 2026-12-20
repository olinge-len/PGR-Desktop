using System;
using System.Linq;
using UnityEngine;

namespace PGRDesktop.Characters
{
    // Per-play instance. All effects are evaluated in the actor clip's time rather than
    // free-running, so an interrupted or scrubbed cinematic cannot leave stale effects.
    public sealed class WeddingCinematic : MonoBehaviour
    {
        [Serializable]
        public sealed class Layer
        {
            public GameObject Target;
            public AnimationClip Motion;
            public Transform MotionRoot;
            public string ActorMount;
            public float Start, End;
            public int Seed;
            public bool FadePetals;
            [NonSerialized] internal ParticleSystem[] particles;
            [NonSerialized] internal Transform boundMount;
        }

        public Layer[] Layers;
        public Transform Ring;
        public AnimationClip RingMotion;
        public float RingStart, RingEnd;
        public Transform HeldRing;
        public AnimationClip HeldRingMotion;
        public float HeldRingStart, HeldRingEnd;
        public AnimationCurve PetalOpacity;
        private float previous = -1f;
        private MaterialPropertyBlock opacity;
        private Transform ringHand;

        internal void Initialize(Transform actor)
        {
            opacity = new MaterialPropertyBlock();
            // The associated GachaEnter03RingLu prefab binds the first ring to
            // Lucia's palm. Only the later ring is on the commander's Finger3.
            if (HeldRing != null)
                ringHand = Array.Find(actor.GetComponentsInChildren<Transform>(true), bone => bone.name == "Bip001LHand");
            foreach (var layer in Layers)
            {
                if (!string.IsNullOrEmpty(layer.ActorMount))
                    layer.boundMount = Array.Find(actor.GetComponentsInChildren<Transform>(true),
                        bone => bone.name == layer.ActorMount);
                var systems = layer.Target.GetComponentsInChildren<ParticleSystem>(true);
                for (var i = 0; i < systems.Length; ++i)
                {
                    systems[i].useAutoRandomSeed = false;
                    systems[i].randomSeed = (uint)Mathf.Max(1, layer.Seed + i);
                }
                layer.particles = systems.Where(system =>
                    !HasParticleParent(system.transform, layer.Target.transform)).ToArray();
            }
        }

        private static bool HasParticleParent(Transform node, Transform root)
        {
            for (var parent = node.parent; parent != null && parent.IsChildOf(root); parent = parent.parent)
                if (parent.GetComponent<ParticleSystem>() != null)
                    return true;
            return false;
        }

        internal void Sample(float time)
        {
            foreach (var layer in Layers)
            {
                var mounted = !string.IsNullOrEmpty(layer.ActorMount);
                var active = time >= layer.Start && time < layer.End &&
                    (!mounted || layer.boundMount != null && layer.boundMount.lossyScale.sqrMagnitude > 0.0025f);
                var wasActive = layer.Target.activeSelf;
                if (wasActive != active)
                    layer.Target.SetActive(active);
                if (!active)
                    continue;
                if (mounted)
                {
                    var mount = layer.boundMount;
                    layer.Target.transform.SetPositionAndRotation(mount.position, mount.rotation);
                    layer.Target.transform.localScale = mount.lossyScale;
                }
                var localTime = time - layer.Start;
                if (layer.Motion != null)
                {
                    var sampleTime = mounted && layer.Motion.length > 0f
                        ? Mathf.Repeat(localTime, layer.Motion.length) : Mathf.Min(localTime, layer.Motion.length);
                    layer.Motion.SampleAnimation(layer.MotionRoot != null ? layer.MotionRoot.gameObject : layer.Target, sampleTime);
                }
                var restart = !wasActive || previous < layer.Start || time < previous || time - previous > 0.3f;
                foreach (var particles in layer.particles)
                    if (particles.gameObject.activeInHierarchy)
                        particles.Simulate(restart ? localTime : time - previous, true, restart, false);
                if (layer.FadePetals && PetalOpacity != null)
                    foreach (var particles in layer.Target.GetComponentsInChildren<ParticleSystemRenderer>())
                    {
                        particles.GetPropertyBlock(opacity);
                        opacity.SetFloat("_TimelineOpacity", PetalOpacity.Evaluate(time));
                        particles.SetPropertyBlock(opacity);
                    }
            }

            if (Ring != null)
            {
                var visible = time >= RingStart && time < RingEnd;
                Ring.gameObject.SetActive(visible);
                if (visible && RingMotion != null)
                    RingMotion.SampleAnimation(Ring.gameObject, Mathf.Min(time - RingStart, RingMotion.length));
            }
            if (HeldRing != null)
            {
                var held = ringHand != null && time >= HeldRingStart && time < HeldRingEnd;
                HeldRing.gameObject.SetActive(held);
                if (held)
                {
                    HeldRing.SetPositionAndRotation(ringHand.position, ringHand.rotation);
                    HeldRing.localScale = ringHand.lossyScale;
                    HeldRingMotion?.SampleAnimation(HeldRing.gameObject, time);
                }
            }
            previous = time;
        }

    }
}
