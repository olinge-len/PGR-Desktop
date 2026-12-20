using UnityEngine;

namespace PGRDesktop.Characters
{
    [RequireComponent(typeof(SkinnedMeshRenderer))]
    public sealed class FaceLightingBasis : MonoBehaviour
    {
        private static readonly int ForwardId = Shader.PropertyToID("_PGRFaceForward");
        private static readonly int RightId = Shader.PropertyToID("_PGRFaceRight");
        private static readonly int PortraitFillId = Shader.PropertyToID("_PGRPortraitFill");

        [SerializeField] private Transform head;
        [SerializeField] private Vector3 headLocalForward;
        [SerializeField] private Vector3 headLocalRight;

        private SkinnedMeshRenderer face;
        private MaterialPropertyBlock properties;
        private Vector4 portraitFill;

        internal static void SoftenPortrait(Transform root, Vector4 fill)
        {
            var basis = root.GetComponentInChildren<FaceLightingBasis>();
            if (basis == null)
                return;
            basis.portraitFill = fill;
            basis.Refresh();
        }

        internal bool TryGetFringeBasis(out Vector3 direction, out Vector3 up)
        {
            direction = Vector3.zero;
            up = Vector3.up;
            if (head == null)
                return false;
            var forward = head.TransformDirection(headLocalForward).normalized;
            up = Vector3.Cross(forward, head.TransformDirection(headLocalRight)).normalized;
            direction = -forward - up * 0.34f;
            return up.sqrMagnitude > 0f;
        }

        public void Configure(Transform headBone, Transform characterRoot)
        {
            head = headBone;
            headLocalForward = head.InverseTransformDirection(characterRoot.forward);
            headLocalRight = head.InverseTransformDirection(characterRoot.right);
        }

        public void Refresh()
        {
            if (head == null)
            {
                return;
            }

            face = face != null ? face : GetComponent<SkinnedMeshRenderer>();
            properties ??= new MaterialPropertyBlock();
            face.GetPropertyBlock(properties);
            var forward = head.TransformDirection(headLocalForward).normalized;
            // The fourth component places the face-forward plane at the animated head pivot.
            properties.SetVector(ForwardId, new Vector4(forward.x, forward.y, forward.z, -Vector3.Dot(forward, head.position)));
            properties.SetVector(RightId, head.TransformDirection(headLocalRight));
            properties.SetVector(PortraitFillId, portraitFill);
            face.SetPropertyBlock(properties);
        }

        private void OnEnable() => Refresh();

        private void LateUpdate() => Refresh();
    }
}
