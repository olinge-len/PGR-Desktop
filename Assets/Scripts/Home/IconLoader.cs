using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PGRDesktop.Home
{
    /// <summary>
    /// Loads a user chosen PNG/JPG icon into a runtime sprite. Files live outside the project (the
    /// user picks them from Explorer), so they are read at runtime and cached by path.
    /// </summary>
    public static class IconLoader
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        public static bool IsSupportedExtension(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var extension = Path.GetExtension(path).ToLowerInvariant();
            return extension == ".png" || extension == ".jpg" || extension == ".jpeg";
        }

        public static Sprite Load(string path)
        {
            if (!IsSupportedExtension(path) || !File.Exists(path))
            {
                return null;
            }

            if (Cache.TryGetValue(path, out var cached))
            {
                return cached;
            }

            try
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(File.ReadAllBytes(path)))
                {
                    UnityEngine.Object.Destroy(texture);
                    return null;
                }

                texture.wrapMode = TextureWrapMode.Clamp;
                var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
                sprite.name = Path.GetFileNameWithoutExtension(path);
                Cache[path] = sprite;
                return sprite;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] could not load icon " + Path.GetFileName(path) + ": " + exception.Message);
                return null;
            }
        }

        public static void Clear()
        {
            Cache.Clear();
        }
    }
}
