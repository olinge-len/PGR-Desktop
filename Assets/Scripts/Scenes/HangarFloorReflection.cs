using UnityEngine;

namespace PGRDesktop.Scenes
{
    public sealed class HangarFloorReflection : MonoBehaviour
    {
        [SerializeField] private Renderer[] floor = new Renderer[0];
        [SerializeField] private LayerMask reflectionLayers;
        [SerializeField] private float clipOffset = 0.026f;
        [SerializeField] private int maxTextureWidth;
        [SerializeField] private bool geometryOnly;

        private static readonly int ReflectionTexture = Shader.PropertyToID("_FloorReflectionTex");
        private static readonly int ReflectionMatrix = Shader.PropertyToID("_FloorReflectionVP");
        private static readonly int ReflectionEnabled = Shader.PropertyToID("_FloorReflectionEnabled");
        private static readonly int ReflectionTexelSize = Shader.PropertyToID("_FloorReflectionTex_TexelSize");

        private Camera reflectionCamera;
        private RenderTexture texture;
        private MaterialPropertyBlock properties;
        private Matrix4x4 lastView;
        private Matrix4x4 lastProjection;

        public void Configure(Renderer[] surfaces, LayerMask layers)
        {
            floor = surfaces;
            reflectionLayers = layers;
        }

        public void ConfigureMirror(float clip, int textureWidth)
        {
            clipOffset = clip;
            maxTextureWidth = textureWidth;
            geometryOnly = true;
        }

        private bool[] hiddenSurfaces;

        internal void Invalidate() => lastProjection = Matrix4x4.zero;

        private void OnEnable()
        {
            Camera.onPreCull += RenderReflection;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= RenderReflection;
            ReleaseTexture();

            if (reflectionCamera != null)
            {
                Destroy(reflectionCamera.gameObject);
                reflectionCamera = null;
            }
        }

        private void RenderReflection(Camera source)
        {
            if (floor.Length == 0 || source.cameraType != CameraType.Game || !source.CompareTag("MainCamera"))
            {
                return;
            }

            var planeHeight = transform.position.y;
            if (source.transform.position.y <= planeHeight)
            {
                ReleaseTexture();
                return;
            }

            var view = source.worldToCameraMatrix;
            var projection = source.projectionMatrix;
            var width = Mathf.Max(1, source.pixelWidth / 2);
            var height = Mathf.Max(1, source.pixelHeight / 2);
            if (maxTextureWidth > 0 && width > maxTextureWidth)
            {
                height = Mathf.Max(1, Mathf.RoundToInt(height * maxTextureWidth / (float)width));
                width = maxTextureWidth;
            }
            // Only the static hangar is reflected, so a fixed camera can reuse the last render.
            if (texture != null && texture.width == width && texture.height == height &&
                texture.IsCreated() && view == lastView && projection == lastProjection)
            {
                return;
            }

            if (reflectionCamera == null)
            {
                var cameraObject = new GameObject("Hangar Floor Reflection Camera", typeof(Camera));
                cameraObject.hideFlags = HideFlags.HideAndDontSave;
                reflectionCamera = cameraObject.GetComponent<Camera>();
                reflectionCamera.enabled = false;
            }

            if (texture == null || texture.width != width || texture.height != height)
            {
                ReleaseTexture();
                texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    name = "Hangar Floor Reflection",
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = true,
                    autoGenerateMips = true
                };
            }
            else
            {
                // Avoid sampling from the reflection target while a new view is being written.
                BindFloor(null, Matrix4x4.identity);
            }

            var mirror = Matrix4x4.identity;
            mirror.m11 = -1f;
            mirror.m13 = 2f * planeHeight;
            var reflectedView = view * mirror;
            reflectionCamera.CopyFrom(source);
            reflectionCamera.enabled = false;
            reflectionCamera.targetTexture = texture;
            reflectionCamera.cullingMask = source.cullingMask & reflectionLayers.value;
            reflectionCamera.useOcclusionCulling = false;
            reflectionCamera.allowMSAA = false;
            reflectionCamera.allowHDR = true;
            if (geometryOnly)
            {
                reflectionCamera.clearFlags = CameraClearFlags.SolidColor;
                reflectionCamera.backgroundColor = Color.clear;
                reflectionCamera.depthTextureMode = DepthTextureMode.None;
            }
            reflectionCamera.transform.SetPositionAndRotation(
                mirror.MultiplyPoint3x4(source.transform.position),
                Quaternion.LookRotation(mirror.MultiplyVector(source.transform.forward), mirror.MultiplyVector(source.transform.up)));
            reflectionCamera.worldToCameraMatrix = reflectedView;
            reflectionCamera.projectionMatrix = projection;

            // Clip geometry at the floor surface so the reflection camera cannot see below it.
            var normal = reflectedView.MultiplyVector(Vector3.up).normalized;
            var point = reflectedView.MultiplyPoint3x4(transform.position + Vector3.up * clipOffset);
            reflectionCamera.projectionMatrix = reflectionCamera.CalculateObliqueMatrix(
                new Vector4(normal.x, normal.y, normal.z, -Vector3.Dot(point, normal)));

            var active = RenderTexture.active;
            var invertCulling = GL.invertCulling;
            if (geometryOnly && (hiddenSurfaces == null || hiddenSurfaces.Length != floor.Length))
                hiddenSurfaces = new bool[floor.Length];
            try
            {
                if (geometryOnly)
                    for (var i = 0; i < floor.Length; i++)
                    {
                        if (floor[i] == null) continue;
                        hiddenSurfaces[i] = floor[i].forceRenderingOff;
                        floor[i].forceRenderingOff = true;
                    }
                GL.invertCulling = !invertCulling;
                reflectionCamera.Render();
            }
            finally
            {
                if (geometryOnly)
                    for (var i = 0; i < floor.Length; i++)
                        if (floor[i] != null)
                            floor[i].forceRenderingOff = hiddenSurfaces[i];
                GL.invertCulling = invertCulling;
                RenderTexture.active = active;
            }

            BindFloor(texture, projection * reflectedView);
            lastView = view;
            lastProjection = projection;
        }

        private void ReleaseTexture()
        {
            if (texture == null)
            {
                return;
            }

            BindFloor(null, Matrix4x4.identity);
            if (reflectionCamera != null)
            {
                reflectionCamera.targetTexture = null;
            }
            texture.Release();
            Destroy(texture);
            texture = null;
        }

        private void BindFloor(RenderTexture reflection, Matrix4x4 viewProjection)
        {
            if (properties == null)
            {
                properties = new MaterialPropertyBlock();
            }

            foreach (var surface in floor)
            {
                if (surface == null)
                {
                    continue;
                }

                surface.GetPropertyBlock(properties);
                properties.SetFloat(ReflectionEnabled, reflection != null ? 1f : 0f);
                properties.SetTexture(ReflectionTexture, reflection != null ? reflection : (Texture)Texture2D.blackTexture);
                properties.SetMatrix(ReflectionMatrix, viewProjection);
                if (reflection != null)
                {
                    properties.SetVector(ReflectionTexelSize, new Vector4(
                        1f / reflection.width, 1f / reflection.height, reflection.width, reflection.height));
                }
                surface.SetPropertyBlock(properties);
            }
        }
    }
}
