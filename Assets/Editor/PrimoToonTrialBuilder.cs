using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using PGRDesktop.Characters;

namespace PGRDesktop.Editor
{
    public static class PrimoToonTrialBuilder
    {
        private const string PrefabPath = "Assets/Content/Private/Characters/Honglian/Prefabs/R1LuxiyaMd010011.prefab";
        private const string TrialRoot = "Assets/Content/Private/Characters/Honglian/PrimoToonTrial";
        internal const string TrialMaterialFolder = TrialRoot + "/Materials";
        internal const string PresetPath = "Assets/Content/Rendering/HonglianPrimoToon.asset";
        internal const string ShaderName = ".festivity/PrimoToon";

        [MenuItem("PGR Desktop/6. Build PrimoToon Trial")]
        public static void Build()
        {
            var shader = Shader.Find(ShaderName);
            if (shader == null || !shader.isSupported)
            {
                throw new InvalidOperationException("PrimoToon shader is not imported or supported.");
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                throw new InvalidOperationException("Honglian prefab is not imported: " + PrefabPath);
            }

            ContentImport.ReimportHonglianNormalMapIfNeeded();
            var preset = LoadPreset();
            EnsureFolder(TrialMaterialFolder);
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Home.unity");
            var stage = GameObject.Find("Stage");
            if (stage == null)
            {
                throw new InvalidOperationException("Home stage is missing.");
            }

            var trial = stage.GetComponent<CharacterShaderTrial>();
            if (trial == null)
            {
                trial = stage.AddComponent<CharacterShaderTrial>();
            }

            trial.Entries.Clear();
            foreach (var renderer in prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (IsOverlay(renderer.name))
                {
                    continue;
                }

                var baseline = renderer.sharedMaterials;
                var replacements = new Material[baseline.Length];
                for (var i = 0; i < baseline.Length; i++)
                {
                    replacements[i] = CreateTrialMaterial(TrialMaterialFolder, baseline[i], shader, preset);
                }

                trial.Entries.Add(new CharacterShaderTrial.Entry
                {
                    RendererName = renderer.name,
                    LilToon = baseline,
                    PrimoToon = replacements,
                });
            }

            EditorUtility.SetDirty(trial);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[PGRDesktop] PrimoToon trial built: {trial.Entries.Count} base renderers, overlays unchanged.");
        }

        [MenuItem("PGR Desktop/7. Remove PrimoToon Trial Binding")]
        public static void Cleanup()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Home.unity");
            var stage = GameObject.Find("Stage");
            if (stage != null)
            {
                var trial = stage.GetComponent<CharacterShaderTrial>();
                if (trial != null)
                {
                    UnityEngine.Object.DestroyImmediate(trial);
                    EditorSceneManager.MarkSceneDirty(scene);
                }
            }

