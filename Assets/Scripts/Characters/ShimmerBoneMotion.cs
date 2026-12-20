using System;
using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Characters
{
    // Apply secondary motion after animation and camera-relative movement correction.
    [DefaultExecutionOrder(95)]
    public sealed class ShimmerBoneMotion : MonoBehaviour
    {
        [SerializeField] private Transform chain;
        [SerializeField] private float rate, damping, elasticity, stiffness, inertia, weight;
        [SerializeField] private Vector3 endOffset;
        [SerializeField] private float radius;
        [SerializeField] private AnimationCurve radiusCurve;
        [SerializeField] private BoneCollider[] colliders = Array.Empty<BoneCollider>();
        private readonly List<Joint> joints = new List<Joint>();
        private float chainLength;

        [Serializable]
        public struct BoneCollider
        {
            public Transform Node;
            public Vector3 Center, Axis;
            public float Radius, Height;

            public Vector3 Resolve(Vector3 point, float jointRadius)
            {
                if (!Node.gameObject.activeInHierarchy)
                    return point;
                var center = Node.TransformPoint(Center);
                var scale = Mathf.Abs(Node.lossyScale.x);
                var segment = Node.TransformVector(Axis * Mathf.Max(0f, Height * 0.5f - Radius));
                var lengthSquared = segment.sqrMagnitude;
                if (lengthSquared > 1e-8f)
                    center += segment * Mathf.Clamp(Vector3.Dot(point - center, segment) / lengthSquared, -1f, 1f);
                var offset = point - center;
                var clearance = Radius * scale + jointRadius;
                return offset.sqrMagnitude < clearance * clearance && offset.sqrMagnitude > 1e-10f
                    ? center + offset.normalized * clearance : point;
            }
        }

        private sealed class Joint
        {
            public Transform Bone, Tip;
            public Vector3 Anchor, Position, Previous;
            public Quaternion AnimatedRotation;
            public float Distance, Radius;
            public bool Initialized, Applied;
        }

        public void Configure(Transform root, float updateRate, float drag, float spring, float rigidity,
            float follow, float blend, Vector3 localEndOffset = default)
        {
            chain = root;
            rate = updateRate;
            damping = drag;
            elasticity = spring;
            stiffness = rigidity;
            inertia = follow;
            weight = blend;
            endOffset = localEndOffset;
        }

        public void ConfigureCollisions(float jointRadius, AnimationCurve distribution, BoneCollider[] volumes)
        {
            radius = jointRadius;
            radiusCurve = distribution;
            colliders = volumes;
        }

        private void Awake()
        {
            if (chain == null)
                return;
            AddJoints(chain, 0f);
            if (colliders.Length == 0 || chainLength <= 0f || radiusCurve == null)
                return;
            var worldRadius = radius * Mathf.Abs(chain.lossyScale.x);
            foreach (var joint in joints)
                joint.Radius = worldRadius * radiusCurve.Evaluate(joint.Distance / chainLength);
        }

        private void AddJoints(Transform bone, float distance)
        {
            // Branches share their parent transform and move independently below the split.
            if (bone.childCount == 1)
            {
                var tip = bone.GetChild(0);
                joints.Add(new Joint { Bone = bone, Tip = tip, Distance = distance + Vector3.Distance(bone.position, tip.position) });
            }
            // Leaf-only springs have no skinned child. Keep the endpoint virtual.
            else if (bone == chain && bone.childCount == 0 && endOffset.sqrMagnitude > 1e-8f)
            {
                distance += bone.TransformVector(endOffset).magnitude;
                joints.Add(new Joint { Bone = bone, Distance = distance });
            }
            chainLength = Mathf.Max(chainLength, distance);
            for (var index = 0; index < bone.childCount; index++)
            {
                var child = bone.GetChild(index);
                AddJoints(child, distance + Vector3.Distance(bone.position, child.position));
            }
        }

        private void Update() => RestorePose();

        private void LateUpdate() => Step(Time.deltaTime);

        internal void Step(float deltaTime)
        {
            var step = Mathf.Clamp(deltaTime * rate, 0f, 2f);
            var retention = Mathf.Pow(1f - damping, step);
            var attraction = 1f - Mathf.Pow(1f - elasticity, step);
            foreach (var joint in joints)
            {
                var anchor = joint.Bone.position;
                var target = joint.Tip != null ? joint.Tip.position : joint.Bone.TransformPoint(endOffset);
                var displacement = anchor - joint.Anchor;
                joint.Anchor = anchor;
                if (!joint.Initialized || deltaTime <= 0f || deltaTime > 0.12f || displacement.sqrMagnitude > 0.09f)
                {
                    joint.Initialized = true;
                    joint.Position = joint.Previous = target;
                    continue;
                }

                var axis = target - anchor;
                var offset = displacement * inertia;
                var momentum = (joint.Position - joint.Previous) * retention;
                var next = joint.Position + offset + momentum;
                next = Vector3.Lerp(next, target, attraction);
                var aim = Vector3.RotateTowards(axis, next - anchor, (1f - stiffness) * 0.50f, 0f);
                if (colliders.Length > 0 && axis.sqrMagnitude > 1e-8f)
                {
                    var tip = anchor + aim;
                    foreach (var collider in colliders)
                        tip = collider.Resolve(tip, joint.Radius);
                    aim = (tip - anchor).normalized * axis.magnitude;
                }
                joint.Previous = joint.Position + offset;
                joint.Position = anchor + aim;
                joint.AnimatedRotation = joint.Bone.localRotation;
                var rotation = Quaternion.FromToRotation(axis, aim);
                joint.Bone.rotation = Quaternion.Slerp(Quaternion.identity, rotation, weight) * joint.Bone.rotation;
                joint.Applied = true;
            }
        }

        private void RestorePose()
        {
            foreach (var joint in joints)
            {
                if (!joint.Applied)
                    continue;
                joint.Bone.localRotation = joint.AnimatedRotation;
                joint.Applied = false;
            }
        }

        private void OnDisable()
        {
            RestorePose();
            foreach (var joint in joints)
                joint.Initialized = false;
        }
    }
}
