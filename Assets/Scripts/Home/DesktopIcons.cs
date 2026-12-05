using System.Collections.Generic;
using UnityEngine;

namespace PGRDesktop.Home
{
    internal static class DesktopIcons
    {
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, int[][]> Paths = new Dictionary<string, int[][]>
        {
            { "brand", new[] { new[] { 2, 17, 9, 5, 13, 5, 6, 17, 2, 17 }, new[] { 10, 19, 17, 7, 22, 7, 15, 19, 10, 19 } } },
            { "person", new[] { new[] { 12, 3, 15, 4, 16, 7, 15, 10, 12, 11, 9, 10, 8, 7, 9, 4, 12, 3 }, new[] { 4, 21, 4, 18, 6, 16, 9, 15, 15, 15, 18, 16, 20, 18, 20, 21 } } },
            { "scene", new[] { new[] { 3, 4, 21, 4, 21, 20, 3, 20, 3, 4 }, new[] { 3, 17, 9, 11, 16, 18, 18, 15, 21, 18 }, new[] { 16, 8, 17, 8 } } },
            { "settings", new[] { new[] { 10, 3, 14, 3, 15, 6, 18, 6, 21, 10, 19, 12, 21, 14, 18, 18, 15, 18, 14, 21, 10, 21, 9, 18, 6, 18, 3, 14, 5, 12, 3, 10, 6, 6, 9, 6, 10, 3 }, new[] { 12, 9, 15, 10, 15, 14, 12, 15, 9, 14, 9, 10, 12, 9 } } },
            { "folder", new[] { new[] { 3, 6, 9, 6, 11, 8, 21, 8, 21, 19, 3, 19, 3, 6 }, new[] { 3, 10, 20, 10 } } },
            { "bag", new[] { new[] { 5, 8, 19, 8, 21, 21, 3, 21, 5, 8 }, new[] { 9, 10, 9, 5, 11, 3, 13, 3, 15, 5, 15, 10 } } },
            { "gift", new[] { new[] { 4, 11, 20, 11, 20, 21, 4, 21, 4, 11 }, new[] { 3, 7, 21, 7, 21, 11, 3, 11, 3, 7 }, new[] { 12, 21, 12, 7, 8, 7, 6, 5, 7, 3, 9, 3, 12, 7, 15, 3, 17, 3, 18, 5, 16, 7 } } },
            { "card", new[] { new[] { 3, 6, 21, 6, 21, 18, 3, 18, 3, 6 }, new[] { 3, 10, 21, 10 }, new[] { 6, 14, 10, 14 } } },
            { "document", new[] { new[] { 6, 3, 14, 3, 19, 8, 19, 21, 6, 21, 6, 3 }, new[] { 14, 3, 14, 8, 19, 8 }, new[] { 9, 12, 16, 12 }, new[] { 9, 16, 16, 16 } } },
            { "activity", new[] { new[] { 3, 5, 21, 5, 21, 19, 3, 19, 3, 5 }, new[] { 5, 13, 8, 13, 10, 9, 13, 16, 15, 11, 19, 11 } } },
            { "launch", new[] { new[] { 11, 5, 4, 5, 4, 20, 19, 20, 19, 13 }, new[] { 14, 4, 20, 4, 20, 10 }, new[] { 20, 4, 10, 14 } } },
            { "grid", new[] { new[] { 4, 4, 10, 4, 10, 10, 4, 10, 4, 4 }, new[] { 14, 4, 20, 4, 20, 10, 14, 10, 14, 4 }, new[] { 4, 14, 10, 14, 10, 20, 4, 20, 4, 14 }, new[] { 14, 14, 20, 14, 20, 20, 14, 20, 14, 14 } } },
            { "search", new[] { new[] { 10, 4, 14, 5, 17, 8, 17, 12, 15, 15, 11, 17, 7, 16, 4, 13, 4, 9, 6, 6, 10, 4 }, new[] { 15, 15, 21, 21 } } },
            { "wifi", new[] { new[] { 2, 8, 6, 5, 12, 4, 18, 5, 22, 8 }, new[] { 5, 12, 8, 10, 12, 9, 16, 10, 19, 12 }, new[] { 8, 16, 12, 14, 16, 16 }, new[] { 11, 20, 13, 20 } } },
            { "bluetooth", new[] { new[] { 6, 6, 17, 17, 12, 21, 12, 3, 17, 7, 6, 18 } } },
            { "clock", new[] { new[] { 12, 3, 18, 5, 21, 12, 18, 19, 12, 21, 6, 19, 3, 12, 6, 5, 12, 3 }, new[] { 12, 7, 12, 12, 16, 14 } } },
            { "screenclip", new[] { new[] { 3, 8, 3, 3, 8, 3 }, new[] { 16, 3, 21, 3, 21, 8 }, new[] { 21, 16, 21, 21, 16, 21 }, new[] { 8, 21, 3, 21, 3, 16 }, new[] { 8, 8, 16, 8, 16, 16, 8, 16, 8, 8 } } },
            { "speaker", new[] { new[] { 3, 9, 7, 9, 12, 5, 12, 19, 7, 15, 3, 15, 3, 9 }, new[] { 15, 9, 17, 12, 15, 15 }, new[] { 18, 6, 21, 9, 22, 12, 21, 15, 18, 18 } } },
            { "sun", new[] { new[] { 12, 7, 16, 9, 17, 12, 15, 16, 12, 17, 8, 15, 7, 12, 9, 8, 12, 7 }, new[] { 12, 2, 12, 4 }, new[] { 12, 20, 12, 22 }, new[] { 2, 12, 4, 12 }, new[] { 20, 12, 22, 12 }, new[] { 4, 4, 6, 6 }, new[] { 18, 18, 20, 20 }, new[] { 4, 20, 6, 18 }, new[] { 18, 6, 20, 4 } } },
            { "display", new[] { new[] { 3, 4, 21, 4, 21, 17, 3, 17, 3, 4 }, new[] { 12, 17, 12, 21 }, new[] { 8, 21, 16, 21 } } },
            { "moon", new[] { new[] { 13, 3, 8, 4, 4, 8, 3, 13, 5, 18, 10, 21, 16, 20, 20, 17, 21, 13, 17, 14, 13, 12, 11, 8, 13, 3 } } },
            { "battery", new[] { new[] { 3, 7, 19, 7, 19, 17, 3, 17, 3, 7 }, new[] { 21, 10, 21, 14 }, new[] { 12, 9, 10, 12, 13, 12, 11, 15 } } },
            { "bell", new[] { new[] { 4, 17, 7, 14, 7, 8, 9, 5, 12, 4, 15, 5, 17, 8, 17, 14, 20, 17, 4, 17 }, new[] { 10, 20, 12, 21, 14, 20 } } },
            { "storage", new[] { new[] { 5, 5, 19, 5, 21, 13, 21, 19, 3, 19, 3, 13, 5, 5 }, new[] { 3, 13, 21, 13 }, new[] { 16, 16, 18, 16 } } },
            { "keyboard", new[] { new[] { 3, 6, 21, 6, 21, 18, 3, 18, 3, 6 }, new[] { 6, 10, 7, 10 }, new[] { 11, 10, 12, 10 }, new[] { 16, 10, 18, 10 }, new[] { 7, 14, 17, 14 } } },
            { "network", new[] { new[] { 3, 4, 13, 4, 13, 11, 3, 11, 3, 4 }, new[] { 8, 11, 8, 17, 12, 17 }, new[] { 12, 14, 21, 14, 21, 21, 12, 21, 12, 14 } } },
            { "windows", new[] { new[] { 3, 4, 16, 4, 16, 8 }, new[] { 3, 4, 3, 15, 8, 15 }, new[] { 8, 8, 21, 8, 21, 20, 8, 20, 8, 8 } } },
            { "pin", new[] { new[] { 12, 3, 20, 11, 17, 12, 15, 14, 14, 18, 6, 10, 10, 9, 12, 7, 12, 3 }, new[] { 10, 14, 4, 20 } } },
            { "diamond", new[] { new[] { 12, 2, 22, 12, 12, 22, 2, 12, 12, 2 } } },
            { "edit", new[] { new[] { 4, 20, 5, 15, 16, 4, 20, 8, 9, 19, 4, 20 }, new[] { 13, 7, 17, 11 } } },
            { "up", new[] { new[] { 6, 15, 12, 9, 18, 15 } } },
            { "down", new[] { new[] { 6, 9, 12, 15, 18, 9 } } },
            { "right", new[] { new[] { 9, 6, 15, 12, 9, 18 } } },
            { "left", new[] { new[] { 15, 6, 9, 12, 15, 18 } } },
            { "check", new[] { new[] { 5, 12, 10, 17, 19, 7 } } },
            { "close", new[] { new[] { 6, 6, 18, 18 }, new[] { 18, 6, 6, 18 } } }
        };