            if (AssetDatabase.IsValidFolder(TrialRoot))
            {
                AssetDatabase.DeleteAsset(TrialRoot);
            }

            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PGRDesktop] PrimoToon trial bindings and generated materials removed.");
        }

        private static Material CreateTrialMaterial(string folder, Material baseline, Shader shader, PrimoToonCharacterPreset preset)
        {
            if (baseline == null)
            {
                throw new InvalidOperationException("A Honglian base renderer has no lilToon material.");
            }

            var path = folder + "/" + baseline.name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                material.name = baseline.name;
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            var main = baseline.GetTexture("_MainTex");
            var mainPath = AssetDatabase.GetAssetPath(main);
            var aoPath = Path.GetDirectoryName(mainPath).Replace('\\', '/') + "/" + main.name + "AO.png";
            var ao = AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath);
            if (ao == null)
            {
                throw new InvalidOperationException("Authored PGR AO is missing: " + aoPath);
            }

            ConfigurePgrBase(material, main, ao, baseline.GetTexture("_BumpMap"));
            var isHair = IsHair(baseline.name);
            material.SetFloat("_MainTexAlphaUse", isHair ? 1f : 0f);

            var textureFolder = Path.GetDirectoryName(mainPath).Replace('\\', '/');
            if (IsFace(baseline.name))
            {
                var rampPath = textureFolder + "/R1Luxiya01001SkinFace.png";
                material.SetTexture("_PGRFaceRamp", AssetDatabase.LoadAssetAtPath<Texture2D>(rampPath));
            }

            if (isHair)
            {
                var hetPath = textureFolder + "/" + main.name + "HET.png";
                var het = AssetDatabase.LoadAssetAtPath<Texture2D>(hetPath);
                if (het == null)
                {
                    throw new InvalidOperationException("Authored PGR Hair HET is missing: " + hetPath);
                }

                material.SetTexture("_HairHETTex", het);
            }

            ApplyPreset(material, preset);
            return material;
        }

        internal static void ConfigurePgrBase(Material material, Texture main, Texture ao, Texture bump)
        {
            material.SetTexture("_MainTex", main);
            material.SetTexture("_LightMapTex", ao);
            material.SetTexture("_BumpMap", bump);
            material.SetFloat("_UseBumpMap", bump != null ? 1f : 0f);
            material.SetFloat("_UseBackFaceUV2", 0f);
            material.SetFloat("_UseShadowRamp", 0f);
            material.SetFloat("_UseLightMapColorAO", 1f);
            material.SetFloat("_UseVertexColorAO", 0f);
            material.SetFloat("_UseFaceMapNew", 0f);
            material.SetFloat("_UseWeapon", 0f);
            material.SetFloat("_ToggleEyeGlow", 0f);
            material.SetFloat("_MetalMaterial", 0f);
            material.SetFloat("_UseFresnel", 0f);
            material.SetFloat("_RimLightIntensity", 0f);
            material.SetFloat("_Cull", 0f);
        }

        internal enum Surface
        {
            Skin,
            Hair,
            Fabric,
            Hard,
        }

        internal static void ConfigurePgrSurface(Material material, Surface surface, float highlightMaskStrength = 0f)
        {
            // Contrast, cast shadow strength, highlight strength and highlight exponent.
            var response = surface switch
            {
                Surface.Skin => new Vector4(0.10f, 0.16f, 0.012f, 22f),
                Surface.Hair => new Vector4(0.20f, 0.24f, 0.022f, 26f),
                Surface.Hard => new Vector4(0.19f, 0.28f, 0.075f, 38f),
                _ => new Vector4(0.31f, 0.24f, 0.030f, 13f),
            };
            material.SetVector("_PGRSurfaceLighting", response);
            material.SetFloat("_PGRHighlightMaskStrength", highlightMaskStrength);
        }

        internal static void ApplyPreset(Material material, PrimoToonCharacterPreset preset)
        {
            var isFace = IsFace(material.name);
            var isHair = IsHair(material.name);
            ConfigurePgrSurface(material, isFace ? Surface.Skin : isHair ? Surface.Hair : Surface.Fabric);
            material.SetFloat("_BumpScale", preset.BumpScale);
            material.SetFloat("_EnvironmentLightingStrength", preset.EnvironmentLightingStrength);
            material.SetFloat("_PGRClothShadowWidth", !isFace && !isHair ? preset.ClothShadowWidth : 0f);
            var outlineWidth = preset.OutlineWidth * (isHair ? preset.HairOutlineScale : 1f);
            material.SetFloat("_OutlineType", isFace || outlineWidth <= 0f ? 0f : 1f);
            material.SetFloat("_OutlineWidth", outlineWidth);
            material.SetFloat("_MainTexAlphaCutoff", preset.HairAlphaCutoff);
            material.SetFloat("_LightArea", isFace ? preset.FaceLightArea :
                (isHair ? preset.HairLightArea : preset.ClothLightArea));
            var shadow = isFace ? preset.FaceShadow : (isHair ? preset.HairShadow : preset.ClothShadow);
            var outline = isHair ? preset.HairOutlineColor : preset.ClothOutlineColor;
            material.SetColor("_OutlineColor", outline);
            material.SetColor("_FirstShadowMultColor", shadow);
            material.SetColor("_CoolShadowMultColor", shadow);
            var shadowWidth = isHair ? Mathf.Max(0.01f, preset.HairShadowWidth) : 0.01f;
            material.SetFloat("_ShadowTransitionRange", shadowWidth);
            for (var id = 2; id <= 5; id++)
            {
                material.SetColor("_OutlineColor" + id, outline);
                material.SetColor("_FirstShadowMultColor" + id, shadow);
                material.SetColor("_CoolShadowMultColor" + id, shadow);
                material.SetFloat("_ShadowTransitionRange" + id, shadowWidth);
            }

            if (isFace)
            {
                material.SetColor("_PGRFaceTint", preset.FaceTint);
            }
            var hasFaceRamp = isFace && material.GetTexture("_PGRFaceRamp") != null;
            material.SetFloat("_PGRFaceRampStrength", hasFaceRamp ? preset.FaceRampStrength : 0f);
            material.SetFloat("_HairHETStrength", isHair ? preset.HairHETStrength : 0f);
            EditorUtility.SetDirty(material);
        }

        private static PrimoToonCharacterPreset LoadPreset()
        {
            var preset = AssetDatabase.LoadAssetAtPath<PrimoToonCharacterPreset>(PresetPath);
            if (preset != null)
            {
                return preset;
            }

            EnsureFolder("Assets/Content/Rendering");
            preset = ScriptableObject.CreateInstance<PrimoToonCharacterPreset>();
            AssetDatabase.CreateAsset(preset, PresetPath);
            AssetDatabase.SaveAssets();
            return preset;
        }

        private static bool IsHair(string name)
        {
            return name.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsFace(string name)
        {
            return name.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsOverlay(string name)
        {
            return name.IndexOf("Eye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Cheek", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("Alpha", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   name.IndexOf("HairHET", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
