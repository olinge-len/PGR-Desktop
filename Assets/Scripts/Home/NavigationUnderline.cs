using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    internal sealed class NavigationUnderline : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        private const float ExpandedWidth = 24f;

        private Button button;
        private Image line;
        private float progress;
        private bool hovered;
        private bool keyboardSelected;
        private bool pageActive;

        public void Configure(Button navigationButton, Image underline)
        {
            button = navigationButton;
            line = underline;
            Draw();
        }

        public void SetPageActive(bool active) => pageActive = active;

        public void OnPointerEnter(PointerEventData eventData) => hovered = true;

        public void OnPointerExit(PointerEventData eventData) => hovered = false;

        public void OnSelect(BaseEventData eventData) => keyboardSelected = !(eventData is PointerEventData);

        public void OnDeselect(BaseEventData eventData) => keyboardSelected = false;

        private void Update()
        {
            var show = button.IsInteractable() && (hovered || keyboardSelected || pageActive);
            var next = Mathf.MoveTowards(progress, show ? 1f : 0f, Time.unscaledDeltaTime / (show ? 0.24f : 0.18f));
            if (next != progress)
            {
                progress = next;
                Draw();
            }
        }

        private void OnDisable()
        {
            hovered = false;
            keyboardSelected = false;
            progress = 0f;
            if (line != null)
            {
                Draw();
            }
        }

        private void Draw()
        {
            line.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.SmoothStep(0f, ExpandedWidth, progress));
            var color = HomeUIController.Accent;
            color.a = progress;
            line.color = color;
        }
    }
}
