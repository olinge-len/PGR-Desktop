using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Editor
{
    /// <summary>
    /// Imports the locally converted game content (character + hangar scene) that lives under
    /// Assets/Content/Private (git ignored) and reports what the importer actually produced.
    /// </summary>
    public static class ContentImport
    {
        public const string CharacterFolder = "Assets/Content/Private/Characters/Honglian";
        public const string CharacterFbx = CharacterFolder + "/R1LuxiyaMd010011.fbx";
        private const string HonglianNormalMap = CharacterFolder + "/R1Luxiya01001NM.png";
        public const string SecondaryCharacterFolder = "Assets/Content/Private/Characters/LuxiyaR3";
        public const string SecondaryCharacterFbx = SecondaryCharacterFolder + "/r3luxiyamd019071.fbx";
        public const string ThirdCharacterFolder = "Assets/Content/Private/Characters/Changyu";
        public const string ThirdCharacterFbx = ThirdCharacterFolder + "/r2changyumd010011.fbx";
        public const string SceneFolder = "Assets/Content/Private/Scenes/Hangar";
        public const string SceneFbx = SceneFolder + "/UiMain3d.fbx";

        [MenuItem("PGR Desktop/3. Import Private Content (probe)")]
        public static void ImportAndProbe()
        {
            if (!File.Exists(CharacterFbx) || !File.Exists(SceneFbx))
            {
                Debug.LogWarning("[PGRDesktop] private content missing; skipping import probe.");
                return;
            }

            ConfigureModel(CharacterFbx, importAnimation: true);
            if (File.Exists(SecondaryCharacterFbx))
            {
                ConfigureSecondaryModel(SecondaryCharacterFbx);
                ConfigureTextures(SecondaryCharacterFolder, false);
            }

            if (File.Exists(ThirdCharacterFbx))
            {
                ConfigureSecondaryModel(ThirdCharacterFbx);
                ConfigureTextures(ThirdCharacterFolder, false);
            }
            ConfigurePyroath();
            ConfigureModel(SceneFbx, importAnimation: false);
            var lightFolder = SceneFolder + "/Lights";
            if (Directory.Exists(lightFolder))
            {
                foreach (var file in Directory.GetFiles(lightFolder, "*.fbx"))
                {
                    ConfigureModel(file.Replace('\\', '/'), importAnimation: false);
                }
            }

            ConfigureTextures(CharacterFolder, true);
            ConfigureTextures(SceneFolder, false);
            ConfigureLightmapTextures(SceneFolder + "/Lightmaps");
            AssetDatabase.Refresh();

            var report = new StringBuilder();
            report.AppendLine("[PGRDesktop] ===== content probe =====");
            ProbeModel(CharacterFbx, "character", report);
            ProbeModel(SceneFbx, "hangar", report);

            Debug.Log(report.ToString());
        }

        private static void ConfigureModel(string path, bool importAnimation)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                return;
            }

            importer.globalScale = 1f;
            importer.useFileScale = false;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = importAnimation;
            importer.importBlendShapes = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.weldVertices = false;
            importer.isReadable = false;
            importer.SaveAndReimport();
        }

        private static void ConfigureSecondaryModel(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null)
            {
                return;
            }

            importer.globalScale = 100f;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importBlendShapes = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();
        }

        internal static void ConfigurePyroath()
        {
            if (File.Exists(ContentBuilder.PyroathFbx))
            {
                ConfigureSecondaryModel(ContentBuilder.PyroathFbx);
                ConfigureTextures(ContentBuilder.PyroathFolder, true);
            }
        }

        private static void ConfigureLightmapTextures(string folder)
        {
            if (!Directory.Exists(folder))
            {
                return;
            }

            foreach (var file in Directory.GetFiles(folder, "*.png"))
            {
                var importer = AssetImporter.GetAtPath(file.Replace('\\', '/')) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
            }
        }

        private static void ConfigureTextures(string folder, bool character)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null)
                {
                    continue;
                }

                var name = Path.GetFileNameWithoutExtension(path);
                var isPyroath = folder == ContentBuilder.PyroathFolder;
                var isPyroathMask = isPyroath && path.StartsWith(ContentBuilder.PyroathMaskFolder + "/", StringComparison.Ordinal);
                var isNormal = name.EndsWith("NM", StringComparison.OrdinalIgnoreCase) ||
                               (!character && name.EndsWith("N", StringComparison.OrdinalIgnoreCase));
                var isData = isPyroathMask || name.EndsWith("AO", StringComparison.OrdinalIgnoreCase) ||
                             name.EndsWith("PBR", StringComparison.OrdinalIgnoreCase) ||
                             name.EndsWith("Mask", StringComparison.OrdinalIgnoreCase);
                var isHangar = folder.IndexOf("Hangar", StringComparison.OrdinalIgnoreCase) >= 0;
                importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                // Hangar colour maps are display-referred like their baked lightmaps. Character and
                // outdoor textures keep the regular linear-project sRGB sampling path.
                importer.sRGBTexture = !isNormal && !isData && (character || !isHangar);
                importer.alphaIsTransparency = character && !isPyroath && !isNormal && !isData;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 2048;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                if (path == HonglianNormalMap || IsPackedHangarNormal(path) || (isPyroath && isNormal))
                {
                    RemapPackedNormalChannels(importer);
                }
                if (isPyroathMask)
                {
                    // Map the game's green AO channel to both lilToon shadow bands.
                    importer.swizzleR = TextureImporterSwizzle.G;
                    importer.alphaSource = TextureImporterAlphaSource.None;
                }
                importer.SaveAndReimport();
            }
        }

        internal static void ReimportHonglianNormalMapIfNeeded()
        {
            ReimportPackedNormalMapIfNeeded(HonglianNormalMap);
        }

        internal static void ReimportHangarNormalMapsIfNeeded()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SceneFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (IsPackedHangarNormal(path))
                {
                    ReimportPackedNormalMapIfNeeded(path);
                }
            }
        }

        private static bool IsPackedHangarNormal(string path)
        {
            if (!path.StartsWith(SceneFolder + "/", StringComparison.Ordinal) ||
                !path.EndsWith("N.png", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var name = Path.GetFileName(path);
            return name.StartsWith("uism02", StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("UiSceneMain02_", StringComparison.OrdinalIgnoreCase);
        }

        internal static void ReimportPackedNormalMapIfNeeded(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer &&
                (importer.textureType != TextureImporterType.NormalMap ||
                 importer.swizzleR != TextureImporterSwizzle.A ||
                 importer.swizzleA != TextureImporterSwizzle.One))
            {
                importer.textureType = TextureImporterType.NormalMap;
                RemapPackedNormalChannels(importer);
                importer.SaveAndReimport();
            }
        }

        private static void RemapPackedNormalChannels(TextureImporter importer)
        {
            // The source PNG packs tangent X in alpha. Move it before Unity encodes the normal map.
            importer.swizzleR = TextureImporterSwizzle.A;
            importer.swizzleA = TextureImporterSwizzle.One;
        }

        private static void ProbeModel(string path, string label, StringBuilder report)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            report.AppendLine($"--- {label}: {path}");
            report.AppendLine($"    model loaded: {model != null}, size: {(model != null ? model.transform.localScale.ToString() : "n/a")}");
            if (model != null)
            {
                var renderers = model.GetComponentsInChildren<Renderer>(true);
                var skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var animators = model.GetComponentsInChildren<Animator>(true);
                report.AppendLine($"    renderers: {renderers.Length} (skinned {skinned.Length}), animators: {animators.Length}");
                foreach (var animator in animators)
                {
                    report.AppendLine($"    animator avatar: {(animator.avatar != null ? animator.avatar.name + " human=" + animator.avatar.isHuman : "none")}");
                }

                var bounds = new Bounds(Vector3.zero, Vector3.zero);
                var hasBounds = false;
                foreach (var renderer in renderers)
                {
                    if (!hasBounds)
                    {
                        bounds = renderer.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        bounds.Encapsulate(renderer.bounds);
                    }
                }

                report.AppendLine($"    bounds: center={bounds.center} size={bounds.size}");

                foreach (var renderer in renderers.Take(30))
                {
                    var materials = renderer.sharedMaterials
                        .Select(material => material != null ? material.name : "<none>");
                    report.AppendLine($"    renderer '{renderer.name}' mats=[{string.Join(", ", materials)}]");
                }
            }

            report.AppendLine($"    animation clips ({clips.Length}):");
            foreach (var clip in clips.Take(60))
            {
                report.AppendLine($"      {clip.name} len={clip.length:F2}s curves={AnimationUtility.GetCurveBindings(clip).Length}");
            }
        }
    }
}
