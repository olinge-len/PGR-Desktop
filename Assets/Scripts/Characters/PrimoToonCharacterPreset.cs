using UnityEngine;

namespace PGRDesktop.Characters
{
    [CreateAssetMenu(menuName = "PGR Desktop/PrimoToon Character Preset", fileName = "PrimoToonCharacterPreset")]
    public sealed class PrimoToonCharacterPreset : ScriptableObject
    {
        [Range(0f, 2f)] public float FaceLightArea = 0.60f;
        [Range(0f, 2f)] public float HairLightArea = 0.48f;
        [Range(0f, 2f)] public float ClothLightArea = 0.51f;
        public Color FaceShadow = new Color(0.88f, 0.78f, 0.80f);
        public Color FaceTint = new Color(0.93f, 0.97f, 1f);
        [Range(0f, 1f)] public float FaceRampStrength = 0.22f;
        public Color HairShadow = new Color(0.54f, 0.55f, 0.60f);
        public Color ClothShadow = new Color(0.69f, 0.72f, 0.78f);
        [Range(0f, 0.4f)] public float ClothShadowWidth = 0.12f;
        [Range(0f, 0.1f)] public float OutlineWidth = 0.0065f;
        [Range(0f, 1f)] public float HairOutlineScale = 0.55f;
        public Color HairOutlineColor = new Color(0.12f, 0.10f, 0.12f);
        public Color ClothOutlineColor = new Color(0.11f, 0.12f, 0.14f);
        [Range(0f, 1f)] public float BumpScale = 0.75f;
        [Range(0f, 1f)] public float EnvironmentLightingStrength = 1f;
        [Range(0f, 1f)] public float HairAlphaCutoff = 0.5f;
        [Range(0.01f, 1f)] public float HairShadowWidth = 0.09f;
        [Range(0f, 1f)] public float HairHETStrength = 0.35f;
    }
}
