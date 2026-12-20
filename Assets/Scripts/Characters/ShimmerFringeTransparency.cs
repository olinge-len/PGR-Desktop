using UnityEngine;
using UnityEngine.Rendering;

namespace PGRDesktop.Characters
{
    public sealed class ShimmerFringeTransparency : MonoBehaviour
    {
        private static readonly int EyeMask = Shader.PropertyToID("_PGRFringeEyeMask");
        private static readonly int Transparency = Shader.PropertyToID("_PGRFringeTransparency");
        private static readonly int HairBlend = Shader.PropertyToID("_HairHETStrength");

        [SerializeField] private Transform head;
        [SerializeField] private SkinnedMeshRenderer fringe;
        [SerializeField] private Material closeMaterial;
        [SerializeField] private SkinnedMeshRenderer[] maskRenderers;
        [SerializeField] private Texture2D[] masks;
        [SerializeField] private float fadeDistance;
        [SerializeField, Range(0f, 1f)] private float closeTextureBlend = 0.31f;

        private Material[] original, close;
        private Material[] maskMaterials;
        private MaterialPropertyBlock properties;
        private CommandBuffer commands;
        private Camera attachedCamera;

        public void Configure(Transform headBone, SkinnedMeshRenderer hair, Material material,
            SkinnedMeshRenderer[] renderers, Texture2D[] textures, float distance, float textureBlend = 0.31f)
        {
            head = headBone;
            fringe = hair;
            closeMaterial = material;
            maskRenderers = renderers;
            masks = textures;
            fadeDistance = distance;
            closeTextureBlend = textureBlend;
        }

        private void OnEnable()
        {
            if (fringe == null || closeMaterial == null || head == null || fadeDistance <= 0f)
                return;
            var shader = Resources.Load<Shader>("PGRFringeDepth");
            if (shader == null || !shader.isSupported)
                return;

            original = fringe.sharedMaterials;
            close = (Material[])original.Clone();
            close[0] = closeMaterial;
            properties = new MaterialPropertyBlock();
            commands = new CommandBuffer { name = "Shimmer eye and brow mask" };
            var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)
                ? RenderTextureFormat.R8 : RenderTextureFormat.ARGB32;
            commands.GetTemporaryRT(EyeMask, -1, -1, 0, FilterMode.Bilinear, format, RenderTextureReadWrite.Linear);
            commands.SetRenderTarget(EyeMask);
            commands.ClearRenderTarget(false, true, Color.clear);
            maskMaterials = new Material[masks.Length];
            for (var i = 0; i < masks.Length; i++)
            {
                var material = new Material(shader) { mainTexture = masks[i], hideFlags = HideFlags.HideAndDontSave };
                maskMaterials[i] = material;
                commands.DrawRenderer(maskRenderers[i], material, 0, 1);
            }
            commands.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            Camera.onPreCull += BeforeCamera;
            Camera.onPostRender += AfterCamera;
        }

        private void BeforeCamera(Camera camera)
        {
            if (!fringe.enabled || (camera.cullingMask & (1 << gameObject.layer)) == 0)
                return;
            var distance = Vector3.Distance(head.position, camera.transform.position);
            if (distance >= fadeDistance)
                return;
            var amount = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeDistance, fadeDistance * 0.68f, distance));
            fringe.GetPropertyBlock(properties);
            properties.SetFloat(Transparency, amount * 0.55f);
            properties.SetFloat(HairBlend, amount * closeTextureBlend);
            fringe.SetPropertyBlock(properties);
            fringe.sharedMaterials = close;
            camera.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, commands);
            attachedCamera = camera;
        }

        private void AfterCamera(Camera camera)
        {
            if (camera != attachedCamera)
                return;
            camera.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, commands);
            attachedCamera = null;
            fringe.sharedMaterials = original;
            fringe.GetPropertyBlock(properties);
            properties.SetFloat(Transparency, 0f);
            properties.SetFloat(HairBlend, 0f);
            fringe.SetPropertyBlock(properties);
        }

        private void OnDisable()
        {
            Camera.onPreCull -= BeforeCamera;
            Camera.onPostRender -= AfterCamera;
            if (attachedCamera != null)
                AfterCamera(attachedCamera);
            commands?.Release();
            commands = null;
            if (maskMaterials != null)
                foreach (var material in maskMaterials)
                    Destroy(material);
        }
    }
}
