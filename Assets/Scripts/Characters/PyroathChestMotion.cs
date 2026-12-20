using UnityEngine;

namespace PGRDesktop.Characters
{
    // Sample after the lobby has corrected the character's authored walk distance.
    [DefaultExecutionOrder(100)]
    internal sealed class PyroathChestMotion : MonoBehaviour
    {
        private sealed class Spring
        {
            public Transform Bone, Tip;
            public Quaternion AnimatedRotation;
            public Vector3 PreviousTarget, Offset, Velocity, TargetVelocity;
            public bool Applied, Initialized;
        }

        private readonly Spring[] springs = new Spring[2];
        private float response = 0.78f, maxAngle = 8f, damping = 8.2f;

        private void Awake()
        {
            var spine = transform.Find("Root/Bip001/Bip001Pelvis/Bip001Spine/Bip001Spine1/Bip001Spine2");
            springs[0] = Bind(spine, "OppeinBoneL");
            springs[1] = Bind(spine, "OppeinBoneR");
            if (springs[0] == null && springs[1] == null)
            {
                springs[0] = Bind(spine, "ChestBoneL");
                springs[1] = Bind(spine, "ChestBoneR");
                response = 0.94f;
                maxAngle = 9f;
                damping = 7.8f;
            }
            enabled = springs[0] != null && springs[1] != null;
        }

        private static Spring Bind(Transform spine, string name)
        {
            var bone = spine?.Find(name + "00");
            var tip = bone?.Find(name + "01");
            return tip != null ? new Spring { Bone = bone, Tip = tip } : null;
        }

        private void Update() => RestoreAnimatedPose();

        internal void RestoreAnimatedPose()
        {
            foreach (var spring in springs)
            {
                if (spring == null || !spring.Applied || spring.Bone == null) continue;
                spring.Bone.localRotation = spring.AnimatedRotation;
                spring.Applied = false;
            }
        }

        private void LateUpdate() => Apply(Time.deltaTime);

        internal void Apply(float dt)
        {
            foreach (var spring in springs)
            {
                if (spring == null || spring.Tip == null || spring.Bone == null)
                    continue;
                var target = spring.Tip.position;
                var movement = target - spring.PreviousTarget;
                if (!spring.Initialized || dt <= 0f || dt > 0.25f || movement.sqrMagnitude > 0.12f)
                {
                    spring.Initialized = true;
                    spring.Offset = spring.TargetVelocity = Vector3.zero;
                    spring.Velocity = Vector3.zero;
                }
                else
                {
                    // Exact underdamped response to the moving animated tip. A change in
                    // target velocity imparts an impulse, including when a step comes to rest.
                    const float oscillation = 14.2f;
                    var targetVelocity = movement / dt;
                    var velocity = spring.Velocity + spring.TargetVelocity - targetVelocity;
                    var offset = spring.Offset;
                    var sine = Mathf.Sin(oscillation * dt) / oscillation;
                    var cosine = Mathf.Cos(oscillation * dt);
                    var decay = Mathf.Exp(-damping * dt);
                    spring.Offset = decay * (offset * cosine + (velocity + damping * offset) * sine);
                    spring.Velocity = decay * (velocity * cosine -
                        (damping * velocity + (damping * damping + oscillation * oscillation) * offset) * sine);
                    spring.TargetVelocity = targetVelocity;
                    var axis = target - spring.Bone.position;
                    var desired = Quaternion.FromToRotation(axis, axis + response * spring.Offset);
                    spring.AnimatedRotation = spring.Bone.localRotation;
                    spring.Bone.rotation = Quaternion.RotateTowards(Quaternion.identity,
                        desired, maxAngle) * spring.Bone.rotation;
                    spring.Applied = true;
                }
                spring.PreviousTarget = target;
            }
        }

        private void OnDisable()
        {
            RestoreAnimatedPose();
            foreach (var spring in springs)
                if (spring != null) spring.Initialized = false;
        }
    }
}
