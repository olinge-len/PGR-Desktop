using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    internal sealed class LauncherRowFocus : MonoBehaviour, ISelectHandler
    {
        public ScrollRect Scroll { private get; set; }

        public void OnSelect(BaseEventData eventData)
        {
            if (eventData is PointerEventData)
            {
                return;
            }

            var row = (RectTransform)transform;
            var top = -row.anchoredPosition.y;
            var current = Scroll.content.anchoredPosition.y;
            var next = Mathf.Clamp(current, top + row.rect.height - Scroll.viewport.rect.height, top);
            var limit = Mathf.Max(0f, Scroll.content.rect.height - Scroll.viewport.rect.height);
            Scroll.StopMovement();
            Scroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(next, 0f, limit));
        }
    }
}

