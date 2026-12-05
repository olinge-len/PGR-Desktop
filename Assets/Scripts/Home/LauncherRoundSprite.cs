using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Home
{
    internal static class LauncherRoundSprite
    {
        private static readonly Dictionary<(int radius, bool outline), Sprite> Sprites =
            new Dictionary<(int, bool), Sprite>();

        public static Sprite Get(float radius, bool outline = false)
        {
            var rounded = Mathf.CeilToInt(radius);
            var key = (rounded, outline);
            if (Sprites.TryGetValue(key, out var sprite))
            {
                return sprite;
            }

            var border = rounded + 1;
            var size = border * 2 + 1;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var edge = Vector2.Max(Vector2.zero,
                        new Vector2(Mathf.Abs(x - border), Mathf.Abs(y - border)) - Vector2.one * 1.5f);
                    var distance = edge.magnitude - rounded;
                    var outer = Mathf.Clamp01(0.5f - distance);
                    var inner = outline ? Mathf.Clamp01(-0.6f - distance) : 0f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt((outer - inner) * 255f));
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f,
                0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            Sprites.Add(key, sprite);
            return sprite;
        }
    }
}

