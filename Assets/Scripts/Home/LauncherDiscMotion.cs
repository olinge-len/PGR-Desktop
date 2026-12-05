using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    internal sealed class LauncherDiscMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        // The lobby timeline turns layers 02 and 03 in opposite directions every six seconds.
        private const float RotationPeriod = 6f;

        private RectTransform disc;
        private Image segments;
        private Image reticle;
        private Image glow;
        private float angle;
        private float angleVelocity;
        private float hoverAmount;
        private float impulse;
        private bool expanded;
        private bool hovering;

        public void Configure(RectTransform root, Image segments, Image reticle, Image glow)
        {
            disc = root;
            this.segments = segments;
            this.reticle = reticle;
            this.glow = glow;
            ApplyMotion(0f, 0f);
        }

        public void SetExpanded(bool value)
        {
            expanded = value;
            impulse = 1f;
        }

        public void OnPointerEnter(PointerEventData eventData) => hovering = true;

        public void OnPointerExit(PointerEventData eventData) => hovering = false;

        private void OnDisable() => hovering = false;

        private void Update()
        {
            var delta = Time.unscaledDeltaTime;
            hoverAmount = Mathf.MoveTowards(hoverAmount, hovering ? 1f : 0f, delta * 5f);
            impulse = Mathf.MoveTowards(impulse, 0f, delta * 2.4f);
            var target = (expanded ? -42f : 0f) - hoverAmount * 10f;
            angle = Mathf.SmoothDampAngle(angle, target, ref angleVelocity, 0.12f, Mathf.Infinity, delta);
            var phase = Mathf.Repeat(Time.unscaledTime / RotationPeriod, 1f);
            var pulse = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(phase * 2f * Mathf.PI)), 6f);
            ApplyMotion(phase * 360f, pulse);
        }

        private void ApplyMotion(float spin, float pulse)
        {
            var flash = Mathf.Sin(impulse * Mathf.PI);
            disc.localScale = Vector3.one * (1f + 0.055f * hoverAmount + 0.072f * flash);
            segments.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle - spin);
            reticle.rectTransform.localRotation = Quaternion.Euler(0f, 0f, spin - angle * 0.65f);
            reticle.color = new Color(0.88f, 0.83f, 1f, 0.29f + 0.24f * hoverAmount + 0.15f * flash);
            glow.color = new Color(0.73f, 0.61f, 1f, 0.14f + 0.17f * pulse + 0.31f * flash + 0.16f * hoverAmount);
        }
    }
}
