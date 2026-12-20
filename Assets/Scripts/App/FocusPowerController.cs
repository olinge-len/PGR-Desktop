using System;
using UnityEngine;

namespace PGRDesktop.App
{
    /// <summary>
    /// Applies the selected frame pacing on focus and reduces rendering while in the background.
    /// </summary>
    public sealed class FocusPowerController : MonoBehaviour
    {
        [SerializeField] private int focusedFrameRate = 60;

        [SerializeField] private int unfocusedFrameRate = 10;

        private bool verticalSync;
        private int? wallpaperFrameRate;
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
            var changed = IsFocused != focused;
            IsFocused = focused;
            ApplyFramePacing();

            if (changed)
            {
                UnityEngine.Debug.Log($"[PGRDesktop] effective focus={focused}, frameRate={Application.targetFrameRate}");
                FocusChanged?.Invoke(focused);
            }
        }

        public void Configure(int focused, int unfocused, bool verticalSync = false)
        {
            focusedFrameRate = Mathf.Clamp(focused, 1, 240);
            unfocusedFrameRate = Mathf.Clamp(unfocused, 1, 240);
            this.verticalSync = verticalSync;
            SetFocused(IsFocused);
        }

        internal void SetWallpaperFrameRate(int? rate)
        {
            wallpaperFrameRate = rate;
            ApplyFramePacing();
        }

        private void ApplyFramePacing()
        {
            // A desktop v-sync interval overrides targetFrameRate. Disable it while throttling.
            QualitySettings.vSyncCount = !wallpaperFrameRate.HasValue && IsFocused && verticalSync ? 1 : 0;
            Application.targetFrameRate = wallpaperFrameRate ?? (IsFocused ? focusedFrameRate : unfocusedFrameRate);
        }
    }
}
