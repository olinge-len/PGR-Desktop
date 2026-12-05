using System;
using UnityEngine;

namespace PGRDesktop.App
{
    /// <summary>
    /// Lowers non-essential rendering while the window is in the background and restores the target
    /// frame rate on focus. Global shortcuts are never intercepted: the controller only changes the
    /// frame rate and never captures keyboard or mouse input.
    /// </summary>
    public sealed class FocusPowerController : MonoBehaviour
    {
        [SerializeField] private int focusedFrameRate = 60;

        [SerializeField] private int unfocusedFrameRate = 10;

        public bool IsFocused { get; private set; } = true;

        public int FocusedFrameRate => focusedFrameRate;

        public int UnfocusedFrameRate => unfocusedFrameRate;

        public event Action<bool> FocusChanged;

        private void Awake()
        {
            SetFocused(Application.isFocused);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            SetFocused(hasFocus);
        }

        /// <summary>Applies the frame rate for the given focus state; exposed for tests.</summary>
        public void SetFocused(bool focused)
        {
            IsFocused = focused;
            var rate = focused ? focusedFrameRate : unfocusedFrameRate;
            if (Application.targetFrameRate != rate)
            {
                Application.targetFrameRate = rate;
            }

            FocusChanged?.Invoke(focused);
        }

        public void Configure(int focused, int unfocused)
        {
            focusedFrameRate = Mathf.Clamp(focused, 1, 240);
            unfocusedFrameRate = Mathf.Clamp(unfocused, 1, 240);
            SetFocused(IsFocused);
        }
    }
}
