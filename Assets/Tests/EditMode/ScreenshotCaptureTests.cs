using NUnit.Framework;
using PGRDesktop.App;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class ScreenshotCaptureTests
    {
        [Test]
        public void MakeOpaque_SetsEveryAlphaTo255AndPreservesRgb()
        {
            var texture = new Texture2D(2, 1, TextureFormat.RGBA32, false);
            try
            {
                texture.SetPixels32(new[]
                {
                    new Color32(10, 20, 30, 0),
                    new Color32(40, 50, 60, 123)
                });
                texture.Apply();

                ScreenshotCapture.MakeOpaque(texture);

                var pixels = texture.GetPixels32();
                Assert.AreEqual(new Color32(10, 20, 30, 255), pixels[0]);
                Assert.AreEqual(new Color32(40, 50, 60, 255), pixels[1]);
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }
    }
}
