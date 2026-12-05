using System;
using UnityEngine;

namespace PGRDesktop.Settings
{
    [Serializable]
    public struct LauncherAppearance
    {
        internal const float MinSize = 70f;
        internal const float MaxSize = 115f;
        internal const float MaxLean = 10f;
        internal const float DefaultTilt = 2.5f;
        internal static readonly Color32 DefaultTint = new Color32(160, 132, 200, 255);

        public string TintHex;
        // Offsets keep the previous launcher appearance when this section is absent from a save.
        public float SizeOffset;
        public float Horizontal;
        public float Vertical;
        public float TiltOffset;

        internal float SizePercent => 100f + SizeOffset;
        internal float Tilt => DefaultTilt + TiltOffset;
        internal Color Tint => TryReadTint(TintHex, out var color) ? color : (Color)DefaultTint;

        internal void Normalize()
        {
            SizeOffset = Clamp(SizeOffset, MinSize - 100f, MaxSize - 100f);
            Horizontal = Clamp(Horizontal, -100f, 100f);
            Vertical = Clamp(Vertical, -100f, 100f);
            TiltOffset = Clamp(TiltOffset, -MaxLean - DefaultTilt, MaxLean - DefaultTilt);
            TintHex = TryReadTint(TintHex, out var tint) ? ColorUtility.ToHtmlStringRGB(tint) : string.Empty;
        }

        internal static bool TryReadTint(string hex, out Color color)
        {
            hex = (hex ?? string.Empty).Trim().TrimStart('#');
            color = DefaultTint;
            return hex.Length == 6 && ColorUtility.TryParseHtmlString("#" + hex, out color);
        }

        private static float Clamp(float value, float min, float max) =>
            float.IsNaN(value) || float.IsInfinity(value) ? 0f : Mathf.Clamp(value, min, max);
    }
}
