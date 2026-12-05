using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Editor
{
    internal sealed class ShopArtImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith("Assets/Content/Private/Shop/Resources/Shop/", System.StringComparison.Ordinal))
                return;

            var texture = (TextureImporter)assetImporter;
            texture.npotScale = TextureImporterNPOTScale.None;
            texture.alphaIsTransparency = true;
            texture.mipmapEnabled = false;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
