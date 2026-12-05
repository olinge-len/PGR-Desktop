using UnityEngine;

namespace PGRDesktop.Characters
{
    [RequireComponent(typeof(SkinnedMeshRenderer))]
    public sealed class FaceLightingBasis : MonoBehaviour
    {
        private static readonly int ForwardId = Shader.PropertyToID("_PGRFaceForward");
        private static readonly int RightId = Shader.PropertyToID("_PGRFaceRight");

        [SerializeField] private Transform head;
        [SerializeField] private Vector3 headLocalForward;
        [SerializeField] private Vector3 headLocalRight;

        private SkinnedMeshRenderer face;
        private MaterialPropertyBlock properties;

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
            face.SetPropertyBlock(properties);
        }

        private void OnEnable() => Refresh();

        private void LateUpdate() => Refresh();
    }
}
