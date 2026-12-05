using PGRDesktop.Settings;
using UnityEngine;

namespace PGRDesktop.App
{
    /// <summary>
    /// Post processing for the 3D stage: bloom (bright pass + blur) plus contrast, saturation and
    /// vignette. Screen space overlay UI is drawn after this pass, so only the world is affected.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class StagePostFx : MonoBehaviour
    {
        private static readonly int UserTone = Shader.PropertyToID("_UserTone");
        private static readonly int UserColor = Shader.PropertyToID("_UserColor");
        private static readonly int UserDetail = Shader.PropertyToID("_UserDetail");
        private const int FilterPass = 5;
        private Material material;
        private DesktopFilterSettings userFilter;
        private bool userFilterActive;
        internal Camera CharacterCamera { get; set; }
        internal bool PreserveCharacterHighlights { get; set; }
        public float WideBloomIntensity { get; set; }

        private const float CharacterBloomThreshold = 0.30f;

        internal DesktopFilterSettings UserFilter
        {
            get => userFilter;
            set
            {
                value.Normalize();
                userFilter = value;
                userFilterActive = !value.IsNeutral;
                ApplyUserFilter();
            }
        }

        private void ApplyUserFilter()
        {
            if (material == null || !userFilterActive)
                return;

            material.SetVector(UserTone, new Vector4(Mathf.Pow(2f, userFilter.Exposure), userFilter.BlackPoint,
                1f / (1f + userFilter.Gamma), 1f + userFilter.Contrast));
            material.SetVector(UserColor, new Vector4(1f + userFilter.Saturation, userFilter.Vibrance,
                userFilter.Temperature, userFilter.Tint));
            material.SetVector(UserDetail, new Vector4(userFilter.Sharpen, userFilter.Vignette, 0f, 0f));
        }

        /// <summary>Runtime calibration entry (used by the -pgrCalib debug flag).</summary>
        public void Configure(float threshold, float bloomIntensity, float contrast, float saturation, float brightness, float vignette)
        {
            if (material == null)
            {
                var shader = Shader.Find("PGRDesktop/PostFx");
                if (shader == null || !shader.isSupported)
                {
                    return;
                }

                material = new Material(shader);
                ApplyUserFilter();
            }

            material.SetFloat("_Threshold", threshold);
            material.SetFloat("_BloomIntensity", bloomIntensity);
            material.SetFloat("_Contrast", contrast);
            material.SetFloat("_Saturation", saturation);
            material.SetFloat("_Brightness", brightness);
            material.SetFloat("_Vignette", vignette);
            material.SetFloat("_LinearToSrgb", 0f);
        }

        private void OnEnable()
        {
            var shader = Shader.Find("PGRDesktop/PostFx");
            if (shader != null && shader.isSupported)
            {
                material = new Material(shader);
                Configure(0.90f, 0.28f, 1.02f, 1.12f, 1.03f, 0.04f);
                ApplyUserFilter();
            }
        }

        private void OnDisable()
        {
            if (material != null)
            {
                Destroy(material);
                material = null;
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (CharacterCamera == null)
            {
                Grade(source, destination);
                return;
            }

            // Keep the far color buffer and clear depth before rendering the character's lens.
            var descriptor = source.descriptor;
            var characterBloom = PreserveCharacterHighlights && material != null &&
                SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf);
            if (characterBloom)
                descriptor.colorFormat = RenderTextureFormat.ARGBHalf;
            descriptor.depthBufferBits = 24;
            descriptor.bindMS = false;
            descriptor.msaaSamples = Mathf.Max(1, QualitySettings.antiAliasing);
            descriptor.msaaSamples = SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor);
            var combined = RenderTexture.GetTemporary(descriptor);
            var previousTarget = CharacterCamera.targetTexture;
            var previousActive = RenderTexture.active;
            try
            {
                if (characterBloom)
                    Graphics.Blit(source, combined, material, 3);
                else
                    Graphics.Blit(source, combined);
                CharacterCamera.targetTexture = combined;
                CharacterCamera.aspect = (float)source.width / source.height;
                CharacterCamera.Render();
                Grade(combined, destination, characterBloom);
            }
            finally
            {
                CharacterCamera.targetTexture = previousTarget;
                CharacterCamera.ResetAspect();
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(combined);
            }
        }

