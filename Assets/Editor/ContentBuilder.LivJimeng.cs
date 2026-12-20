using System;
using System.Collections.Generic;
using System.Linq;
using PGRDesktop.Characters;
using PGRDesktop.Scenes;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PGRDesktop.Editor
{
    public static partial class ContentBuilder
    {
        internal const string LivJimengId = "liv-jimeng";
        private const string LivJimengFolder = "Assets/Content/Private/Characters/LivJimeng";
        private const string LivJimengPrefab = LivJimengFolder + "/R5LifuMd010031.prefab";

        [MenuItem("PGR Desktop/Refresh Liv Fringe Material")]
        public static void RefreshLivFringeMaterial()
        {
            var source = JsonUtility.FromJson<LivJimengSource>(LoadStagedAsset<TextAsset>(LivJimengFolder, "source.json").text);
            BuildLivJimengMaterial(source.materials.Single(material => material.name == "R5LifuMd010011Hair01"));
            AssetDatabase.SaveAssets();
        }

        [MenuItem("PGR Desktop/Build Liv Jimeng")]
        public static void BuildLivJimeng()
        {
            var data = JsonUtility.FromJson<LivJimengSource>(LoadStagedAsset<TextAsset>(LivJimengFolder, "source.json").text);
            foreach (var texture in data.textures)
                ConfigureShimmerTexture(texture, LivJimengFolder, filterDistantDetail:
                    texture.kind == "color" && (texture.path.Contains("Hair01_") ||
                    texture.path.Contains("Face_") || texture.path.Contains("Eyes_")));
            EnsureFolder(LivJimengFolder + "/Materials");
            var materials = data.materials.ToDictionary(item => item.id, BuildLivJimengMaterial);
            EnsureFolder(LivJimengFolder + "/Effects");
            var effects = data.effects.ToDictionary(item => item.label, item => BuildPyroathEffect(
                new RadianceEffect { label = item.label, mount = item.mount, template = item.template,
                    references = item.references }, LivJimengFolder));
            var root = CreateShimmerModel(data.character, materials, LivJimengFolder);
            try
            {
                var head = FindSelenaNode(root, "Bip001Head");
                var face = root.transform.Find("R5LifuMd010011Face");
                var hair = root.transform.Find("R5LifuMd010011Hair01").GetComponent<SkinnedMeshRenderer>();
                face.gameObject.AddComponent<FaceLightingBasis>().Configure(head, root.transform);
                ConfigureShimmerFringe(root, head, data.fringe, LivJimengFolder, hair.name, closeTextureBlend: 0.08f);

                var missingBone = new GameObject("ChestBoneR01").transform;
                missingBone.localPosition = data.missingBone.position;
                missingBone.localRotation = data.missingBone.rotation;
                missingBone.localScale = data.missingBone.scale;
                var chest = root.transform.Find("Root/Bip001/Bip001Pelvis/Bip001Spine/Bip001Spine1/Bip001Spine2/ChestBoneR00");
                if (chest == null)
                    throw new InvalidOperationException("Liv Jimeng main rig is missing ChestBoneR00.");
                missingBone.SetParent(chest, false);
                var animator = root.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = BuildShimmerController(root.transform, LivJimengFolder, "LivJimengLobby");
                var bindings = LobbyActions.All.Select(action =>
                {
                    var sourceState = action.State == LobbyActions.ExternalActivity ? LobbyActions.AfterAppClose :
                        action.State == LobbyActions.AfterAppClose ? LobbyActions.ExternalActivity : action.State;
                    return new LobbyPerformance.ActionBinding
                    {
                        Event = action.State,
                        State = sourceState,
                        Label = action.Label,
                        Voice = LoadStagedAsset<AudioClip>(LivJimengFolder,
                            "Resources/Lobby/liv-jimeng/Voice/" + sourceState + ".wav"),
                        CameraTrack = AssetDatabase.LoadAssetAtPath<TextAsset>(LivJimengFolder +
                            "/Resources/Lobby/liv-jimeng/Camera/" + sourceState + ".json"),
                        Effect = sourceState == LobbyActions.Board2 ? effects["data"] :
                            sourceState == LobbyActions.TrustIncrease ? effects["glow"] :
                            null,
                        Mount = sourceState == LobbyActions.Board2 || sourceState == LobbyActions.TrustIncrease
                            ? "Bip001RHand" : "",
                        AdditionalEffects = Array.Empty<LobbyPerformance.EffectBinding>()
                    };
                }).ToArray();
                root.AddComponent<LobbyPerformance>().Configure(bindings);
                root.AddComponent<LivJimengIdleDisplay>().Configure(effects["idle-prop"],
                    LoadStagedAsset<AnimationClip>(LivJimengFolder, "Animations/FxR5LifuUistandBip001Prop1.anim"),
                    effects["idle-material"],
                    LoadStagedAsset<AnimationClip>(LivJimengFolder, "Animations/FxR5LifuUistandMA.anim"));
                root.transform.SetPositionAndRotation(HomeStageController.CharacterPosition, HomeStageController.CharacterRotation);
                SetLayerRecursively(root, HomeStageController.CharacterLayer);
                if (PrefabUtility.SaveAsPrefabAsset(root, LivJimengPrefab) == null)
                    throw new InvalidOperationException("Could not save the Liv Jimeng prefab.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            var catalog = LoadStagedAsset<CharacterCatalog>("Assets/Content/Private/Characters", "CharacterCatalog.asset");
            ApplyLivJimengRoster(catalog);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            CharacterThumbnailBuilder.BuildAll(catalog, LivJimengId);
            const string shopArt = "Assets/Content/Private/Shop/Resources/Shop/LivJimeng.png";
            if (!System.IO.File.Exists(shopArt))
                throw new InvalidOperationException("Stage the original Liv Jimeng shop artwork before building.");
            AssetDatabase.ImportAsset(shopArt, ImportAssetOptions.ForceSynchronousImport);
            WriteLivJimengResourceReport(data);
            Debug.Log("[PGRDesktop] Liv Jimeng model built.");
        }

        private static void WriteLivJimengResourceReport(LivJimengSource data)
        {
            var dependencies = AssetDatabase.GetDependencies(LivJimengPrefab, true)
                .ToHashSet(StringComparer.Ordinal);
            var rows = new List<string> { "kind\tstatus\tpath" };
            foreach (var texture in data.textures)
            {
                var path = LivJimengFolder + "/" + texture.path;
                rows.Add("texture\t" + (dependencies.Contains(path) ? "referenced" : "unreferenced") + "\t" + path);
            }
            foreach (var material in data.materials)
            {
                var path = LivJimengFolder + "/Materials/" + material.id + ".mat";
                rows.Add("material\t" + (dependencies.Contains(path) ? "referenced" : "unreferenced") + "\t" + path);
            }
            var output = "tools/PGRDesktop/work/liv-jimeng/resource-usage.tsv";
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output));
            System.IO.File.WriteAllLines(output, rows);
            Debug.Log("[PGRDesktop] Liv Jimeng resource references " +
                (rows.Count(row => row.Contains("\treferenced\t"))) + "/" + (rows.Count - 1) + ". " + output);
        }

        private static Material BuildLivJimengMaterial(ShimmerMaterial source)
        {
            var part = source.name.Replace("R5LifuMd010011", "").Replace("R5LifuMd010031", "");
            var basePart = part switch
            {
                "Face" => "Face",
                "Eye" => "Eye",
                "Hair01" => "Hair01",
                _ => null
            };
            var effect = source.shader.StartsWith("XEffect/", StringComparison.Ordinal);
            var material = basePart == null
                ? new Material(Shader.Find(effect ? "PGRDesktop/Lobby Effect" : "PGRDesktop/Shimmer"))
                : new Material(LoadStagedAsset<Material>(PyroathMaterialFolder,
                    "M_" + PyroathSharedPartPrefix + basePart + ".mat"));
            material.name = source.name;
            foreach (var slot in source.textures)
                if (material.HasProperty(slot.name))
                    SetShimmerTexture(material, source, slot.name, slot.name, LivJimengFolder);
            if (effect)
            {
                ConfigureRadianceEffectMaterial(material, source);
            }
            else if (basePart == null)
            {
                ConfigureShimmerLayer(material, source);
                if (part == "Shade")
                {
                    // This shell covers the upper iris. Shimmer reads opacity separately from tint.
                    material.SetFloat("_Alpha", source.Float("_Alpha", 1f) * source.Color("_AlbedoColor", Color.white).a * 0.68f);
                    material.SetFloat("_ZWrite", 0f);
                }
                if (source.shader == "XCharacter/Outline" && part.StartsWith("Hair", StringComparison.Ordinal))
                {
                    var fringeOutline = part == "Hair01OL";
                    material.SetFloat("_OutlineWidth", source.Float("_XCharOutlineWidth", 1f) *
                        (fringeOutline ? 0.00007f : 0.000095f));
                    var authoredOutline = source.Color("_OutlineColor", Color.gray);
                    var outline = Color.Lerp(authoredOutline, new Color(0.81f, 0.84f, 0.90f), 0.72f);
                    outline.a = authoredOutline.a * (fringeOutline ? 0.065f : 0.23f);
                    material.SetColor("_OutlineColor", outline);
                }
                if (source.queue < 0)
                    material.renderQueue = 2000;
                if (source.shader.Contains("_PBR"))
                {
                    material.SetVector("_SourcePbr", new Vector4(1f, source.Float("_AOScale", 1f), 0f,
                        source.Float("_EmissionBloomFactor", 0f)));
                    material.SetVector("_SourceRampWeight", source.Color("_MutliSkinRate", Color.clear));
                    material.SetVector("_SourceRampGain", source.Color("_MutliSkinIntensity", Color.white));
                    material.SetVector("_SourceSpecularTint", source.Color("_PBRSpecularColor", Color.white));
                    if (!source.shader.Contains("_MUTLI_CHANEL_SKIN", StringComparison.Ordinal))
                    {
                        var weight = source.Float("IF_SKIN", 0f) * source.Float("_SkinRate", 0f);
                        material.SetVector("_SourceRampWeight", Vector4.one * weight);
                        material.SetVector("_SourceRampGain", source.Color("_SkinColor", Color.white) *
                            source.Float("_SkinIntensity", 1f));
                    }
                }
                if (source.shader.Contains("_CHAR_SHADOWMAP"))
                    ConfigureDawnSurfaceLighting(material, source);
                if (part is "Hair02" or "Hair01EX" or "Hair02EX")
                {
                    var bands = material.GetVector("_AuthoredShadowBands");
                    bands.w = Mathf.Max(bands.w, 0.12f);
                    material.SetVector("_AuthoredShadowBands", bands);
                    // Bring the side and rear locks toward the same cold-white
                    // shadow family as the fringe; keep the authored blue detail.
                    material.SetColor("_ShadowColor", Color.Lerp(source.Color("_FirstShadowColor", Color.white),
                        new Color(0.90f, 0.93f, 0.98f), 0.56f));
                    material.SetVector("_AuthoredSecondShadow", Color.Lerp(source.Color("_SecondShadowColor", Color.white),
                        new Color(0.90f, 0.93f, 0.98f), 0.50f));
                }
                if (source.shader.Contains("_PBR", StringComparison.Ordinal))
                    material.SetVector("_AuthoredSingleRamp", new Vector4(1f, 1f, 1f, 0f));
                if (source.shader == "XCharacter/CharacterSparkle")
                {
                    SetShimmerTexture(material, source, "_SkinRamp", "_RampTex", LivJimengFolder);
                    material.SetFloat("_ClothSparkle", 0.16f);
                    material.SetVector("_SparkleLight", new Vector4(source.Float("_Atten", 0.1f),
                        source.Float("_AttenSmooth", 0.01f),
                        source.textures.Any(slot => slot.name == "_RampTex") ? 1f : 0f,
                        source.Float("_RampSpeed", 0f)));
                    material.SetFloat("_BumpScale", 0f);
                }
                if (part == "Body01OL" || part == "Body02OL")
                {
                    material.SetFloat("_OutlineCoverage", 1f);
                    material.SetFloat("_OutlineWidth", source.Float("_XCharOutlineWidth", 1f) * 0.00035f);
                }
                material.SetColor("_EmissionColor", source.Color("_EmissionColor", Color.white));
                if (part == "Body02")
                    material.SetColor("_EmissionColor", new Color(0.55f, 0.92f, 1f));
                if (part == "Alpha01")
                    material.SetColor("_EmissionColor", new Color(0.8f, 0.98f, 1f));
                material.SetFloat("_EmissionAlbedoWeight", 0f);
                if (source.textures.Any(slot => slot.name == "_EmissionFlowMap"))
                {
                    var speed = source.Color("_FlowSpeed", Color.clear);
                    material.SetVector("_EmissionScroll", new Vector4(speed.r, speed.g, 1f, 1f));
                }
                if (part == "Body01")
                {
                    material.SetColor("_Color", new Color(0.97f, 1.025f, 1.045f));
                    material.SetColor("_ShadowColor", Color.Lerp(
                        source.Color("_FirstShadowColor", Color.white), Color.white, 0.35f));
                    material.SetVector("_AuthoredSecondShadow", Color.Lerp(
                        source.Color("_SecondShadowColor", Color.white), Color.white, 0.35f));
                    var bands = material.GetVector("_AuthoredShadowBands");
                    bands.w = 0.09f;
                    material.SetVector("_AuthoredShadowBands", bands);
                    material.SetFloat("_BumpScale", source.Float("_BumpScale", 1f) * 0.30f);
                    // The clasp shares Body01 with skin and fabric. Use a warm-alloy
                    // lobe behind the source PBR and color masks rather than lifting all trim.
                    material.SetVector("_SourceWarmMetal", new Vector4(0.66f, 0.88f, 0.31f, 0.46f));
                    material.SetFloat("_PGRSkinMidtoneFill", 0.12f);
                }
                if (source.shader == "XCharacter/EffectCharacter")
                    ConfigureLivJimengCharacterEffect(material, source);
            }
            else
            {
                material.renderQueue = source.queue;
                material.SetFloat("_OutlineType", 0f);
                SetShimmerTexture(material, source, "_LightMapTex", "_MaskTex", LivJimengFolder);
                if (basePart == "Eye")
                {
                    material.SetColor("_Color", new Color(0.953f, 0.95f, 0.994f));
                    material.SetFloat("_AlphaHighlight", 0.022f);
                    material.SetFloat("_ShadowFill", 0.038f);
                    material.SetFloat("_MaskStrength", 0.73f);
                    material.SetColor("_ShadowColor", source.Color("_FirstShadowColor", Color.white));
                    material.SetVector("_EyeFinish", new Vector4(0.135f, 0.51f, 0.01f, 0.19f));
                }
                SetShimmerTexture(material, source, "_PGRFaceRamp", "_SkinRamp", LivJimengFolder);
                material.SetFloat("_PGRLightMapUseUv2", source.shader.Contains("_MASK_UV2") ? 1f : 0f);
                if (basePart == "Face")
                {
                    // The shared face template has Lucia's ramp. Liv encodes the light response in HEAO.
                    material.SetTexture("_PGRFaceRamp", null);
                    material.SetFloat("_PGRFaceNormalFromMask", 0.74f);
                    material.SetFloat("_LightArea", source.Float("_FirstShadow", 0.51f));
                    material.SetColor("_FirstShadowMultColor", source.Color("_FirstShadowColor", Color.white));
                    material.SetColor("_PGRDiffuseTint", new Color(0.903f, 1f, 1.036f));
                    material.SetColor("_PGRFaceTint", new Color(0.977f, 0.972f, 0.971f));
                    material.SetVector("_PGRFaceComplexion", new Vector4(0.84f, 0.058f, 0.30f, 0.25f));
                    material.SetFloat("_PGRFaceRampStrength", 0.27f);
                    material.SetVector("_PGRFaceDetail", new Vector4(0f, 0f, 1f, 0.36f));
                    material.SetVector("_PGRFacePigment", new Vector4(0.088f, 0.054f, 0.07f, 0.11f));
                    material.SetVector("_PGRFaceOutlineCutout", Vector4.zero);
                }
                if (basePart == "Hair01")
                {
                    material.SetFloat("_HairHETStrength", 0f);
                    material.SetTexture("_HairHETTex", null);
                    material.SetColor("_PGRDiffuseTint", new Color(0.992f, 1.037f, 1.044f));
                    var shade = source.Color("_FirstShadowColor", Color.white);
                    material.SetColor("_FirstShadowMultColor", Color.Lerp(shade, new Color(0.91f, 0.93f, 0.96f), 0.50f));
                    material.SetColor("_CoolShadowMultColor", Color.Lerp(shade, new Color(0.87f, 0.90f, 0.95f), 0.46f));
                    material.SetFloat("_LightArea", source.Float("_FirstShadow", 0.51f) + 0.02f);
                    material.SetFloat("_PGRAOScale", 1.76f);
                    material.SetFloat("_PGRClothAOFloor", 0.97f);
                    material.SetFloat("_PGRClothShadowWidth", 0.48f);
                    material.SetVector("_PGRHairSoftDetail", new Vector4(3.65f, 0.92f, 0.10f, 0.38f));
                    material.SetVector("_PGRHairContrast", new Vector4(0.34f, 1.09f, 0.65f, 0f));
                    var ramp = SelenaHairRamp(source);
                    ramp.x *= 0.61f;
                    material.SetVector("_PGRHairRamp", ramp);
                    material.SetFloat("_PGRHairShadowStrength", 0.025f);
                    material.SetVector("_PGRSurfaceLighting", new Vector4(0.045f, 0.02f, 0f, 26f));
                    // The original HEAO paints the serrated band across the middle of the fringe
                    // in R/B. Use that band directly, without a second moving gloss lobe.
                    material.SetFloat("_PGRHairHighlightMask", 1f);
                    material.SetVector("_PGRHairHighlightChannels", new Vector4(0.70f, 0f, 0.30f, 1f));
                    var specular = source.Color("_SpecularColor", Color.white);
                    specular.a = Mathf.Clamp(source.Float("_SpecularIntensity", 0f) * 0.022f, 0f, 0.06f);
                    material.SetColor("_PGRHairSheen", specular);
                }
            }
            return SaveSelenaMaterial(material, source.id, LivJimengFolder);
        }

        private static void ConfigureLivJimengCharacterEffect(Material material, ShimmerMaterial source)
        {
            material.SetFloat("_Layer", 6f);
            SetShimmerTexture(material, source, "_EffectMask", "_Effect_MaskTex", LivJimengFolder);
            SetShimmerTexture(material, source, "_SecondTex", "_Effect_SecondTex", LivJimengFolder);
            SetShimmerTexture(material, source, "_DissolutionTex", "_Effect_DissolutionTex", LivJimengFolder);
            SetShimmerTexture(material, source, "_CharacterDissolutionTex", "_CharacterDissolutionTex", LivJimengFolder);
            SetShimmerTexture(material, source, "_CharacterDissolutionNoiseTex", "_CharacterDissolutionNoiseTex", LivJimengFolder);
            SetShimmerTexture(material, source, "_Effect_DissolutionMaskTex", "_Effect_DissolutionMaskTex", LivJimengFolder);
            material.SetVector("_CharacterEffectParams", new Vector4(
                source.textures.Any(slot => slot.name == "_CharacterDissolutionNoiseTex") ? 1f : 0f,
                source.textures.Any(slot => slot.name == "_Effect_DissolutionMaskTex") ? 1f : 0f,
                source.Float("_InvertDissolution", 0f), source.Float("_CharacterDissolutionNoiseUseDissolveUV", 0f)));
            material.SetVector("_FlowSpeed", source.Color("_FlowSpeed", Color.clear));
            material.SetFloat("_FlowIntensity", source.Float("_FlowIntensity", 0f));
            material.SetFloat("_DissolutionThreshold", source.Float("_Effect_DissolutionThreshold", 0f));
            material.SetFloat("_DissolutionSoftness", source.Float("_Effect_DissolutionSoftness", 0.2f));
            material.SetVector("_WaterDissolutionSpeed", source.Color("_Effect_DissolutionParamter", Color.clear));
            material.SetFloat("_CharacterDissolutionThreshold", source.Float("_CharacterDissolutionThreshold", 0f));
            material.SetFloat("_CharacterDissolutionSoftness", source.Float("_CharacterDissolutionSoftness", 0.2f));
            material.SetColor("_WaterTint", source.Color("_Effect_TintColor", Color.white));
            material.SetColor("_WaterEdgeColor", source.Color("_CharacterDissolutionColor", Color.clear));
            material.SetColor("_WaterEdgeStartColor", source.Color("_Effect_DissolutionColor", Color.white));
            material.SetVector("_WaterLight", new Vector4(source.Float("_Effect_Brightness", 1f),
                source.Float("_CharacterDissolutionColorStrength", 1f), 0f, 0f));
        }

        private static void ApplyLivJimengRoster(CharacterCatalog catalog)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(LivJimengPrefab);
            if (prefab == null)
                return;
            var character = new CharacterDefinition(LivJimengId, "丽芙·霁梦", "default", string.Empty,
                new[] { new SkinDefinition("default", "泛用式·终", prefab) });
            var index = catalog.Characters.FindIndex(item => item != null && item.Id == LivJimengId);
            if (index < 0)
                catalog.Characters.Add(character);
            else
                catalog.Characters[index] = character;
        }

        [Serializable]
        private sealed class LivJimengSource
        {
            public ShimmerModel character;
            public ShimmerNode missingBone;
            public ShimmerFringe fringe;
            public ShimmerMaterial[] materials;
            public ShimmerTexture[] textures;
            public LivJimengEffect[] effects;
        }

        [Serializable]
        private sealed class LivJimengEffect
        {
            public string label, mount, template;
            public ShimmerAssetReference[] references;
        }
    }
}




