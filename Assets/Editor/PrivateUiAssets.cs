using System.IO;
using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Editor
{
    /// <summary>
    /// Applies sprite import settings to the locally extracted (and git ignored) home UI art under
    /// <see cref="Folder"/>. Runs from <see cref="ProjectBootstrap"/> so a rebuild never imports the
    /// art with default texture settings.
    /// </summary>
    public static class PrivateUiAssets
    {
        public const string Folder = "Assets/Content/Private/UI/Resources/HomeUI";

        private static readonly string[] SlicedSprites =
        {
            "plate_white", "plate_black", "plate_blue", "plate_gray",
            "frame_active", "tip_bar", "exp_bar", "exp_bg", "line", "bg_shadow"
        };

        [MenuItem("PGR Desktop/2. Configure Private UI Sprites")]
        public static void Configure()
        {
            if (!Directory.Exists(Folder))
            {
                Debug.Log("[PGRDesktop] no private UI art found (this checkout uses the placeholder fallback).");
                return;
            }

            var configured = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                var name = Path.GetFileNameWithoutExtension(path);
                var sliced = System.Array.IndexOf(SlicedSprites, name) >= 0;

                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 100f;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 2048;

                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteBorder = sliced ? new Vector4(18f, 18f, 18f, 18f) : Vector4.zero;
                importer.SetTextureSettings(settings);

                importer.SaveAndReimport();
                configured++;
            }

            Debug.Log($"[PGRDesktop] configured {configured} private UI sprites in {Folder}");
        }
    }
}
