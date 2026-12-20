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
        private const string DawnFolder = "Assets/Content/Private/Characters/PyroathDawn";
        private const string DawnModel = "R6LuxiyaMd019371";
        private const string DawnPrefab = DawnFolder + "/" + DawnModel + ".prefab";

        // Rebuild the two edited skin prefabs before packaging their existing character component.
        public static void BuildPyroathSkinLighting()
        {
            BuildPyroathRadiance();
            BuildPyroathDawn();
        }

        [MenuItem("PGR Desktop/Build Pyroath Dawn Oath")]
        public static void BuildPyroathDawn()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CharacterThumbnailBuilder.CatalogPath);
            var character = catalog != null ? catalog.Get(PyroathId) : null;
            if (character == null)
                throw new InvalidOperationException("Build the Pyroath character catalog first.");

            var data = JsonUtility.FromJson<RadianceSource>(LoadStagedAsset<TextAsset>(DawnFolder, "source.json").text);
            // At idle these atlases are minified, especially on oblique skirt panels and hair cards.
            // Filter the tiled sleeve sparkles and fold normals, keeping opacity and palette ramps intact.
            var filteredAtlases = data.materials.Where(material => material.name.StartsWith(DawnModel, StringComparison.Ordinal))
                .Where(material => material.name.Substring(DawnModel.Length) is "Body" or "Upper" or "Down" or "Alpha01" or "Alpha03" or "Hair01" or "Hair02")
                .SelectMany(material => material.textures)
                .Where(slot => slot.name is "_MainTex" or "_BumpMap" or "_MaskTex" or "_PBRMask")
                .Select(slot => slot.path)
                .ToHashSet(StringComparer.Ordinal);
            foreach (var layer in data.materials.Where(m => m.name == DawnModel + "Alpha04SK" ||
                         m.name == DawnModel + "Alpha05SK" || m.name == DawnModel + "Alpha02"))
            {
                var surfaceMap = layer.name.EndsWith("SK", StringComparison.Ordinal) ? "_MainTex" : "_BumpMap";
                foreach (var slot in layer.textures.Where(t => t.name == surfaceMap))
                    filteredAtlases.Add(slot.path);
            }
            foreach (var texture in data.textures)
                ConfigureShimmerTexture(texture, DawnFolder, filteredAtlases.Contains(texture.path));
            EnsureFolder(DawnFolder + "/Materials");
            EnsureFolder(DawnFolder + "/Effects");
            var sourceMaterials = data.materials.ToDictionary(item => item.name, StringComparer.Ordinal);
            var materials = data.materials.ToDictionary(item => item.id, item => BuildDawnMaterial(item, sourceMaterials));
            var root = CreateShimmerModel(data.character, materials, DawnFolder);
            try
            {
                var head = FindSelenaNode(root, "Bip001Head");
                var face = root.transform.Find("R6LuxiyaMd010011Face");
                var hair = root.transform.Find(DawnModel + "Hair01").GetComponent<SkinnedMeshRenderer>();
                face.gameObject.AddComponent<FaceLightingBasis>().Configure(head, root.transform);
                ConfigureShimmerFringe(root, head, data.fringe, DawnFolder, hair.name);

                var animator = root.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                var wedding = BuildWeddingCinematic();
                animator.runtimeAnimatorController = BuildShimmerController(root.transform, DawnFolder, "DawnLobby",
                    wedding != null ? new[] { LobbyActions.DawnBoardAction, LobbyActions.DawnWeddingBoardAction } :
                        new[] { LobbyActions.DawnBoardAction });
                var actions = LobbyActions.All.Append((State: LobbyActions.DawnBoardAction, Label: "看板动作4"));
                if (wedding != null)
                    actions = actions.Append((LobbyActions.DawnWeddingBoardAction, "看板动作5"));
                root.AddComponent<LobbyPerformance>().Configure(actions.Select(action => new LobbyPerformance.ActionBinding
                {
                    Event = action.State,
                    State = action.State,
                    Label = action.Label,
                    Voice = LoadStagedAsset<AudioClip>(SharedLobbyFolder, "Voice/" + action.State + ".wav"),
                    CameraTrack = AssetDatabase.LoadAssetAtPath<TextAsset>(SharedLobbyFolder + "/Camera/" + action.State + ".json"),
                    RequiredSceneId = action.State == LobbyActions.DawnWeddingBoardAction ? LobbyActions.DawnWeddingSceneId : null,
                    Wedding = action.State == LobbyActions.DawnWeddingBoardAction ? wedding : null
                }).ToArray());

                var forearm = data.effects.Single();
                PrefabUtility.InstantiatePrefab(BuildPyroathEffect(forearm, DawnFolder), FindSelenaNode(root, forearm.mount));
                root.transform.SetPositionAndRotation(HomeStageController.CharacterPosition, HomeStageController.CharacterRotation);
                SetLayerRecursively(root, HomeStageController.CharacterLayer);
                if (PrefabUtility.SaveAsPrefabAsset(root, DawnPrefab) == null)
                    throw new InvalidOperationException("Could not save the Dawn Oath lobby prefab.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            ApplyDawnSkin(character);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        private static void ApplyDawnSkin(CharacterDefinition character)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(DawnPrefab);
            if (prefab == null)
                return;
            var id = LobbyActions.PyroathDawnSkinId;
            var skin = new SkinDefinition(id, "拂晓长誓", prefab);
            var existing = character.Skins.FindIndex(item => item.Id == id);
            if (existing < 0)
                character.Skins.Add(skin);
            else
                character.Skins[existing] = skin;
        }

        private static Material BuildDawnMaterial(ShimmerMaterial source,
            IReadOnlyDictionary<string, ShimmerMaterial> sourceMaterials)
        {
            var part = source.name.StartsWith(DawnModel, StringComparison.Ordinal)
                ? source.name.Substring(DawnModel.Length) : string.Empty;
            var sharedPart = part is "Face" or "Body" or "Eye" or "Hair01" or "Hair02";
            var effect = source.shader.StartsWith("XEffect/", StringComparison.Ordinal);
            var material = sharedPart
                ? new Material(LoadStagedAsset<Material>(PyroathMaterialFolder, "M_" + PyroathSharedPartPrefix + part + ".mat"))
                : new Material(Shader.Find(effect ? "PGRDesktop/Lobby Effect" : "PGRDesktop/Shimmer"));
            material.name = source.name;
            foreach (var slot in source.textures)
            {
                if (material.HasProperty(slot.name))
                    SetShimmerTexture(material, source, slot.name, slot.name, DawnFolder);
            }

            if (sharedPart)
                ConfigureDawnFaceAndHair(material, source, part);
            else if (effect)
                ConfigureRadianceEffectMaterial(material, source);
            else
            {
                ConfigurePyroathSurface(material, source);
                if (source.shader.Contains("_ALPHACLIP", StringComparison.Ordinal))
                    material.SetFloat("_UseAlpha", 1f);
                if (source.shader.Contains("_ALPHABLEND_ON", StringComparison.Ordinal))
                {
                    material.SetFloat("_ColorMask", source.Float("_ColorMask", 14f));
                    material.SetFloat("_Cutoff", source.Float("_Cutoff", 0f));
                }
                if (part is "Alpha01" or "Alpha02" or "Alpha03" or "Alpha04" or "Alpha05" or "Alpha06" or "Upper" or "Down")
                    ConfigureDawnSurfaceLighting(material, source);
                if (part is "Alpha02" or "Alpha04" or "Alpha05" or "Alpha06")
                    ConfigureDawnSheerFabric(material, source, sourceMaterials, part);
                if (part is "Alpha01" or "Alpha03" or "Upper" or "Down")
                {
                    material.SetFloat("_BumpScale", source.Float("_BumpScale", 1f));
                    // Screen-space shadows belong to the opaque garment depth, not the blended veil.
                    if (!source.shader.Contains("_ALPHABLEND_ON", StringComparison.Ordinal))
                    {
                        material.EnableKeyword("PGR_DAWN_SHADOWS");
                        material.SetVector("_DawnShading", part == "Upper"
                            ? new Vector4(0.18f, 0.20f, 0f, 0f) : new Vector4(0.14f, 0.14f, 0f, 0f));
                    }
                    material.SetVector("_GarmentFinish", part switch
                    {
                        "Upper" => new Vector4(0.21f, 0.11f, 0.26f, 0.48f),
                        "Down" => new Vector4(0.25f, 0.12f, 0.28f, 0.60f),
                        _ => new Vector4(0.21f, 0.10f, 0.28f, 0.40f)
                    });
                    if (part != "Alpha03")
                    {
                        material.SetVector("_SourceFabric", new Vector4(0.97f, 0.98f, 1.0f, 0.18f));
                        material.SetVector("_SourceMetalBalance", new Vector4(0.86f, 1.06f, 0.91f, 0.93f));
                    }
                }
                if (part == "Upper")
                {
                    material.SetFloat("_PearlInlay", 0.46f);
                    material.SetColor("_EmissionColor", source.Color("_EmissionColor", Color.white));
                    // The Upper renderer's XEmissionFlowController drives a linear Y scroll at 0.1.
                    material.SetVector("_EmissionScroll", new Vector4(0f, 0.10f, 1f, 1f));
                    material.SetFloat("_EmissionIntensity", source.Float("_EmissionIntensity", 0f) * 0.42f);
                }
                if (source.textures.Any(slot => slot.name == "_DetailMap"))
                    material.SetFloat("_HasClothDetail", 1f);
                if (source.shader == "XCharacter/Outline")
                {
                    material.SetFloat("_OutlineWidth", material.GetFloat("_OutlineWidth") * 0.62f);
                    if (part == "Alpha01OL")
                    {
                        var lace = sourceMaterials[DawnModel + "Alpha01"];
                        SetShimmerTexture(material, lace, "_MainTex", "_MainTex", DawnFolder);
                        material.SetFloat("_Cutoff", lace.Float("_Cutoff", 0.5f));
                    }
                    if (part is "Alpha01OL" or "Alpha02OL" or "Alpha03OL" or "UpperOL" or "DownOL")
                    {
                        material.SetFloat("_FabricOutline", 1f);
                        if (source.keywords.Contains("_MULTI_OUTLINE_COLOR"))
                        {
                            var baseLine = material.GetColor("_OutlineColor");
                            for (var index = 2; index <= 5; index++)
                            {
                                var slot = "_OutlineColor" + index;
                                material.SetColor(slot, source.Color(slot, baseLine));
                            }
                        }
                    }
                    if (part == "BodyOL")
                        material.SetFloat("_OutlineWidth", 0f);
                    if (part is "UpperOL" or "DownOL")
                    {
                        var outline = material.GetColor("_OutlineColor");
                        outline.a *= 0.61f;
                        material.SetColor("_OutlineColor", outline);
                    }
                }
                if (source.shader == "XCharacter/CharacterSparkle")
                {
                    material.SetFloat("_ClothSparkle", part == "FaceSK" ? 0.08f : part == "Hair02SK" ? 0.14f : 0.22f);
                    bool sleeveSparkle = part is "Alpha04SK" or "Alpha05SK";
                    if (sleeveSparkle)
                    {
                        // The source pass is Transparent+15 when its material has no queue override.
                        if (source.queue < 0)
                            material.renderQueue = 3015;
                        var pattern = material.GetVector("_SparklePattern");
                        pattern.w = 1f;
                        material.SetVector("_SparklePattern", pattern);
                    }
                    bool hasRamp = source.textures.Any(slot => slot.name == "_RampTex");
                    if (hasRamp)
                        SetShimmerTexture(material, source, "_SkinRamp", "_RampTex", DawnFolder);
                    material.SetVector("_SparkleLight", new Vector4(source.Float("_Atten", 0.1f),
                        source.Float("_AttenSmooth", 0.01f), hasRamp ? 0.74f : 0f, source.Float("_RampTexSpeed", 0f)));
                }
            }

            var path = DawnFolder + "/Materials/" + source.id + ".mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(material, path);
                return material;
            }
            EditorUtility.CopySerialized(material, existing);
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(material);
            return existing;
        }

        private static void ConfigureDawnSurfaceLighting(Material material, ShimmerMaterial source)
        {
            material.SetVector("_AuthoredShadowBands", new Vector4(1f, source.Float("_FirstShadow", 0.51f),
                source.Float("_SecondShadow", 0.51f), source.Float("_SmoothFactor", 0.01f)));
            material.SetVector("_AuthoredSecondShadow", source.Color("_SecondShadowColor", Color.white));
            material.SetVector("_AuthoredReflectionTint", source.Color("_CubemapColor", Color.white));
            material.SetFloat("_RampReadsVertexRed",
                source.shader.Contains("_SKIN_VERTEX_COLOR", StringComparison.Ordinal) ? 1f : 0f);
            material.SetVector("_AuthoredSpecular", new Vector4(source.Float("_SpecularIntensity", 0f),
                source.Float("_SpecularShiness", 5f), source.Float("_SpecularSmoothFactor", 0.001f), 0f));
            material.SetVector("_AuthoredSpecularTint", source.Color("_SpecularColor", Color.white));
            if (source.Float("IF_SKIN", 0f) > 0f && !source.shader.Contains("_MUTLI_CHANEL_SKIN", StringComparison.Ordinal))
            {
                var ramp = source.Color("_SkinColor", Color.white) * source.Float("_SkinIntensity", 1f);
                ramp.a = source.Float("_SkinRate", 0f);
                material.SetVector("_AuthoredSingleRamp", ramp);
                material.SetFloat("_SurfaceRampStrength", 0f);
            }

            var matCap = material.GetVector("_MatCapParams");
            matCap.w = source.Float("IF_USE_MATCAP_ALPHA", 0f);
            material.SetVector("_MatCapParams", matCap);
        }

        private static void ConfigureDawnSheerFabric(Material material, ShimmerMaterial source,
            IReadOnlyDictionary<string, ShimmerMaterial> sourceMaterials, string part)
        {
            var inside = part == "Alpha06";
            var overlay = sourceMaterials[DawnModel + (part == "Alpha05" ? "Alpha05SK" : "Alpha04SK")];
            var pearl = sourceMaterials[DawnModel + "Alpha05SK"];
            SetShimmerTexture(material, overlay, "_DetailMap", "_MaskTex", DawnFolder);
            SetShimmerTexture(material, pearl, "_SheerPearlRamp", "_RampTex", DawnFolder);
            material.SetFloat("_SheerFoldMask", inside ? 0.42f : 0.88f);
            material.SetVector("_SheerFabric", inside
                ? new Vector4(0.44f, 0.22f, 0.25f, 0.60f)
                : new Vector4(0.72f, 0.47f, 0.36f, 0.78f));
            material.SetFloat("_BumpScale", source.Float("_BumpScale", 1f));
            if (part == "Alpha05")
                material.SetFloat("_MatCapStrength", 0.39f);
        }

        private static void ConfigureDawnFaceAndHair(Material material, ShimmerMaterial source, string part)
        {
            material.renderQueue = source.queue;
            material.SetFloat("_OutlineType", 0f);
            material.SetColor("_Color", source.Color("_AlbedoColor", Color.white));
            SetShimmerTexture(material, source, "_PGRFaceRamp", "_SkinRamp", DawnFolder);
            SetShimmerTexture(material, source, "_LightMapTex", "_MaskTex", DawnFolder);
            material.SetFloat("_PGRLightMapUseUv2", source.shader.Contains("_MASK_UV2") ? 1f : 0f);
            if (part == "Eye")
            {
                material.SetFloat("_AlphaHighlight", 0f);
                material.SetColor("_Color", new Color(0.93f, 0.96f, 0.97f));
            }
            if (part == "Body")
            {
                material.SetFloat("_UseBumpMap", 1f);
                material.SetFloat("_BumpScale", 0.20f);
                material.SetFloat("_PGRClothShadowWidth", 0.60f);
                material.SetFloat("_PGRClothAOFloor", 0.95f);
                material.SetVector("_PGRSurfaceLighting", new Vector4(0.18f, 0.045f, 0.003f, 22f));
                material.SetFloat("_PGRBodyRampStrength", source.Float("_SkinRate", 0.30f) * 0.69f);
                material.SetFloat("_PGRBodyRampSpread", 0.16f);
                material.SetColor("_PGRDiffuseTint", new Color(1.025f, 1.036f, 1.020f));
                material.SetColor("_FirstShadowMultColor", new Color(0.94f, 0.89f, 0.87f));
                material.SetColor("_CoolShadowMultColor", new Color(0.91f, 0.88f, 0.90f));
                SetShimmerTexture(material, source, "_PGRReflectionCube", "_CubeMap", DawnFolder);
                SetShimmerTexture(material, source, "_PGRReflectionMask", "_PBRMask", DawnFolder);
                material.SetFloat("_PGRReflectionMaskStrength", 1f);
                material.SetFloat("_PGRReflectionMip", Mathf.Lerp(2.25f, 4.8f, source.Float("_Roughness", 1f)));
                material.SetFloat("_PGRMetallic", 0.27f);
                var reflection = source.Color("_CubemapColor", Color.white);
                reflection.a = 0.15f * source.Float("_CubemapIntensity", 1f);
                material.SetColor("_PGRReflectionColor", reflection);
            }
            if (part == "Face")
            {
                material.SetColor("_PGRFaceTint", new Color(1.119f, 1.114f, 1.042f));
                material.SetFloat("_EnvironmentLightingStrength", 0.05f);
                material.SetFloat("_PGRFaceRampStrength", source.Float("_SkinRate", 0.25f));
                material.SetFloat("_PGRFaceNormalFromMask", 0.18f);
                SetShimmerTexture(material, source, "_PGRMatCap", "_MatCapTex", DawnFolder);
                material.SetVector("_PGRMatCapParams", DawnMatCapParameters(source));
                material.SetFloat("_PGRMatCapStrength", 0.22f);
            }
            if (part is "Hair01" or "Hair02")
            {
                var fringe = part == "Hair01";
                material.SetColor("_PGRDiffuseTint", fringe
                    ? new Color(0.978f, 1.00f, 1.045f) : new Color(0.99f, 1.008f, 1.045f));
                material.SetFloat("_HairHETStrength", 0f);
                material.SetVector("_PGRHairRamp", Vector4.zero);
                // Hair01AO stores the small painted highlights in red (0..24/255).
                // Green describes the much broader strand relief. Hair02HEAO has no red.
                material.SetVector("_PGRHairHighlightChannels", fringe
                    ? new Vector4(8.5f, 0.54f, 0f, 1f) : new Vector4(0f, 1f, 0f, 1f));
                material.SetFloat("_PGRHairHighlightMask", fringe ? 0.92f : 0.94f);
                material.SetVector("_PGRHairStrandLighting", fringe
                    ? new Vector4(0.19f, 0.39f, source.Float("_FirstShadow", 0.51f), 0.12f)
                    : new Vector4(0.14f, 0.34f, source.Float("_FirstShadow", 0.51f), 0.14f));
                var sheen = source.Color("_SpecularColor", Color.white);
                sheen.a = fringe ? source.Float("_SpecularIntensity", 0.6f) * 0.13f : 0.054f;
                material.SetColor("_PGRHairSheen", sheen);
                if (fringe)
                {
                    SetShimmerTexture(material, source, "_PGRMatCap", "_MatCapTex", DawnFolder);
                    material.SetVector("_PGRMatCapParams", DawnMatCapParameters(source));
                    material.SetFloat("_PGRMatCapStrength", 0.31f);
                }
                else
                {
                    var glow = source.Color("_EmissionColor", Color.white);
                    glow.a = source.Float("_EmissionIntensity", 0f) * 0.34f;
                    material.SetColor("_PGRHairEmission", glow);
                    // HEAO alpha is also the original strand-by-strand tip gradient.
                    // Add a neutral pearl lift only at its bright end, not a new shine band.
                    material.SetFloat("_PGRHairPearlTip", 0.24f);
                }
            }
        }

        private static Vector4 DawnMatCapParameters(ShimmerMaterial source) => new Vector4(
            source.Float("_MatCapYScale", 0f), source.Float("_MatcapMask", 1f),
            source.Float("_MapCapShadowStrength", 0f), 1f);
    }
}
