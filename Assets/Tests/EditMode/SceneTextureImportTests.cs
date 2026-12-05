using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class SceneTextureImportTests
    {
        [Test]
        public void HangarAlbedo_UsesLinearSamplingToAvoidDoubleDarkening()
        {
            const string path = "Assets/Content/Private/Scenes/Hangar/uism02iC.png";
            if (!File.Exists(path))
            {
                Assert.Ignore("private hangar content is not imported in this checkout.");
            }

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(importer, "The authored ceiling albedo must have a texture importer.");
            Assert.IsFalse(importer.sRGBTexture,
                "The extracted hangar albedo is already display-referred; decoding it as sRGB before multiplying the lightmap crushes dark panels to black.");
        }

        [TestCase("uism02fN.png")]
        [TestCase("uism02mN.png")]
        public void HangarFloorNormal_PreservesPackedTangentX(string filename)
        {
            var path = "Assets/Content/Private/Scenes/Hangar/" + filename;
            if (!File.Exists(path))
            {
                Assert.Ignore("private hangar content is not imported in this checkout.");
            }

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(importer);
            Assert.AreEqual(TextureImporterType.NormalMap, importer.textureType);
            Assert.AreEqual(TextureImporterSwizzle.A, importer.swizzleR);
            Assert.AreEqual(TextureImporterSwizzle.One, importer.swizzleA);
        }

        [Test]
        public void HolidayAlbedo_KeepsSrgbSampling()
        {
            const string path = "Assets/Content/Private/Scenes/Holiday/S01301_01C.png";
            if (!File.Exists(path))
            {
                Assert.Ignore("private holiday content is not imported in this checkout.");
            }

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            Assert.IsNotNull(importer, "The holiday albedo must have a texture importer.");
            Assert.IsTrue(importer.sRGBTexture,
                "The hangar-specific linear sampling workaround must not overexpose the outdoor scenes.");
        }
    }
}
