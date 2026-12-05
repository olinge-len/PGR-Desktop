using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    /// <summary>
    /// Hover/press feedback for the tray tab: a small scale pop plus a brighter chevron, without
    /// touching the layout of the cards it belongs to.
    /// </summary>
    public sealed class HudTabHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private RectTransform target;
        private Graphic chevron;
        private Color chevronColor;
        private Vector3 baseScale = Vector3.one;

        public void Configure(RectTransform rect, Graphic chevronGraphic)
        {
            target = rect;
            baseScale = rect != null ? rect.localScale : Vector3.one;
            chevron = chevronGraphic;
            chevronColor = chevronGraphic != null ? chevronGraphic.color : Color.white;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            Apply(1.06f, 1.15f);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            Apply(1f, 1f);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            Apply(0.96f, 0.85f);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            Apply(1.06f, 1.15f);
        }

        private void Apply(float scale, float brightness)
        {
            if (target != null)
            {
                target.localScale = baseScale * scale;
            }

            if (chevron != null)
            {
                var color = chevronColor * brightness;
                color.a = chevronColor.a;
                chevron.color = color;
            }
        }

        private void OnDisable()
        {
            Apply(1f, 1f);
        }
    }
}
