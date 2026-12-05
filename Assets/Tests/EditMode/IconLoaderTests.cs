using System.IO;
using NUnit.Framework;
using PGRDesktop.Home;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class IconLoaderTests
    {
        private string directory;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "pgr-icon-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            IconLoader.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            IconLoader.Clear();
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }

        private string WritePng(string name)
        {
            var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            var pixels = new Color[64];
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Color.red;
            }

            texture.SetPixels(pixels);
            texture.Apply();
            var path = Path.Combine(directory, name);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            return path;
        }

        [Test]
        public void Load_ValidPng_ReturnsSprite()
        {
            var path = WritePng("icon.png");

            var sprite = IconLoader.Load(path);

            Assert.IsNotNull(sprite);
            Assert.AreEqual(8, sprite.texture.width);
        }

        [Test]
        public void Load_MissingFile_ReturnsNull()
        {
            Assert.IsNull(IconLoader.Load(Path.Combine(directory, "missing.png")));
        }

        [Test]
        public void Load_UnsupportedExtension_ReturnsNull()
        {
            var path = Path.Combine(directory, "icon.txt");
            File.WriteAllText(path, "not an image");

            Assert.IsNull(IconLoader.Load(path));
            Assert.IsFalse(IconLoader.IsSupportedExtension(path));
        }

        [Test]
        public void Load_SamePathTwice_UsesCache()
        {
            var path = WritePng("icon.png");

            var first = IconLoader.Load(path);
            var second = IconLoader.Load(path);

            Assert.AreSame(first, second);
        }

        [Test]
        public void SetIcon_ReplacesIconChildSprite()
        {
            var buttonObject = new GameObject("Shortcut", typeof(RectTransform));
            var iconObject = new GameObject("Icon", typeof(RectTransform));
            iconObject.transform.SetParent(buttonObject.transform, false);
            var iconImage = iconObject.AddComponent<UnityEngine.UI.Image>();
            var button = buttonObject.AddComponent<ShortcutButton>();
            button.Initialize("shop", "采购", null);
            var sprite = IconLoader.Load(WritePng("icon.png"));

            button.SetIcon(sprite);

            Assert.AreSame(sprite, iconImage.sprite);
            Object.DestroyImmediate(buttonObject);
        }
    }
}
