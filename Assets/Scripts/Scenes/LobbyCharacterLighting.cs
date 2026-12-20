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
        public float MaterialAmbientGain = 1f;
        [Range(0f, 1f)] public float WeddingFabricDaylight;
        public Color ReflectedLight = Color.white;
        public Color ReflectedShadow = Color.white;
        public Vector4 GradeMix = new Vector4(0.76f, 0.71f, 0.71f, 0.5f);

        private static readonly int LitTint = Shader.PropertyToID("_PGRSceneLitTint");
        private static readonly int ShadowTint = Shader.PropertyToID("_PGRSceneShadowTint");
        private static readonly int GradeTexture = Shader.PropertyToID("_PGRSceneLut");
        private static readonly int Grade = Shader.PropertyToID("_PGRSceneGrade");
        private static readonly int Specular = Shader.PropertyToID("_PGRSceneSpecular");
        private static readonly int AmbientGain = Shader.PropertyToID("_PGRSceneAmbientGain");
        private static readonly int FabricDaylight = Shader.PropertyToID("_PGRWeddingFabricDaylight");
        private static readonly int ReflectionTint = Shader.PropertyToID("_PGRSceneReflectionTint");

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

        internal void Apply(Light key, Transform character, Camera near, string sceneId = null, bool night = false)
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

                var livJimeng = renderer.name.StartsWith("R5LifuMd010011", StringComparison.Ordinal) ||
                               renderer.name.StartsWith("R5LifuMd010031", StringComparison.Ordinal);
                var pureSkin = renderer.name.EndsWith("Face", StringComparison.Ordinal) ||
                               renderer.name.EndsWith("FaceEX", StringComparison.Ordinal) ||
                               renderer.name.EndsWith("Body", StringComparison.Ordinal);
                var skin = pureSkin || (livJimeng && renderer.name.EndsWith("Body01", StringComparison.Ordinal));
                var yaoxian = renderer.name.StartsWith("R5SailinnaMd019011", StringComparison.Ordinal);
                const string swimPrefix = "R5SailinnaMd019271";
                var swim = renderer.name.StartsWith(swimPrefix, StringComparison.Ordinal);
                var swimPart = swim ? renderer.name.Substring(swimPrefix.Length) : string.Empty;
                var nimianCloth = renderer.name.StartsWith("R7LuxiyaMd0100", StringComparison.Ordinal) &&
                                  (renderer.name.Contains("Upper") || renderer.name.Contains("Down") ||
                                   renderer.name.Contains("Alpha"));
                var cloth = renderer.name.EndsWith("Upper", StringComparison.Ordinal) ||
                            renderer.name.EndsWith("Down", StringComparison.Ordinal) ||
                            nimianCloth ||
                            renderer.name == "R6LuxiyaMd019271Cloth" ||
                            (yaoxian &&
                             (renderer.name.Substring("R5SailinnaMd019011".Length) is "Upper01" or "Upper02" or "Down01" or "Down02" or "Alpha")) ||
                            (swim && (swimPart.StartsWith("Alpha", StringComparison.Ordinal) ||
                                      swimPart.StartsWith("Upper", StringComparison.Ordinal) ||
                                      swimPart.StartsWith("Down", StringComparison.Ordinal))) ||
                            renderer.name.StartsWith("R6LuxiyaMd019271Alpha", StringComparison.Ordinal) ||
                            renderer.name.StartsWith("R6LuxiyaMd019371Alpha", StringComparison.Ordinal) ||
                            (livJimeng && (renderer.name.Contains("Alpha", StringComparison.Ordinal) ||
                                           renderer.name.EndsWith("Upper", StringComparison.Ordinal) ||
                                           renderer.name.EndsWith("Down", StringComparison.Ordinal)));
                renderer.GetPropertyBlock(block);
                var hair = renderer.name.IndexOf("Hair", StringComparison.Ordinal) >= 0;
                var lit = (skin ? skinLit : cloth ? clothLit : ambient) *
                    Color.Lerp(Color.white, ReflectedLight, skin ? 0.44f : 1f);
                var dark = (skin ? skinShadow : cloth ? clothShadow : ambient) *
                    Color.Lerp(Color.white, ReflectedShadow, skin ? 0.46f : 1f);
                if (yaoxian && !skin)
                {
                    var bounce = YaoxianBounce(sceneId, night);
                    lit *= Color.LerpUnclamped(Color.white, bounce.Lit, hair ? 0.76f : 1f);
                    dark *= Color.LerpUnclamped(Color.white, bounce.Shadow, hair ? 0.83f : 1f);
                    if (renderer.sharedMaterial.HasProperty(ReflectionTint))
                        block.SetVector(ReflectionTint, bounce.Reflection);
                }
                if ((swim || nimianCloth) && renderer.sharedMaterial.HasProperty(ReflectionTint))
                    block.SetVector(ReflectionTint, ambient * ReflectedLight);
                block.SetVector(LitTint, lit);
                block.SetVector(ShadowTint, dark);
                block.SetFloat(AmbientGain, Mathf.Lerp(1f, MaterialAmbientGain, skin ? 0.28f : hair ? 0.50f : 1f));
                if (renderer.sharedMaterial.HasProperty(FabricDaylight))
                {
                    // Restrict this response to Dawn Oath's dress and veils. Write
                    // zero for other presets so a scene switch also clears it.
                    var dawnFabric = renderer.name.StartsWith("R6LuxiyaMd019371Alpha", StringComparison.Ordinal) ||
                                     renderer.name is "R6LuxiyaMd019371Upper" or "R6LuxiyaMd019371Down";
                    block.SetFloat(FabricDaylight, dawnFabric ? WeddingFabricDaylight : 0f);
                }
                block.SetFloat(Specular, SpecularIntensity / reference.SpecularIntensity);
                if (lut != null)
                {
                    block.SetTexture(GradeTexture, lut);
                    // Keep the scene's color and shadows but reduce how much the
                    // Beauty5 exposure compresses the pale skin midtones.
                    var grade = GradeMix;
                    if (pureSkin && renderer.sharedMaterial.shader.name == ".festivity/PrimoToon")
                    {
                        grade = Vector4.Lerp(grade, new Vector4(1f, 1f, 1f, grade.w), 0.25f);
                        grade.w *= 0.88f;
                    }
                    block.SetVector(Grade, grade);
                }
                renderer.SetPropertyBlock(block);
            }
        }

        // Layer stage bounce over the native GI values. The clothes retain their own
        // reflection cube; its contribution picks up the local ambient color.
        private static (Color Lit, Color Shadow, Color Reflection) YaoxianBounce(string scene, bool night) => scene switch
        {
            "homeland" => (new Color(0.98f, 1.06f, 1.16f), new Color(0.84f, 0.98f, 1.15f), new Color(0.86f, 1.03f, 1.24f)),
            "dawn-wedding" when night => (new Color(0.91f, 0.99f, 1.14f), new Color(0.80f, 0.93f, 1.13f), new Color(0.88f, 0.98f, 1.22f)),
            "dawn-wedding" => (new Color(1.13f, 1.08f, 1.01f), new Color(1.09f, 1.01f, 0.98f), new Color(1.16f, 1.08f, 0.96f)),
            _ => (Color.white, Color.white, Color.white)
        };

        private static Color Ratio(Color current, Color reference) =>
            new Color(current.r / reference.r, current.g / reference.g, current.b / reference.b);
    }
}
