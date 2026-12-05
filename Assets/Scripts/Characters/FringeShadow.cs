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
        private Transform head;
        [SerializeField] private SkinnedMeshRenderer fringe;
        private SkinnedMeshRenderer face;
        private Transform keyLight, frontLight;
        private RenderTexture depth;
        private Material caster;
        private MaterialPropertyBlock properties;
        private CommandBuffer commands;
        private int renderedFrame = -1;

        public void Configure(SkinnedMeshRenderer hair) => fringe = hair;

        private void OnEnable()
        {
            face = GetComponent<SkinnedMeshRenderer>();
            var sibling = transform.parent.Find("R6LuxiyaMd010011Hair01") ??
                          transform.parent.Find("R6LuxiyaMd019271Hair01");
            if (fringe == null && sibling != null)
                fringe = sibling.GetComponent<SkinnedMeshRenderer>();
            head = System.Array.Find(face.bones, bone => bone != null && bone.name == "Bip001Head");
            keyLight = GameObject.Find("Directional Light-Day")?.transform;
            frontLight = GameObject.Find("Directional Light-Front")?.transform;
            var shader = Resources.Load<Shader>("PGRFringeDepth");
            if (head == null || fringe == null || shader == null || !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RHalf))
                return;

            caster = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            depth = new RenderTexture(Resolution, Resolution, 0, RenderTextureFormat.RHalf, RenderTextureReadWrite.Linear)
            {
                name = "Pyroath fringe depth", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point
            };
            if (!depth.Create())
            {
                enabled = false;
                return;
            }
            properties = new MaterialPropertyBlock();
            commands = new CommandBuffer { name = "Pyroath fringe depth" };
            renderedFrame = -1;
            Camera.onPreCull += Draw;
        }

        private void Draw(Camera camera)
        {
            if (renderedFrame == Time.frameCount || (camera.cullingMask & (1 << gameObject.layer)) == 0 || !face.enabled || !fringe.enabled)
                return;

            renderedFrame = Time.frameCount;
            var direction = keyLight != null ? keyLight.forward : new Vector3(-0.25f, -0.55f, -0.8f);
            if (frontLight != null) direction = Vector3.Slerp(direction, frontLight.forward, 0.65f);
            var basis = Matrix4x4.TRS(head.position, Quaternion.LookRotation(direction), Vector3.one).inverse;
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
            properties.SetFloat(Strength, 0.34f);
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
