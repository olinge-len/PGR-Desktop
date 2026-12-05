using System;
using UnityEngine;

namespace PGRDesktop.Scenes
{
    [Serializable]
    public sealed class LobbyCharacterLighting
    {
        public bool FixedDirection;
        public float Yaw;
        public float Pitch = 30f;
        public Color KeyColor = Color.white;
        public float KeyIntensity = 1f;
        public Color Ambient = Color.white;
        public Color ClothLit = Color.white;
        public Color ClothShadow = Color.white;
        public Color SkinLit = Color.white;
        public Color SkinShadow = Color.white;
        public float SpecularIntensity = 1f;

        private static readonly int LitTint = Shader.PropertyToID("_PGRSceneLitTint");
        private static readonly int ShadowTint = Shader.PropertyToID("_PGRSceneShadowTint");
        private static readonly int GradeTexture = Shader.PropertyToID("_PGRSceneLut");
        private static readonly int Grade = Shader.PropertyToID("_PGRSceneGrade");
        private static readonly int Specular = Shader.PropertyToID("_PGRSceneSpecular");

        // UiMain3d uses custom GI preset 0. These values are the reference for the
        // existing hand-tuned PrimoToon materials, whose ramps already include hangar shading.
        public static LobbyCharacterLighting Hangar => new LobbyCharacterLighting
        {
            FixedDirection = true,
            Yaw = 173.1f,
            KeyColor = new Color(0.941176f, 1f, 0.990264f),
            KeyIntensity = 1.2f,
            Ambient = new Color(0.807843f, 0.862745f, 0.874510f),
            ClothLit = new Color(0.921569f, 0.921569f, 0.921569f),
            ClothShadow = new Color(0.741176f, 0.772549f, 0.780392f),
            SkinLit = new Color(0.874510f, 0.874510f, 0.874510f),
            SkinShadow = new Color(0.835294f, 0.835294f, 0.835294f),
            SpecularIntensity = 1.5f
        };

        public static LobbyCharacterLighting Homeland => new LobbyCharacterLighting
        {
            KeyIntensity = 0.9f,
            Ambient = new Color(0.910377f, 0.966806f, 1f),
            ClothLit = new Color(0.792157f, 0.858824f, 0.898039f)
        };

        internal void Apply(Light key, Transform character, Camera near)
        {
            if (key != null)
            {
                var yaw = FixedDirection || near == null ? Yaw : near.transform.eulerAngles.y;
                key.transform.rotation = Quaternion.Euler(Pitch, yaw, 0f);
                key.color = KeyColor;
                key.intensity = KeyIntensity;
                key.renderMode = LightRenderMode.ForcePixel;
            }

            if (character == null)
            {
                return;
            }

            var reference = Hangar;
            var ambient = Color.LerpUnclamped(Color.white, Ratio(Ambient, reference.Ambient), 0.35f);
            var clothLit = ambient * Color.LerpUnclamped(Color.white, Ratio(ClothLit, reference.ClothLit), 0.65f);
            var clothShadow = ambient * Color.LerpUnclamped(Color.white, Ratio(ClothShadow, reference.ClothShadow), 0.40f);
            var skinLit = ambient * Color.LerpUnclamped(Color.white, Ratio(SkinLit, reference.SkinLit), 0.28f);
            var skinShadow = ambient * Color.LerpUnclamped(Color.white, Ratio(SkinShadow, reference.SkinShadow), 0.25f);
            var lut = Resources.Load<Texture2D>("PGRLobby/Beauty5");
            var block = new MaterialPropertyBlock();
            foreach (var renderer in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.sharedMaterial == null || !renderer.sharedMaterial.HasProperty(LitTint))
                {
                    continue;
                }

                var skin = renderer.name.EndsWith("Face", StringComparison.Ordinal) ||
                           renderer.name.EndsWith("Body", StringComparison.Ordinal);
                var cloth = renderer.name.EndsWith("Upper", StringComparison.Ordinal) ||
                            renderer.name.EndsWith("Down", StringComparison.Ordinal) ||
                            renderer.name == "R6LuxiyaMd019271Cloth" ||
                            renderer.name.StartsWith("R6LuxiyaMd019271Alpha", StringComparison.Ordinal);
                renderer.GetPropertyBlock(block);
                block.SetVector(LitTint, skin ? skinLit : cloth ? clothLit : ambient);
                block.SetVector(ShadowTint, skin ? skinShadow : cloth ? clothShadow : ambient);
                block.SetFloat(Specular, SpecularIntensity / reference.SpecularIntensity);
                if (lut != null)
                {
                    block.SetTexture(GradeTexture, lut);
                    // Match the source reference highlights with the current toon material exposure.
                    block.SetVector(Grade, new Vector4(0.76f, 0.71f, 0.71f, 0.5f));
                }
                renderer.SetPropertyBlock(block);
            }
        }

        private static Color Ratio(Color current, Color reference) =>
            new Color(current.r / reference.r, current.g / reference.g, current.b / reference.b);
    }
}
