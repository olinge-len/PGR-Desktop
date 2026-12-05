using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    internal sealed class DockGlass : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerExitHandler
    {
        private static readonly int SizeProperty = Shader.PropertyToID("_Size");
        private static readonly int PointerProperty = Shader.PropertyToID("_Pointer");
        private static readonly int SheenProperty = Shader.PropertyToID("_Sheen");

        private RectTransform panel;
        private Canvas canvas;
        private Material glass;
        private Vector2 pointer;
        private Vector4 lastPointer;
        private Vector4 lastSheen;
        private float reflection;
        private float restartsAt;
        private bool hovering;
        private bool idleSheen;

        public Material Configure(Image surface, bool sweepWhenIdle, string shaderName = "PGRDockGlass")
        {
            panel = surface.rectTransform;
            canvas = surface.canvas;
            idleSheen = sweepWhenIdle;
            var shader = Resources.Load<Shader>(shaderName);
            if (shader != null && shader.isSupported)
            {
                glass = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                surface.sprite = null;
                surface.type = Image.Type.Simple;
                surface.material = glass;
                OnRectTransformDimensionsChange();
                UpdateSurface();
            }
            return glass;
        }

        public void OnPointerEnter(PointerEventData data)
        {
            hovering = true;
            OnPointerMove(data);
        }

        public void OnPointerMove(PointerEventData data)
        {
            var camera = data.enterEventCamera ?? canvas?.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, data.position, camera, out var local))
            {
                pointer = local - panel.rect.min;
            }
        }

        public void OnPointerExit(PointerEventData data)
        {
            hovering = false;
        }

        private void OnEnable()
        {
            restartsAt = Time.unscaledTime;
        }

        private void OnDisable()
        {
            hovering = false;
            reflection = 0f;
            if (glass != null)
            {
                glass.SetVector(PointerProperty, Vector4.zero);
                lastPointer = Vector4.zero;
            }
        }

        private void Update()
        {
            if (glass == null)
            {
                return;
            }

            reflection = Mathf.MoveTowards(reflection, hovering ? 1f : 0f, Time.unscaledDeltaTime * 7f);
            UpdateSurface();
        }

        private void UpdateSurface()
        {
            var currentPointer = reflection > 0f
                ? new Vector4(pointer.x, pointer.y, reflection, idleSheen ? 122f : 170f)
                : Vector4.zero;
            if (lastPointer != currentPointer)
            {
                glass.SetVector(PointerProperty, currentPointer);
                lastPointer = currentPointer;
            }
            if (idleSheen)
            {
                var phase = Mathf.Repeat(Time.unscaledTime - restartsAt + 1.1f, 5.5f);
                var sheen = Vector4.zero;
                if (phase > 4.6f)
                {
                    var progress = (phase - 4.6f) / 0.9f;
                    var size = panel.rect.size;
                    var x = Mathf.Lerp(-38f, size.x + size.y * 0.54f + 38f, Mathf.SmoothStep(0f, 1f, progress));
                    sheen = new Vector4(x, Mathf.Sin(Mathf.PI * progress) * 0.72f, 0f, 0f);
                }
                if (lastSheen != sheen)
                {
                    glass.SetVector(SheenProperty, sheen);
                    lastSheen = sheen;
                }
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (glass != null)
            {
                var size = panel.rect.size;
                glass.SetVector(SizeProperty, new Vector4(size.x, size.y, 0f, 0f));
            }
        }

        private void OnDestroy()
        {
            if (glass != null)
            {
                Destroy(glass);
            }
        }
    }
}
