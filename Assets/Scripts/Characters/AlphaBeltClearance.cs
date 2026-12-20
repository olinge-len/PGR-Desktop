using UnityEngine;

namespace PGRDesktop.Characters
{
    // The red strap starts two joints above its first simulated tip. Resolve the
    // final, blended pose after ShimmerBoneMotion, including paused previews.
    [DefaultExecutionOrder(96)]
    internal sealed class AlphaBeltClearance : MonoBehaviour
    {
        private static readonly int Shake = LobbyActions.StateHash(LobbyActions.Shake);
        private Animator animator;
        private Transform thigh, hinge, upper, middle, lower;
        private Quaternion originalHinge;
        private bool applied;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            var pelvis = transform.Find("Root/Bip001/Bip001Pelvis");
            thigh = pelvis?.Find("Bip001LThigh");
            hinge = pelvis?.Find("SkirtBone53/SkirtBone54");
            upper = hinge?.Find("SkirtBone55");
            middle = upper?.Find("SkirtBone56");
            lower = middle?.Find("SkirtBone57");
            enabled = animator != null && thigh != null && lower != null;
        }

        private void Update() => Restore();
        private void OnDisable() => Restore();

        private void Restore()
        {
            // The spring already restores 55 and 56 before animation sampling.
            if (applied && hinge != null)
                hinge.localRotation = originalHinge;
            applied = false;
        }

        private void LateUpdate()
        {
            if (animator.GetCurrentAnimatorStateInfo(0).fullPathHash == Shake ||
                (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).fullPathHash == Shake))
                Apply();
        }

        internal void Apply()
        {
            // In thigh space -X points at the knee and +Y faces the camera in
            // the bind pose. Allow for the strap's rotated edge and thigh band.
            var pivot = thigh.InverseTransformPoint(hinge.position);
            var top = thigh.InverseTransformPoint(upper.position);
            var mid = thigh.InverseTransformPoint(middle.position);
            var end = thigh.InverseTransformPoint(lower.position);
            var arm = pivot.x - top.x;
            var slope = RequiredSlope(top, 0.093f, arm);
            arm += 0.60f * (top.x - mid.x);
            slope = Mathf.Max(slope, RequiredSlope(mid, 0.079f, arm));
            arm += 0.20f * (mid.x - end.x);
            slope = Mathf.Max(slope, RequiredSlope(end, 0.061f, arm));
            if (slope <= 0f)
                return;

            // Rotate, never stretch. Ease out the bend across the next two
            // links so the free end keeps the authored swing.
            originalHinge = hinge.localRotation;
            applied = true;
            var angle = Mathf.Min(20f, Mathf.Atan(slope) * Mathf.Rad2Deg);
            var axis = thigh.forward;
            hinge.Rotate(axis, -angle, Space.World);
            upper.Rotate(axis, angle * 0.40f, Space.World);
            middle.Rotate(axis, angle * 0.40f, Space.World);
        }

        private static float RequiredSlope(Vector3 point, float radius, float arm)
        {
            var lateral = Mathf.Max(0f, Mathf.Abs(point.z) - 0.025f);
            if (lateral >= radius || arm <= 0.001f)
                return 0f;
            return (Mathf.Sqrt(radius * radius - lateral * lateral) - point.y) / arm;
        }
    }
}
