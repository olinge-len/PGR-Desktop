using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PGRDesktop.Home
{
    /// <summary>
    /// Click target for the character area. Kept separate from the UI controller so that
    /// character interaction rules (Task 8) never depend on the layout code.
    /// </summary>
    public sealed class CharacterHitArea : MonoBehaviour, IPointerClickHandler, IPointerDownHandler,
        IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
    {
        public event Action Clicked;

        /// <summary>Optional interaction driver for characters with legacy animation states.</summary>
        public Characters.CharacterInteractionDriver Driver { get; set; }

        internal Characters.LobbyActionTriggers LobbyTriggers { get; set; }

        public RectTransform RectTransform => (RectTransform)transform;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            Clicked?.Invoke();
            if (LobbyTriggers != null)
            {
                LobbyTriggers.Click(Time.unscaledTimeAsDouble);
            }
            else
            {
                Driver?.HandleClick();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                LobbyTriggers?.Press(Time.unscaledTimeAsDouble, GesturePosition(eventData));
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                LobbyTriggers?.Release();
            }
        }

        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            if (LobbyTriggers != null)
            {
                eventData.useDragThreshold = false;
            }
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                LobbyTriggers?.Drag(Time.unscaledTimeAsDouble, GesturePosition(eventData));
            }
        }

        private void OnDisable() => LobbyTriggers?.CancelPointer();

        private static Vector2 GesturePosition(PointerEventData eventData)
        {
            return eventData.position / Mathf.Max(1, Mathf.Min(Screen.width, Screen.height));
        }
    }
}
