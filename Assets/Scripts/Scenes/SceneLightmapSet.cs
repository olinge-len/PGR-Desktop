using UnityEngine;

namespace PGRDesktop.Scenes
{
    /// <summary>
    /// Stores one set of baked lightmaps for an environment and binds them to the custom environment
    /// shader through per-renderer property blocks when the environment is switched in.
    /// </summary>
    public sealed class SceneLightmapSet : MonoBehaviour
    {
        public Texture2D[] LightmapColors = new Texture2D[0];
        public Renderer[] Renderers = new Renderer[0];
        public int[] LightmapIndices = new int[0];
        public Vector4[] LightmapOffsets = new Vector4[0];
        public bool UseShadowMask;

        public void Apply()
        {
            if (LightmapColors.Length == 0 || Renderers.Length == 0)
            {
                return;
            }

            var blocks = new MaterialPropertyBlock[Renderers.Length];
            for (var i = 0; i < Renderers.Length; i++)
            {
                var renderer = Renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                var index = i < LightmapIndices.Length ? LightmapIndices[i] : 0;
                if (index < 0 || index >= LightmapColors.Length)
                {
                    continue;
                }

                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetTexture("_LightMap", LightmapColors[index]);
                block.SetVector("_LightMapST", i < LightmapOffsets.Length ? LightmapOffsets[i] : new Vector4(1f, 1f, 0f, 0f));
                renderer.SetPropertyBlock(block);
                blocks[i] = block;
                renderer.lightmapIndex = -1;
            }
        }

        public void Clear()
        {
            foreach (var renderer in Renderers)
            {
                if (renderer != null)
                {
                    renderer.SetPropertyBlock(null);
                    renderer.lightmapIndex = -1;
                }
            }
        }
    }
}
