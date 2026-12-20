using UnityEngine;
using UnityEngine.Rendering;

namespace PGRDesktop.Characters
{
    // The small light-space map covers only the animated head, so individual bangs
    // still cast readable shadows when the stage camera moves into a close-up.
    public sealed class FringeShadow : MonoBehaviour
    {
        private const int Resolution = 1024;
        private static readonly int Projection = Shader.PropertyToID("_PGRFringeProjection");
        private static readonly int Depth = Shader.PropertyToID("_PGRFringeDepth");
        private static readonly int Strength = Shader.PropertyToID("_PGRFringeStrength");
        private static readonly int Contact = Shader.PropertyToID("_PGRFringeContact");
        private static readonly int Tint = Shader.PropertyToID("_PGRFringeTint");
        private Transform head;
        [SerializeField] private SkinnedMeshRenderer fringe;
        [SerializeField, Range(0f, 1f)] private float strength = 0.16f;
        private SkinnedMeshRenderer face;
        private FaceLightingBasis lightingBasis;
        [SerializeField] private Vector4 contact = new Vector4(0.005f, 0.025f, 0.11f, 0.26f);
        [SerializeField] private Vector4 tint = new Vector4(0.65f, 0.88f, 0.82f, 0f);
        private RenderTexture depth;
        private Material caster;
        private MaterialPropertyBlock properties;
        private CommandBuffer commands;
        private int renderedFrame = -1;

        public void Configure(SkinnedMeshRenderer hair) => fringe = hair;

        internal static void Attach(Transform root, float opacity, Vector4 contactRange, Vector4 shadowTint)
        {
            var face = root.GetComponentInChildren<FaceLightingBasis>();
            if (face == null || face.transform.parent == null)
                return;
            if (!face.TryGetComponent<FringeShadow>(out var shadow))
                shadow = face.gameObject.AddComponent<FringeShadow>();
            shadow.strength = opacity;
            shadow.contact = contactRange;
            shadow.tint = shadowTint;
        }

        private void OnEnable()
        {
            face = GetComponent<SkinnedMeshRenderer>();
            if (face == null || transform.parent == null)
                return;
            if (fringe == null)
            {
                fringe = System.Array.Find(transform.parent.GetComponentsInChildren<SkinnedMeshRenderer>(true),
                    part => part.transform.parent == transform.parent &&
                            (part.name.EndsWith("Hair01", System.StringComparison.Ordinal) ||
                             part.name.EndsWith("Hair", System.StringComparison.Ordinal)));
            }
            head = System.Array.Find(face.bones, bone => bone != null && bone.name == "Bip001Head");
            lightingBasis = GetComponent<FaceLightingBasis>();
            var shader = Resources.Load<Shader>("PGRFringeDepth");
            if (head == null || fringe == null || shader == null || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf))
                return;

            caster = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            depth = new RenderTexture(Resolution, Resolution, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear)
            {
                name = "Lobby fringe depth", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point
            };
            if (!depth.Create())
            {
                enabled = false;
                return;
            }
            properties = new MaterialPropertyBlock();
            commands = new CommandBuffer { name = "Lobby fringe depth" };
            renderedFrame = -1;
            Camera.onPreCull += Draw;
        }

        private void Draw(Camera camera)
        {
            if (renderedFrame == Time.frameCount || (camera.cullingMask & (1 << gameObject.layer)) == 0 || !face.enabled || !fringe.enabled)
                return;

            renderedFrame = Time.frameCount;
            var rotation = lightingBasis != null && lightingBasis.TryGetFringeBasis(out var direction, out var up)
                ? Quaternion.LookRotation(direction, up)
                : Quaternion.LookRotation(-camera.transform.forward, camera.transform.up);
            var basis = Matrix4x4.TRS(head.position, rotation, Vector3.one).inverse;
            var projection = Matrix4x4.Translate(Vector3.one * 0.5f) * Matrix4x4.Scale(Vector3.one * 2.5f) * basis;
            caster.SetMatrix(Projection, projection);
            var previous = RenderTexture.active;
            commands.Clear();
            commands.SetRenderTarget(depth);
            commands.ClearRenderTarget(false, true, Color.white);
            commands.DrawRenderer(fringe, caster, 0, 0);
            Graphics.ExecuteCommandBuffer(commands);
            RenderTexture.active = previous;
            face.GetPropertyBlock(properties);
            properties.SetMatrix(Projection, projection);
            properties.SetTexture(Depth, depth);
            properties.SetFloat(Strength, strength);
            properties.SetVector(Contact, contact);
            properties.SetVector(Tint, tint);
            face.SetPropertyBlock(properties);
        }

        private void OnDisable()
        {
            Camera.onPreCull -= Draw;
            if (properties != null && face != null)
            {
                face.GetPropertyBlock(properties);
                properties.SetTexture(Depth, Texture2D.whiteTexture);
                properties.SetFloat(Strength, 0f);
                face.SetPropertyBlock(properties);
            }
            commands?.Release();
            commands = null;
            if (depth != null) { depth.Release(); Destroy(depth); }
            if (caster != null) Destroy(caster);
        }
    }
}
