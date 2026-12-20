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
        public bool BakedShadowsOnly;
        public Texture2D[] ShadowMasks = new Texture2D[0];
        public Cubemap EnvironmentReflection;
        public Color FogTint, HeightFogTint;
        public Vector4 FogRange, HeightFogRange;

        public void Apply()
        {
            if (LightmapColors.Length == 0 || Renderers.Length == 0)
            {
                return;
            }

            var block = new MaterialPropertyBlock();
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

                renderer.GetPropertyBlock(block);
                block.SetTexture("_LightMap", LightmapColors[index]);
                block.SetVector("_LightMapST", i < LightmapOffsets.Length ? LightmapOffsets[i] : new Vector4(1f, 1f, 0f, 0f));
                var hasMask = UseShadowMask && index < ShadowMasks.Length && ShadowMasks[index] != null;
                block.SetFloat("_UseShadowMask", hasMask ? 1f : 0f);
                // Stable baked visibility for mapped set pieces; the animated
                // desktop shadow atlas need not multiply the same occlusion again.
                block.SetFloat("_BakedShadowsOnly", hasMask && BakedShadowsOnly ? 1f : 0f);
                if (hasMask)
                {
                    block.SetTexture("_ShadowMask", ShadowMasks[index]);
                }
                if (EnvironmentReflection != null)
                {
                    block.SetTexture("_EnvironmentCube", EnvironmentReflection);
                    block.SetColor("_HazeTint", FogTint);
                    block.SetVector("_HazeRange", FogRange);
                    block.SetColor("_HeightHazeTint", HeightFogTint);
                    block.SetVector("_HeightHaze", HeightFogRange);
                }
                renderer.SetPropertyBlock(block);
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
