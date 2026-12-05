using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    internal sealed class DockEntryFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
        ISelectHandler, IDeselectHandler
    {
        private ScrollRect scroll;
        private Image fill;
        private Image node;
        private RectTransform icon;
        private Text label;
        private Vector2 fillPosition;
        private Vector2 nodePosition;
        private Vector2 iconPosition;
        private Vector2 labelPosition;
        private float highlight;
        private float enterOffset;
        private bool hovered;
        private bool keyboardSelected;

        public void Configure(ScrollRect viewport, Image diamondFill, Image diamond, Image glyph, Text caption)
        {
            scroll = viewport;
            fill = diamondFill;
            node = diamond;
            icon = glyph.rectTransform;
            label = caption;
            fillPosition = fill.rectTransform.anchoredPosition;
            nodePosition = node.rectTransform.anchoredPosition;
            iconPosition = icon.anchoredPosition;
            labelPosition = label.rectTransform.anchoredPosition;
            Refresh();
        }

        public void SetEnterOffset(float offset)
        {
            enterOffset = offset;
            Refresh();
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
        }

        public void OnSelect(BaseEventData eventData)
        {
            keyboardSelected = !(eventData is PointerEventData);
            if (keyboardSelected)
            {
                var rect = (RectTransform)transform;
                var tileLeft = rect.anchoredPosition.x;
                var viewportLeft = -scroll.content.anchoredPosition.x;
                var viewportWidth = scroll.viewport.rect.width;
                var nextLeft = Mathf.Clamp(viewportLeft, tileLeft + rect.rect.width - viewportWidth, tileLeft);
                scroll.StopMovement();
                scroll.content.anchoredPosition = new Vector2(-nextLeft, 0f);
            }
        }

        public void OnDeselect(BaseEventData eventData)
        {
            keyboardSelected = false;
        }

        private void Update()
        {
            var next = Mathf.MoveTowards(highlight, hovered || keyboardSelected ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            if (next != highlight)
            {
                highlight = next;
                Refresh();
            }
        }

        private void OnDisable()
        {
            hovered = false;
            keyboardSelected = false;
            highlight = 0f;
            enterOffset = 0f;
            Refresh();
        }

        private void Refresh()
        {
            if (node == null)
            {
                return;
            }

            node.color = Color.Lerp(new Color32(116, 186, 203, 170), HomeUIController.Accent, highlight);
            fill.color = Color.Lerp(new Color32(9, 24, 32, 255), new Color32(26, 66, 78, 255), highlight);
            label.color = Color.Lerp(HomeUIController.TextLight, HomeUIController.Accent, highlight);
            var rise = Vector2.up * (highlight * 3.5f - enterOffset);
            fill.rectTransform.anchoredPosition = fillPosition + rise;
            node.rectTransform.anchoredPosition = nodePosition + rise;
            icon.anchoredPosition = iconPosition + rise;
            label.rectTransform.anchoredPosition = labelPosition + rise;
        }
    }
}