        public static Sprite Get(string name)
        {
            if (Sprites.TryGetValue(name, out var sprite))
            {
                return sprite;
            }

            const int scale = 6;
            const int size = 24 * scale;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            var radius = (name == "diamond" ? 0.25f : 0.88f) * scale;
            var padding = Mathf.CeilToInt(radius + 1f);
            foreach (var path in Paths[name])
            {
                for (var i = 2; i < path.Length; i += 2)
                {
                    var a = new Vector2(path[i - 2] * scale, size - path[i - 1] * scale);
                    var b = new Vector2(path[i] * scale, size - path[i + 1] * scale);
                    var line = b - a;
                    for (var y = Mathf.Max(0, (int)Mathf.Min(a.y, b.y) - padding); y < Mathf.Min(size, Mathf.Max(a.y, b.y) + padding); y++)
                    {
                        for (var x = Mathf.Max(0, (int)Mathf.Min(a.x, b.x) - padding); x < Mathf.Min(size, Mathf.Max(a.x, b.x) + padding); x++)
                        {
                            var offset = new Vector2(x + 0.5f, y + 0.5f) - a;
                            var closest = line * Mathf.Clamp01(Vector2.Dot(offset, line) / line.sqrMagnitude);
                            var alpha = (byte)(255 * Mathf.Clamp01(radius + 0.5f - (offset - closest).magnitude));
                            var index = y * size + x;
                            if (alpha > pixels[index].a)
                            {
                                pixels[index] = new Color32(255, 255, 255, alpha);
                            }
                        }
                    }
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            Sprites.Add(name, sprite);
            return sprite;
        }
    }
}
