using PGRDesktop.Settings;
using UnityEngine;

namespace PGRDesktop.App
{
    /// <summary>Applies persisted settings that can be verified without touching the real window.</summary>
    public static class RuntimeSettings
    {
        public static void ApplyAudio(UserSettings settings)
        {
            if (settings == null)
            {
                return;
            }

            AudioListener.volume = settings.Muted ? 0f : Mathf.Clamp01(settings.AudioVolume);
        }

        /// <summary>
        /// Resolves the window mode to apply. A CLI windowed override wins over the saved setting so
        /// verification captures never resize the user's desktop.
        /// </summary>
        public static ScreenRequest ResolveScreen(UserSettings settings, bool windowedOverride, int maxWidth, int maxHeight)
        {
            if (settings == null)
            {
                return new ScreenRequest(1920, 1080, false, false);
            }

            var width = Mathf.Clamp(settings.Width, UserSettings.MinWindowWidth, Mathf.Max(UserSettings.MinWindowWidth, maxWidth));
            var height = Mathf.Clamp(settings.Height, UserSettings.MinWindowHeight, Mathf.Max(UserSettings.MinWindowHeight, maxHeight));
            var fullScreen = settings.FullScreen && !windowedOverride;
            return new ScreenRequest(width, height, fullScreen, windowedOverride);
        }
    }

    public readonly struct ScreenRequest
    {
        public readonly int Width;
        public readonly int Height;
        public readonly bool FullScreen;
        public readonly bool WindowedOverride;

        public ScreenRequest(int width, int height, bool fullScreen, bool windowedOverride)
        {
            Width = width;
            Height = height;
            FullScreen = fullScreen;
            WindowedOverride = windowedOverride;
        }
    }
}
