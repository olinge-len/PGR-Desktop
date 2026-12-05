using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PGRDesktop.Home
{
    internal sealed class LauncherContextTarget : MonoBehaviour, IPointerClickHandler
    {
        public Action<Vector2> Open { private get; set; }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                Open?.Invoke(eventData.position);
            }
        }
    }
}

