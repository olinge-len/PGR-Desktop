using UnityEngine;

namespace PGRDesktop.Home
{
    /// <summary>
    /// Procedural placeholder art. Real character, scene and UI art replace this in Task 6+;
    /// everything here is generated at runtime so a clean checkout has no proprietary assets.
    /// </summary>
    public static class PlaceholderArt
    {
        private static Font uiFont;
        private static Font clockFont;
        private static Sprite backgroundSprite;
        private static Sprite gridSprite;
        private static Sprite characterSprite;
        private static Sprite panelSprite;
        private static Sprite edgeShadeSprite;
        private static Sprite frameSprite;
        private static Sprite counterFrameSprite;
        private static Sprite cutTileSprite;
        private static Sprite dockRailSprite;
        private static Sprite dockLightSprite;
        private static Sprite dockNodeSprite;
        private static Sprite cornerShadeSprite;

        public static Font UiFont
        {
            get
            {
                if (uiFont == null)
                {
                    uiFont = LoadFont("Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "SimSun");
                }

                return uiFont;
            }
        }

        public static Sprite BackgroundSprite => backgroundSprite != null
            ? backgroundSprite
            : backgroundSprite = CreateVerticalGradient(8, 256, new Color(0.13f, 0.17f, 0.22f), new Color(0.03f, 0.04f, 0.06f));

        public static Sprite GridSprite => gridSprite != null ? gridSprite : gridSprite = CreateGrid(256, 256);

        public static Sprite CharacterSprite => characterSprite != null
            ? characterSprite
            : characterSprite = CreateCharacterSilhouette(256, 512);

        public static Sprite PanelSprite => panelSprite != null ? panelSprite : panelSprite = CreateRoundedRect(64, 64, 10);

        internal static Font ClockFont => clockFont != null
            ? clockFont
            : clockFont = LoadFont("Segoe UI Light", "Segoe UI");

        internal static Sprite EdgeShadeSprite => edgeShadeSprite != null
            ? edgeShadeSprite
            : edgeShadeSprite = CreateVerticalGradient(2, 128, new Color(1f, 1f, 1f, 0f), Color.white, 2f);

        internal static Sprite FrameSprite => frameSprite != null
            ? frameSprite
            : frameSprite = CreateFrame(false);

        internal static Sprite CounterFrameSprite => counterFrameSprite != null
            ? counterFrameSprite
            : counterFrameSprite = CreateFrame(true);

        internal static Sprite CutTileSprite => cutTileSprite != null
            ? cutTileSprite
            : cutTileSprite = CreateFrame(false, solid: true);

        internal static Sprite DockRailSprite => dockRailSprite != null
            ? dockRailSprite
            : dockRailSprite = CreateDetail(512, 24, (x, y) =>
                Mathf.Clamp01(1.05f - Mathf.Abs(y * 24f - DockRailHeight(x))) * Mathf.Sin(x * Mathf.PI));

        internal static Sprite DockLightSprite => dockLightSprite != null
            ? dockLightSprite
            : dockLightSprite = CreateDetail(64, 20, (x, y) =>
            {
                var along = Mathf.Pow(Mathf.Sin(x * Mathf.PI), 2f);
                var across = Mathf.Abs(y - 0.5f);
                return along * (0.48f * Mathf.Exp(-across * across * 48f) +
                    0.52f * Mathf.Exp(-across * across * 620f));
            });

        internal static Sprite DockNodeSprite => dockNodeSprite != null
            ? dockNodeSprite
            : dockNodeSprite = CreateDetail(144, 144, (x, y) =>
                Mathf.Clamp01((0.416667f - Mathf.Abs(x - 0.5f) - Mathf.Abs(y - 0.5f)) * 144f + 0.5f));

        internal static Sprite CornerShadeSprite => cornerShadeSprite != null
            ? cornerShadeSprite
            : cornerShadeSprite = CreateDetail(128, 64, (x, y) =>
                (1f - Mathf.SmoothStep(0f, 1f, (x - 0.40f) / 0.60f)) *
                (1f - Mathf.SmoothStep(0f, 1f, (y - 0.33f) / 0.67f)));

        internal static float DockRailHeight(float t) => 4f + 60f * t * (1f - t);

        private static Sprite CreateFrame(bool mirror, bool solid = false)
        {
            const int size = 64;
            var cut = solid ? 9f : 17f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            {
                var v = (y + 0.5f) / size;
                var fill = Color.Lerp(new Color32(8, 17, 23, 250), new Color32(22, 42, 51, 244), v);
                var verticalEdge = Mathf.Min(y, size - 1 - y);
                for (var x = 0; x < size; x++)
                {
                    var u = (x + 0.5f) / size;
                    var side = mirror ? size - x - 0.5f : x + 0.5f;
                    var corner = Mathf.Min(side + size - y - 0.5f, size - side + y + 0.5f);
                    var horizontalEdge = Mathf.Min(x, size - 1 - x);
                    var edgeDistance = Mathf.Min(Mathf.Min(horizontalEdge, verticalEdge), (corner - cut) * 0.7071f);
                    var edge = Color.Lerp(new Color32(50, 76, 86, 238), new Color32(123, 195, 207, 247),
                        Mathf.Pow(v, 3f) * (1f - u * 0.78f));
                    var color = solid ? Color.white : Color.Lerp(edge, fill, Mathf.Clamp01(edgeDistance));
                    color.a *= Mathf.Clamp01(edgeDistance + 1f);
                    pixels[x + y * size] = color;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, Vector4.one * (cut + 2f));
        }

        private static Sprite CreateDetail(int width, int height, System.Func<float, float, float> sampleAlpha)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var alpha = sampleAlpha((x + 0.5f) / width, (y + 0.5f) / height);
                    pixels[x + y * width] = new Color32(255, 255, 255, (byte)(255f * alpha));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
        }

        private static Font LoadFont(params string[] candidates)
        {
            try
            {
                var font = Font.CreateDynamicFontFromOSFont(candidates, 32);
                if (font != null)
                {
                    return font;
                }
            }
            catch
            {
                // Fall through to the built-in font.
            }

            var builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtin == null)
            {
                builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            return builtin;
        }

        private static Sprite CreateVerticalGradient(int width, int height, Color top, Color bottom, float falloff = 1f)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            {
                var t = (float)y / (height - 1);
                var color = Color.Lerp(top, bottom, Mathf.Pow(1f - t, falloff));
                for (var x = 0; x < width; x++)
                {
                    pixels[y * width + x] = color;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateGrid(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[width * height];
            var lineColor = new Color(0.55f, 0.7f, 0.8f, 0.10f);
            var clear = new Color(0f, 0f, 0f, 0f);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var onLine = x % 64 == 0 || y % 64 == 0;
                    pixels[y * width + x] = onLine ? lineColor : clear;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static Sprite CreateCharacterSilhouette(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[width * height];
            var clear = new Color(0f, 0f, 0f, 0f);
            var body = new Color(0.62f, 0.67f, 0.74f, 0.85f);
            var trim = new Color(0.85f, 0.25f, 0.24f, 0.95f);

            var headCenter = new Vector2(width * 0.5f, height * 0.885f);
            var headRadius = width * 0.135f;
            var shoulderY = height * 0.80f;
            var chestTrimTop = height * 0.795f;
            var chestTrimBottom = height * 0.705f;
            var waistY = height * 0.55f;
            var hipY = height * 0.50f;
            var legBottom = height * 0.06f;

            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var point = new Vector2(x, y);
                    var color = clear;
                    var centerX = width * 0.5f;

                    if ((point - headCenter).magnitude <= headRadius)
                    {
                        color = body;
                    }
                    else if (y <= shoulderY && y >= hipY)
                    {
                        // Torso: wider at the shoulders, tapering to the waist.
                        var t = (shoulderY - y) / Mathf.Max(1f, shoulderY - waistY);
                        var halfWidth = t <= 1f
                            ? Mathf.Lerp(width * 0.31f, width * 0.19f, t)
                            : Mathf.Lerp(width * 0.19f, width * 0.22f, (y - waistY) / Mathf.Max(1f, waistY - hipY));
                        if (Mathf.Abs(x - centerX) <= halfWidth)
                        {
                            color = y <= chestTrimTop && y >= chestTrimBottom ? trim : body;
                        }
                    }
                    else if (y < hipY && y > legBottom)
                    {
                        var t = (hipY - y) / Mathf.Max(1f, hipY - legBottom);
                        var legHalfWidth = Mathf.Lerp(width * 0.115f, width * 0.065f, t);
                        var leftLeg = Mathf.Abs(x - centerX + width * 0.11f) <= legHalfWidth;
                        var rightLeg = Mathf.Abs(x - centerX - width * 0.11f) <= legHalfWidth;
                        if (leftLeg || rightLeg)
                        {
                            color = body;
                        }
                    }

                    if (y > shoulderY && y <= headCenter.y - headRadius && Mathf.Abs(x - centerX) <= width * 0.055f)
                    {
                        // Neck so the head never looks detached from the torso.
                        color = body;
                    }

                    pixels[y * width + x] = color;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static Sprite CreateRoundedRect(int width, int height, int radius,
            Color? top = null, Color? bottom = null, Color? edge = null)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            {
                var surface = Color.Lerp(bottom ?? Color.white, top ?? Color.white, (float)y / (height - 1));
                for (var x = 0; x < width; x++)
                {
                    var dx = Mathf.Max(radius - x, x - (width - 1 - radius), 0);
                    var dy = Mathf.Max(radius - y, y - (height - 1 - radius), 0);
                    var distanceInside = radius - Mathf.Sqrt(dx * dx + dy * dy);
                    var color = edge.HasValue ? Color.Lerp(edge.Value, surface, Mathf.Clamp01(distanceInside)) : surface;
                    color.a *= Mathf.Clamp01(distanceInside + 0.5f);
                    pixels[y * width + x] = color;
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            var border = new Vector4(radius + 1f, radius + 1f, radius + 1f, radius + 1f);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, border);
        }
    }
}
