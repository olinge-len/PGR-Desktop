using UnityEngine;

namespace PGRDesktop.Home
{
    /// <summary>Captures the graded stage before the screen-space desktop is drawn.</summary>
    [RequireComponent(typeof(Camera))]
    internal sealed class LauncherBackdrop : MonoBehaviour
    {
        private static readonly int Backdrop = Shader.PropertyToID("_Backdrop");
        private static readonly int HasBackdrop = Shader.PropertyToID("_HasBackdrop");

        private Material glass;
        private RenderTexture texture;

        public void SetSurface(Material surface)
        {
            if (glass == surface)
            {
                return;
            }

            ReleaseTexture();
            glass = surface;
            enabled = surface != null;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (glass != null)
            {
                var width = Mathf.Max(1, source.width / 3);
                var height = Mathf.Max(1, source.height / 3);
                if (texture == null || width != texture.width || height != texture.height)
                {
                    ReleaseTexture();
                    texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
                    {
                        name = "Launcher Stage Backdrop",
                        filterMode = FilterMode.Bilinear,
                        wrapMode = TextureWrapMode.Clamp,
                        hideFlags = HideFlags.HideAndDontSave
                    };
                    glass.SetTexture(Backdrop, texture);
                    glass.SetFloat(HasBackdrop, 1f);
                }

                Graphics.Blit(source, texture);
            }
            Graphics.Blit(source, destination);
        }

        private void OnDisable() => ReleaseTexture();

        private void ReleaseTexture()
        {
            if (glass != null)
            {
                glass.SetFloat(HasBackdrop, 0f);
                glass.SetTexture(Backdrop, null);
            }
            if (texture != null)
            {
                texture.Release();
                Destroy(texture);
                texture = null;
            }
        }
    }
}

