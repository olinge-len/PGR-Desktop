using System;
using System.Linq;
using UnityEngine;

namespace PGRDesktop.Settings
{
    public enum IdleWallpaperFit { Fill, Fit, Stretch }
    public enum IdleWallpaperOrder { Sequential, Shuffle, Fixed }

    [Serializable]
    public sealed class IdleWallpaperSettings
    {
        public bool Disabled;
        public int IdleMinutes = 30;
        public int RotateSeconds = 300;
        public int FrameRate = 15;
        public IdleWallpaperFit Fit;
        public IdleWallpaperOrder Order;
        public bool PlayVideoAudio;
        public bool AllowEngineScenes = true;
        public string[] LocalFiles = Array.Empty<string>();
        public string[] DisabledImages = Array.Empty<string>();
        public string[] WorkshopSelection = Array.Empty<string>();

        public void Normalize()
        {
            IdleMinutes = IdleMinutes <= 0 ? 30 : Mathf.Clamp(IdleMinutes, 1, 240);
            RotateSeconds = RotateSeconds <= 0 ? 300 : Mathf.Clamp(RotateSeconds, 10, 3600);
            if (FrameRate != 10 && FrameRate != 15 && FrameRate != 30 && FrameRate != 60)
                FrameRate = 15;
            if (!Enum.IsDefined(typeof(IdleWallpaperFit), Fit)) Fit = IdleWallpaperFit.Fill;
            if (!Enum.IsDefined(typeof(IdleWallpaperOrder), Order)) Order = IdleWallpaperOrder.Sequential;
            LocalFiles = Clean(LocalFiles);
            DisabledImages = Clean(DisabledImages);
            WorkshopSelection = Clean(WorkshopSelection);
        }

        private static string[] Clean(string[] paths) => (paths ?? Array.Empty<string>())
            .Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        internal IdleWallpaperSettings Copy()
        {
            var copy = (IdleWallpaperSettings)MemberwiseClone();
            copy.LocalFiles = (string[])LocalFiles.Clone();
            copy.DisabledImages = (string[])DisabledImages.Clone();
            copy.WorkshopSelection = (string[])WorkshopSelection.Clone();
            return copy;
        }
    }
}
