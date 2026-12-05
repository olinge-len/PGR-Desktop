using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    /// <summary>
    /// Full screen black fade used while an environment is loading. Keeps the UI usable (no raycast
    /// target) and always returns to transparent when a switch fails.
    /// </summary>
    public sealed class SceneFadeOverlay : MonoBehaviour
    {
        private Image image;

        public float Alpha => image != null ? image.color.a : 0f;

        public bool IsFading { get; private set; }

        public static SceneFadeOverlay Create(Transform parent)
        {
            var go = new GameObject("SceneFadeOverlay", typeof(RectTransform)) { layer = parent.gameObject.layer };
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var overlay = go.AddComponent<SceneFadeOverlay>();
            overlay.image = go.AddComponent<Image>();
            overlay.image.color = new Color(0f, 0f, 0f, 0f);
            overlay.image.raycastTarget = false;
            return overlay;
        }

        public IEnumerator FadeOut(float duration)
        {
            IsFading = true;
            yield return FadeTo(1f, duration);
            IsFading = false;
        }

        public IEnumerator FadeIn(float duration)
        {
            IsFading = true;
            yield return FadeTo(0f, duration);
            IsFading = false;
        }

        public IEnumerator FadeTo(float targetAlpha, float duration)
        {
            if (image == null)
            {
                yield break;
            }

            var start = image.color.a;
            var elapsed = 0f;
            duration = Mathf.Max(0.01f, duration);
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                image.color = new Color(0f, 0f, 0f, Mathf.Lerp(start, targetAlpha, t));
                yield return null;
            }

            image.color = new Color(0f, 0f, 0f, targetAlpha);
        }

        public void Clear()
        {
            if (image != null)
            {
                image.color = new Color(0f, 0f, 0f, 0f);
            }

            IsFading = false;
        }
    }
}