        private void Grade(RenderTexture source, RenderTexture destination, bool characterBloom = false)
        {
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var halfWidth = Mathf.Max(1, source.width / 2);
            var halfHeight = Mathf.Max(1, source.height / 2);
            var bloom = RenderTexture.GetTemporary(halfWidth, halfHeight, 0, source.format);
            RenderTexture wide = null;
            RenderTexture blur = null;
            RenderTexture characterNarrow = null;
            RenderTexture characterWide = null;
            RenderTexture characterScratch = null;
            try
            {
                material.SetFloat("_CharacterBloomEnabled", characterBloom ? 1f : 0f);
                Graphics.Blit(source, bloom, material, 0);
                material.SetTexture("_BloomTex", bloom);
                material.SetFloat("_WideBloomIntensity", WideBloomIntensity);
                var width = Mathf.Max(1, source.width / 4);
                var height = Mathf.Max(1, source.height / 4);
                if (WideBloomIntensity > 0f)
                {
                    wide = RenderTexture.GetTemporary(width, height, 0, source.format);
                    blur = RenderTexture.GetTemporary(width, height, 0, source.format);
                    Graphics.Blit(bloom, wide);
                    Blur(wide, blur, wide, 1f);
                    material.SetTexture("_WideBloomTex", wide);
                }
                if (characterBloom)
                {
                    characterNarrow = RenderTexture.GetTemporary(width, height, 0, source.format);
                    characterWide = RenderTexture.GetTemporary(width, height, 0, source.format);
                    characterScratch = RenderTexture.GetTemporary(width, height, 0, source.format);
                    material.SetFloat("_CharacterBloomThreshold", CharacterBloomThreshold);
                    Graphics.Blit(source, characterNarrow, material, 4);
                    var scale = source.height / 900f;
                    Blur(characterNarrow, characterScratch, characterNarrow, scale * 0.68f);
                    Blur(characterNarrow, characterScratch, characterWide, scale * 1.8f);
                    material.SetTexture("_CharacterNarrowBloomTex", characterNarrow);
                    material.SetTexture("_CharacterWideBloomTex", characterWide);
                }

                Composite(source, destination);
            }
            finally
            {
                if (wide != null)
                {
                    RenderTexture.ReleaseTemporary(wide);
                }
                if (blur != null)
                {
                    RenderTexture.ReleaseTemporary(blur);
                }
                if (characterNarrow != null)
                    RenderTexture.ReleaseTemporary(characterNarrow);
                if (characterWide != null)
                    RenderTexture.ReleaseTemporary(characterWide);
                if (characterScratch != null)
                    RenderTexture.ReleaseTemporary(characterScratch);
                RenderTexture.ReleaseTemporary(bloom);
            }
        }

        private void Composite(RenderTexture source, RenderTexture destination)
        {
            if (!userFilterActive)
            {
                Graphics.Blit(source, destination, material, 1);
                return;
            }

            // Apply the user's filter after the scene and character lighting have been composited.
            var graded = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGBHalf,
                RenderTextureReadWrite.Linear);
            graded.wrapMode = TextureWrapMode.Clamp;
            try
            {
                Graphics.Blit(source, graded, material, 1);
                Graphics.Blit(graded, destination, material, FilterPass);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(graded);
            }
        }

        private void Blur(RenderTexture source, RenderTexture scratch, RenderTexture destination, float radius)
        {
            material.SetVector("_BlurStep", new Vector4(radius, 0f, 0f, 0f));
            Graphics.Blit(source, scratch, material, 2);
            material.SetVector("_BlurStep", new Vector4(0f, radius, 0f, 0f));
            Graphics.Blit(scratch, destination, material, 2);
        }
    }
}
