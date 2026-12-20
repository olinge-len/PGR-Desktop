using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PGRDesktop.Characters;
using PGRDesktop.Scenes;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PGRDesktop.Editor
{
    public static partial class ContentBuilder
    {
        internal const string SelenaId = "selena-pianissimo";
        private const string SelenaFolder = "Assets/Content/Private/Characters/Selena";
        private const string SelenaPrefab = SelenaFolder + "/R5SailinnaMd010031.prefab";
        private const string YaoxianFolder = SelenaFolder + "/Yaoxian";
        private const string YaoxianPrefab = YaoxianFolder + "/Yaoxian.prefab";
        private const string XiguangFolder = SelenaFolder + "/Xiguang";
        private const string XiguangPrefab = XiguangFolder + "/Xiguang.prefab";

        [MenuItem("PGR Desktop/Build Selena Xiguang")]
        public static void BuildSelenaXiguang()
        {
            BuildSelenaPrefab(XiguangFolder, XiguangPrefab);
            SaveSelenaRoster();
        }
        [MenuItem("PGR Desktop/Build Selena Pianissimo")]
        public static void BuildSelena()
        {
            BuildSelenaPrefab(SelenaFolder, SelenaPrefab);
            SaveSelenaRoster();
        }

        [MenuItem("PGR Desktop/Build Selena Yaoxian")]
        public static void BuildSelenaYaoxian()
        {
            BuildSelenaPrefab(YaoxianFolder, YaoxianPrefab);
            SaveSelenaRoster();
        }

        public static void BuildSelenaYaoxianWindowsPreview()
        {
            BuildSelenaYaoxian();
            PGRDesktop.Build.WindowsModular();
        }

        [MenuItem("PGR Desktop/Refresh Selena Body Materials")]
        public static void RefreshSelenaBodyMaterials()
        {
            foreach (var (folder, name) in new[] {
                (SelenaFolder, "R5SailinnaMd010011Body"),
                (YaoxianFolder, "R5SailinnaMd019011Body"),
                (XiguangFolder, "R5SailinnaMd019271Body")
            })
            {
                var source = JsonUtility.FromJson<SelenaSource>(LoadSelena<TextAsset>("source.json", folder).text);
                CreateSelenaMaterial(source.materials.Single(material => material.name == name), folder);
            }
            AssetDatabase.SaveAssets();
        }

        private static void BuildSelenaPrefab(string folder, string prefab)
        {
            var data = JsonUtility.FromJson<SelenaSource>(LoadSelena<TextAsset>("source.json", folder).text);
            foreach (var texture in data.textures)
                ConfigureShimmerTexture(texture, folder, (folder == YaoxianFolder || folder == XiguangFolder) && texture.kind == "normal");
            EnsureFolder(folder + "/Materials");
            EnsureFolder(folder + "/Effects");
            var materials = data.materials.ToDictionary(item => item.id, item => CreateSelenaMaterial(item, folder));
            var objects = new Dictionary<string, Transform>();
            var root = CreateShimmerModel(data.character, materials, folder, objects);
            try
            {
                BuildSelenaAppearance(root, data, materials, objects, folder);
                var animator = root.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = BuildSelenaController(root.transform, folder);

                var effects = data.effects
                    .Where(item => string.IsNullOrEmpty(item.action) || LobbyActions.All.Any(action => action.State == item.action))
                    .ToLookup(item => item.action, item => BuildSelenaEffect(item, folder));
                var actions = LobbyActions.All.Select(action =>
                {
                    // These two desktop events use opposite native clip numbers on Selena.
                    var state = action.State switch
                    {
                        "BoardAct1005" => "BoardAct1007",
                        "BoardAct1007" => "BoardAct1005",
                        _ => action.State
                    };
                    return BuildSelenaAction(action.State, state, action.Label, effects, folder);
                }).ToArray();
                root.AddComponent<LobbyPerformance>().Configure(actions);

                var wrist = data.effects.Single(effect => string.IsNullOrEmpty(effect.action));
                var forearm = FindSelenaNode(root, wrist.mount);
                PrefabUtility.InstantiatePrefab(effects[string.Empty].Single().Prefab, forearm);
                root.transform.SetPositionAndRotation(HomeStageController.CharacterPosition, HomeStageController.CharacterRotation);
                SetLayerRecursively(root, HomeStageController.CharacterLayer);
                if (PrefabUtility.SaveAsPrefabAsset(root, prefab) == null)
                    throw new InvalidOperationException("Could not save the Selena lobby prefab.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

        }

        private static void SaveSelenaRoster()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CharacterThumbnailBuilder.CatalogPath)
                ?? throw new InvalidOperationException("Build the home catalog before building Selena.");
            ApplySelenaRoster(catalog);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            if (CharacterThumbnailBuilder.BuildAll(catalog, SelenaId).Count != catalog.Get(SelenaId).Skins.Count)
                throw new InvalidOperationException("Could not generate the Selena portrait.");
        }

        private static void ApplySelenaRoster(CharacterCatalog catalog)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SelenaPrefab);
            if (prefab == null)
                return;
            var skins = new List<SkinDefinition> { new SkinDefinition("default", "泛用式·终", prefab) };
            foreach (var (path, id, name, art) in new[]
            {
                (YaoxianPrefab, "yaoxian", "曜弦游吟", "Yaoxian"),
                (XiguangPrefab, "xiguang", "汐光曳影", "Xiguang")
            })
            {
                var optional = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (optional == null)
                    continue;
                var animator = optional.GetComponent<Animator>();
                var renderers = optional.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (animator == null || animator.runtimeAnimatorController == null ||
                    optional.GetComponent<LobbyPerformance>() == null || renderers.Length == 0 ||
                    renderers.Any(renderer => renderer.sharedMesh == null || renderer.sharedMaterials.Length == 0 ||
                        renderer.sharedMaterials.Any(material => material == null || !material.shader.isSupported)) ||
                    !renderers.Any(renderer => renderer.sharedMaterial.HasProperty("_PGRSceneLitTint")) ||
                    AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Content/Private/Shop/Resources/Shop/" + art + ".png") == null)
                    throw new InvalidOperationException(name + "缺少大厅动作、模型、材质、场景光照支持或商店展示图。");
                skins.Add(new SkinDefinition(id, name, optional));
            }
            var definition = new CharacterDefinition(SelenaId, "赛琳娜·希声", "default", string.Empty, skins);
            var existing = catalog.Characters.FindIndex(character => character != null && character.Id == SelenaId);
            if (existing < 0)
                catalog.Characters.Add(definition);
            else
                catalog.Characters[existing] = definition;
        }

        private static T LoadSelena<T>(string relative, string folder = SelenaFolder) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(folder + "/" + relative)
            ?? throw new FileNotFoundException("Missing Selena source asset.", relative);

        private static Transform FindSelenaNode(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Single(node => node.name == name);

        private static void CopySelenaTexture(Material material, ShimmerMaterial data, string property, string source, string folder)
        {
            var slot = data.textures.FirstOrDefault(item => item.name == source);
            if (slot == null)
                return;
            material.SetTexture(property, LoadSelena<Texture>(slot.path, folder));
            material.SetTextureScale(property, slot.scale);
            material.SetTextureOffset(property, slot.offset);
        }

        private static Material CreateSelenaMaterial(ShimmerMaterial data, string folder)
        {
            var yaoxian = folder == YaoxianFolder;
            var xiguang = folder == XiguangFolder;
            var prefix = xiguang ? "R5SailinnaMd019271" : yaoxian ? "R5SailinnaMd019011" : "R5SailinnaMd010011";
            var part = data.name.StartsWith(prefix, StringComparison.Ordinal) ? data.name.Substring(prefix.Length) : "";
            var primoPart = part switch { "Face" or "FaceEX" => "Face", "Body" => "Body", "Hair" or "HairEX" or "Hair01" or "Hair01EX" => "Hair01", "Eye" or "EyeEX" => "Eye", _ => null };
            var effect = data.shader.StartsWith("XEffect/", StringComparison.Ordinal);
            var shader = Shader.Find(effect ? "PGRDesktop/Lobby Effect" : "PGRDesktop/Shimmer");
            var configured = primoPart == null ? new Material(shader)
                : new Material(AssetDatabase.LoadAssetAtPath<Material>(PyroathMaterialFolder +
                    "/M_" + PyroathSharedPartPrefix + primoPart + ".mat"));
            configured.name = data.name;
            foreach (var slot in data.textures)
                if (configured.HasProperty(slot.name))
                    CopySelenaTexture(configured, data, slot.name, slot.name, folder);
            if (primoPart != null)
            {
                configured.renderQueue = data.queue;
                configured.SetFloat("_OutlineType", 0f);
                CopySelenaTexture(configured, data, "_LightMapTex", "_MaskTex", folder);
                configured.SetFloat("_PGRLightMapUseUv2", data.shader.Contains("_MASK_UV2") ? 1f : 0f);
                if (primoPart == "Face")
                {
                    CopySelenaTexture(configured, data, "_PGRFaceRamp", "_SkinRamp", folder);
                    configured.SetFloat("_PGRFaceRampStrength", data.textures.Any(slot => slot.name == "_SkinRamp") ? 0.23f : 0f);
                    configured.SetFloat("_PGRFaceNormalFromMask", 0.72f);
                    configured.SetColor("_PGRFaceTint", xiguang
                        ? new Color(0.951f, 0.978f, 1.012f)
                        : new Color(0.985f, 0.990f, 1.004f));
                    configured.SetVector("_PGRFaceDetail", new Vector4(0f, 0.14f, 1f, 0.25f));
                    configured.SetVector("_PGRFaceOutlineCutout", Vector4.zero);
                }
                if (primoPart == "Body")
                {
                    CopySelenaTexture(configured, data, "_PGRFaceRamp", "_SkinRamp", folder);
                    // Only the bare-skin atlas uses this curve. Armor, fabric and face
                    // have their own materials and keep the original shadow treatment.
                    configured.SetFloat("_LightArea", data.Float("_FirstShadow", 0.51f) + 0.06f);
                    configured.SetFloat("_PGRClothShadowWidth", xiguang ? 0.51f : 0.56f);
                    configured.SetFloat("_PGRClothAOFloor", 0.92f);
                    configured.SetFloat("_BumpScale", configured.GetFloat("_BumpScale") * 0.65f);
                    configured.SetFloat("_PGRBodyRampSpread", yaoxian ? 0.15f : 0.12f);
                    configured.SetFloat("_PGRBodyRampStrength", data.Float("_SkinRate", 0.15f) * 0.72f);
                    foreach (var shadow in new[] { "_FirstShadowMultColor", "_CoolShadowMultColor" })
                        configured.SetColor(shadow, Color.Lerp(configured.GetColor(shadow), Color.white, 0.22f));
                    configured.SetColor("_PGRDiffuseTint", xiguang ? new Color(0.929f, 0.976f, 1.013f)
                        : yaoxian ? Color.white : new Color(0.892f, 0.999f, 1.049f));
                    configured.SetVector("_PGRSurfaceLighting", xiguang
                        ? new Vector4(0.19f, 0.06f, 0.004f, 16f)
                        : new Vector4(0.14f, 0.05f, 0.006f, 22f));
                }
                if (primoPart == "Hair01")
                {
                    configured.SetFloat("_HairHETStrength", 0f);
                    CopySelenaTexture(configured, data, "_PGRFaceRamp", "_SkinRamp", folder);
                    configured.SetVector("_PGRHairRamp", SelenaHairRamp(data));
                    CopySelenaTexture(configured, data, "_PGRMatCap", "_MatCapTex", folder);
                    configured.SetFloat("_PGRMatCapStrength", data.shader.Contains("_USE_MATCAP") ? 0.40f : 0f);
                    configured.SetVector("_PGRMatCapParams", new Vector4(data.Float("_MatCapYScale", 0f),
                        data.Float("_MatcapMask", 0f), data.Float("_MapCapShadowStrength", 0f), 0f));
                    configured.SetColor("_PGRMatCapEmission", Color.clear);
                    configured.SetColor("_PGRDiffuseTint", yaoxian ? Color.white : new Color(0.94f, 1.01f, 1.05f));
                    configured.SetColor("_PGRHairSheen", new Color(0.27f, 0.36f, 0.44f, 0.43f));
                    if (yaoxian)
                    {
                        // HEAO.G is flat; diffuse alpha carries the authored strand shadow.
                        configured.SetVector("_PGRHairStrandLighting", new Vector4(0.29f, 0.12f,
                            data.Float("_FirstShadow", 0.48f), 0.075f));
                        configured.SetColor("_PGRDiffuseTint", new Color(0.94f, 0.98f, 1.015f));
                        var sheen = data.Color("_SpecularColor", Color.white);
                        sheen.a = data.Float("_SpecularIntensity", 10f) * 0.0105f;
                        configured.SetColor("_PGRHairSheen", sheen);
                        configured.SetFloat("_PGRHairHighlightMask", 1f);
                        configured.SetVector("_PGRHairHighlightChannels", new Vector4(0f, 0f, 1f, 1f));
                    }
                    if (xiguang)
                    {
                        configured.SetColor("_PGRDiffuseTint", Color.white);
                        configured.SetVector("_PGRHairStrandLighting", new Vector4(0.26f, 0.12f,
                            data.Float("_FirstShadow", 0.48f), 0.065f));
                        var sheen = data.Color("_SpecularColor", new Color(0.36f, 0.47f, 0.68f));
                        sheen.a = Mathf.Clamp(data.Float("_SpecularIntensity", 3f) * 0.04f, 0f, 0.24f);
                        configured.SetColor("_PGRHairSheen", sheen);
                        configured.SetFloat("_PGRHairHighlightMask", 1f);
                        configured.SetVector("_PGRHairHighlightChannels", new Vector4(0f, 0f, 1f, 1f));
                    }
                }
            }
            else if (effect)
            {
                foreach (var parameter in data.floats)
                    if (configured.HasProperty(parameter.name))
                        configured.SetFloat(parameter.name, parameter.value);
                foreach (var parameter in data.colors)
                    if (configured.HasProperty(parameter.name))
                        configured.SetColor(parameter.name, parameter.value);
                var dissolve = data.keywords.Contains("_DISSOLUTION") || data.textures.Any(item => item.name == "_DissolutionTex");
                if (!dissolve)
                    configured.SetFloat("_DissolutionThreshold", 1f);
                configured.SetFloat("_SecondStrength", data.textures.Any(item => item.name == "_SecondTex") ? 1f : 0f);
                configured.SetFloat("_FlowStrength", data.textures.Any(item => item.name == "_FlowTex")
                    ? data.Float("_FlowIntensity", 0f) : 0f);
                if (data.shader == "XEffect/Effect" && data.Color("_RimColor", Color.clear).a > 0f)
                    configured.SetFloat("_RimStrength", 0.6f);
                if (dissolve)
                {
                    var edge = data.Color("_DissolutionColor", Color.clear);
                    edge.a *= Mathf.Min(1f, data.Float("_DissolutionColorIntensity", 1f));
                    configured.SetColor("_DissolveEdge", edge);
                }
                configured.renderQueue = data.queue;
            }
            else
            {
                ConfigureShimmerLayer(configured, data);
                configured.SetFloat("_HasClothDetail", data.shader.Contains("_ALBEDO_DETAIL") ? 1f : 0f);
                if (part is "Hair02" or "Hair02EX")
                    configured.SetVector("_SourceHairRamp", SelenaHairRamp(data));
                if (data.shader == "XCharacter/CharacterSparkle")
                    configured.renderQueue = 3015;
                else if (data.queue < 0)
                    configured.renderQueue = 2000;
                if (data.textures.Any(item => item.name == "_EmissionFlowMap"))
                    configured.SetColor("_EmissionColor", data.Color("_EmissionColor", Color.white));
                if (part is "Upper" or "Down" or "Alpha" || (yaoxian && data.shader.Contains("-_PBR")))
                {
                    var transparent = part is "Alpha" or "AlphaEX";
                    // Upper's source cubemap is linear, while the DDS importer samples its RGB as sRGB.
                    var cube = configured.GetTexture("_CubeMap");
                    var decodeCube = !yaoxian && part == "Upper" && cube != null && cube.isDataSRGB ? 1f : 0f;
                    var pbrWeight = yaoxian && !data.shader.Contains("-_PBR") ? 0f : transparent ? 0.55f : 1f;
                    configured.SetVector("_SourcePbr", new Vector4(pbrWeight,
                        data.Float("_AOScale", 1f), decodeCube, transparent ? 0f : data.Float("_EmissionBloomFactor", 0f)));
                    configured.SetVector("_SourceRampWeight", transparent ? Color.clear : data.Color("_MutliSkinRate", Color.clear));
                    configured.SetVector("_SourceRampGain", data.Color("_MutliSkinIntensity", Color.white));
                    var specular = data.Color("_PBRSpecularColor", Color.white);
                    if (!yaoxian && part != "Down")
                        specular *= new Color(0.98f, 1.09f, 0.99f, 1f);
                    configured.SetVector("_SourceSpecularTint", specular);
                    configured.SetVector("_SourceMetalBalance", yaoxian ? new Vector4(0.93f, 1f, 1f, 0.91f) : part switch
                    {
                        "Upper" => new Vector4(0.95f, 1.54f, 0.86f, 0.92f),
                        "Down" => new Vector4(1.08f, 1.12f, 0.92f, 0.97f),
                        _ => new Vector4(1f, 1.45f, 0.88f, 1f)
                    });
                    configured.SetFloat("_BumpScale", data.Float("_BumpScale", 1f) * (yaoxian ? 1f : part == "Upper" ? 0.64f : 0.76f));
                    configured.SetFloat("_ReflectionStrength", data.Float("_CubemapIntensity", 1f) * 0.70f);
                    if (yaoxian && (part is "Upper" or "Down"))
                    {
                        var upper = part == "Upper";
                        // The rough dyed panels and polished trim share an atlas.
                        configured.SetVector("_SourceFabric", upper
                            ? new Vector4(0.66f, 0.71f, 0.79f, 0.19f)
                            : new Vector4(0.64f, 0.69f, 0.77f, 0.21f));
                        configured.SetFloat("_SourceFabricFill", upper ? 0.44f : 0.38f);
                        configured.SetVector("_GarmentFinish", new Vector4(0f, 0f, 0.18f, 0f));
                    }
                    if (yaoxian && part == "Alpha")
                    {
                        var dye = configured.GetColor("_Color");
                        configured.SetColor("_Color", dye * new Color(0.88f, 0.92f, 0.98f, 1f));
                    }
                    configured.SetColor("_EmissionColor", data.Color("_EmissionColor", Color.white));
                    if (transparent)
                        configured.SetFloat("_EmissionIntensity", data.Float("_EmissionIntensity", 0f) * 0.60f);
                    if (part == "Upper" || (yaoxian && part == "Down"))
                    {
                        // The source uses UV1.w for shadow bands and UV1.z for the ramp.
                        var first = data.Color("_FirstShadowColor", Color.white);
                        var shadow = new Vector4(first.grayscale, data.Color("_FirstShadowColor1", Color.white).grayscale,
                            data.Color("_FirstShadowColor2", Color.white).grayscale,
                            data.Color("_FirstShadowColor3", Color.white).grayscale);
                        configured.SetVector("_SourceShadowChannels", shadow);
                        configured.SetVector("_SourceShadowBand", new Vector4(
                            data.Float("_FirstShadow", 0.51f), data.Float("_SmoothFactor", 0.015f), first.grayscale, 1f));
                    }
                }
                if (xiguang)
                    ConfigureXiguangSurface(configured, data, part);
                if ((yaoxian || xiguang) && data.shader.Contains("-_CHAR_SHADOWMAP"))
                    ConfigureDawnSurfaceLighting(configured, data);
                if (yaoxian && data.shader == "XCharacter/Outline" && data.keywords.Contains("_MULTI_OUTLINE_COLOR"))
                {
                    configured.SetFloat("_FabricOutline", 1f);
                    for (var index = 2; index <= 5; index++)
                    {
                        var property = "_OutlineColor" + index;
                        configured.SetColor(property, data.Color(property, configured.GetColor("_OutlineColor")));
                    }
                }
                if (part is "UpperOL" or "DownOL")
                {
                    var outline = configured.GetColor("_OutlineColor");
                    outline.a *= 0.68f;
                    configured.SetColor("_OutlineColor", outline);
                }
                if (data.shader.Contains("_ALPHATEST_ON"))
                {
                    configured.SetFloat("_UseAlpha", 1f);
                    configured.SetFloat("_Cutoff", data.Float("_Cutoff", 0.5f));
                }
            }

            return SaveSelenaMaterial(configured, data.id, folder);
        }

        private static Vector4 SelenaHairRamp(ShimmerMaterial data) => new Vector4(
            data.Float("_SkinRate", 0f) * data.Float("IF_SKIN", 0f), data.Float("_SkinIntensity", 1f),
            data.Float("_FirstShadow", 0.48f), data.Float("IF_MAIN_ALPHA_FOR_SHADOWMASK", 0f));

        private static void ConfigureXiguangSurface(Material material, ShimmerMaterial data, string part)
        {
            if (!data.shader.Contains("XCharacter/Character-Variant", StringComparison.Ordinal))
                return;
            var sheer = data.shader.Contains("_ALPHABLEND_ON", StringComparison.Ordinal);
            var metal = part == "Metal";
            var hair = part.StartsWith("Hair02", StringComparison.Ordinal);
            // Upper and Down contain the dark woven panels. The separate Alpha
            // layers are the veil; don't apply the same dye or gloss to both.
            var garment = part.StartsWith("Upper", StringComparison.Ordinal) ||
                          part.StartsWith("Down", StringComparison.Ordinal);
            var veil = sheer && part.StartsWith("Alpha", StringComparison.Ordinal);
            var hasPackedPbr = data.textures.Any(slot => slot.name == "_PBRMask");
            if (data.shader.Contains("_ALPHACLIP", StringComparison.Ordinal))
            {
                material.SetFloat("_UseAlpha", 1f);
                material.SetFloat("_Cutoff", data.Float("_Cutoff", 0f));
            }
            material.SetFloat("_BumpScale", data.Float("_BumpScale", 1f) *
                (veil ? 0.58f : garment ? 0.96f : sheer ? 0.72f : 0.90f));
            if (hasPackedPbr)
            {
                var cube = material.GetTexture("_CubeMap");
                material.SetVector("_SourcePbr", new Vector4(garment ? 0.78f : sheer ? 0.62f : 1f,
                    data.Float("_AOScale", 1f), cube != null && cube.isDataSRGB ? 1f : 0f,
                    data.Float("_EmissionBloomFactor", 0f)));
                material.SetVector("_SourceRampWeight", data.Color("_MutliSkinRate", Color.clear));
                material.SetVector("_SourceRampGain", data.Color("_MutliSkinIntensity", Color.white));
                material.SetVector("_SourceSpecularTint", data.Color("_PBRSpecularColor", Color.white));
                material.SetVector("_SourceMetalBalance", metal
                    ? new Vector4(0.90f, 1.23f, 0.85f, 0.96f)
                    : new Vector4(0.94f, 0.80f, 0.94f, 1f));
            }
            material.SetFloat("_ReflectionStrength", data.Float("_CubemapIntensity", 1f) *
                (metal ? 0.79f : garment ? 0.36f : veil ? 0.39f : sheer ? 0.50f : 0.44f));
            if (garment)
            {
                material.SetFloat("_FabricDiffuseFill", 0f);
                material.SetVector("_SourceFabric", new Vector4(0.92f, 0.97f, 1.02f, 0.14f));
                material.SetFloat("_SourceFabricFill", 0.61f);
                material.SetVector("_GarmentFinish", new Vector4(0.17f, 0.11f, 0f, 0.32f));
                material.SetFloat("_SpecularStrength", material.GetFloat("_SpecularStrength") * 0.78f);
            }
            else if (veil)
            {
                material.SetFloat("_FabricDiffuseFill", 0.13f);
                material.SetVector("_SheerFabric", new Vector4(0.21f, 0.16f, 0.12f, 0.10f));
                material.SetFloat("_SpecularStrength", material.GetFloat("_SpecularStrength") * 0.70f);
            }
            if (hair)
                material.SetVector("_SourceHairRamp", SelenaHairRamp(data));
            if (data.textures.Any(slot => slot.name == "_EmissionFlowMap"))
            {
                var speed = data.Color("_FlowSpeed", Color.clear);
                material.SetVector("_EmissionScroll", new Vector4(speed.r, speed.g, 1f, 0f));
                material.SetFloat("_EmissionIntensity", data.Float("_EmissionIntensity", 0f) * (hair ? 0.09f : 0.20f));
                if ((veil || garment) && (Mathf.Abs(speed.r) + Mathf.Abs(speed.g) + Mathf.Abs(speed.b) + Mathf.Abs(speed.a) > 0.001f))
                {
                    material.SetVector("_ClothWaterSpeed", speed);
                    material.SetVector("_ClothWater", new Vector4(
                        Mathf.Clamp(data.Float("_FlowIntensity", 0.5f), 0f, 1.1f) * (veil ? 0.30f : 0.21f),
                        data.Float("_FlowCutMaskThreshold", 0.01f), 0f, 0f));
                    material.SetFloat("_EmissionIntensity", 0f);
                }
            }
        }

        private static Material SaveSelenaMaterial(Material material, string id, string folder)
        {
            var path = folder + "/Materials/" + id + ".mat";
            var prior = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (prior == null)
            {
                AssetDatabase.CreateAsset(material, path);
                return material;
            }
            EditorUtility.CopySerialized(material, prior);
            EditorUtility.SetDirty(prior);
            Object.DestroyImmediate(material);
            return prior;
        }

        private static void BuildSelenaAppearance(GameObject root, SelenaSource data,
            Dictionary<string, Material> materials, Dictionary<string, Transform> objects, string folder)
        {
            var head = FindSelenaNode(root, "Bip001Head");
            var face = root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(renderer => renderer.name.EndsWith("Face", StringComparison.Ordinal)).transform;
            face.gameObject.AddComponent<FaceLightingBasis>().Configure(head, root.transform);
            foreach (var source in data.fringe)
            {
                var hair = objects[source.renderer].GetComponent<SkinnedMeshRenderer>();
                var authored = materials[source.material];
                var close = new Material(hair.sharedMaterial) { name = hair.name + "HET", renderQueue = authored.renderQueue };
                close.SetTexture("_HairHETTex", authored.mainTexture);
                close.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                close.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                var material = SaveSelenaMaterial(close, hair.name + "HET", folder);
                var masks = Array.ConvertAll(source.masks, path => LoadSelena<Texture2D>(path, folder));
                var renderers = Array.ConvertAll(source.maskRenderers,
                    key => objects[key].GetComponent<SkinnedMeshRenderer>());
                root.AddComponent<ShimmerFringeTransparency>().Configure(head, hair, material, renderers, masks, source.fadeDistance);
            }
        }

        private static AnimatorController BuildSelenaController(Transform root, string folder)
        {
            var path = folder + "/SelenaDisplay.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
                ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            if (controller.layers.Length == 0)
                controller.AddLayer("Base Layer");
            var machine = controller.layers[0].stateMachine;
            var idle = SetShimmerState(machine, LobbyActions.IdleState,
                PrepareSelenaClip(root, "StandAct0101", true, folder), null, new Vector3(250, 50));
            var display = machine.states.FirstOrDefault(child => child.state.name == "UiStand1").state;
            if (display != null)
                machine.RemoveState(display);
            var states = LobbyActions.All.Select(action => action.State).ToArray();
            for (var index = 0; index < states.Length; index++)
                SetShimmerState(machine, states[index], PrepareSelenaClip(root, states[index], false, folder), idle,
                    new Vector3(490 + 230 * (index / 5), 65 * (index % 5 + 1)));
            return controller;
        }

        private static AnimationClip PrepareSelenaClip(Transform root, string name, bool loop, string folder)
        {
            var clip = LoadSelena<AnimationClip>("Animations/" + name + ".anim", folder);
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            PreparePyroathDisplayCurves(root, clip);
            clip.EnsureQuaternionContinuity();
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static LobbyPerformance.ActionBinding BuildSelenaAction(string lobbyEvent, string state, string label,
            ILookup<string, (GameObject Prefab, SelenaEffect Source)> effects, string folder)
        {
            var binding = new LobbyPerformance.ActionBinding
            {
                Event = lobbyEvent,
                State = state,
                Label = label,
                Voice = LoadSelena<AudioClip>("Voice/" + state + ".wav")
            };
            var props = effects[state].Select(effect =>
            {
                var motion = LoadSelena<AnimationClip>("Animations/" + effect.Source.clip + ".anim", folder);
                // Player sampling of a standalone prop uses the legacy clip path.
                motion.legacy = true;
                foreach (var track in AnimationUtility.GetCurveBindings(motion))
                {
                    if (track.type != typeof(Transform))
                        continue;
                    var curve = AnimationUtility.GetEditorCurve(motion, track);
                    if (FlattenNonFiniteTangents(curve))
                        AnimationUtility.SetEditorCurve(motion, track, curve);
                }
                motion.EnsureQuaternionContinuity();
                EditorUtility.SetDirty(motion);
                return new LobbyPerformance.EffectBinding { Prefab = effect.Prefab, Mount = effect.Source.mount, Motion = motion };
            }).ToArray();
            if (props.Length != 0)
            {
                binding.Effect = props[0].Prefab;
                binding.Mount = props[0].Mount;
                binding.EffectMotion = props[0].Motion;
                binding.AdditionalEffects = props.Skip(1).ToArray();
            }
            if (state is "BoardAct1004" or "BoardAct1005" or "BoardAct1006")
                binding.CameraTrack = LoadSelena<TextAsset>("Camera/" + state + ".json", folder);
            return binding;
        }

        private static (GameObject Prefab, SelenaEffect Source) BuildSelenaEffect(SelenaEffect source, string folder)
        {
            var template = LoadSelena<TextAsset>(source.template, folder).text;
            foreach (var reference in source.references.OrderByDescending(item => item.marker.Length))
            {
                var guid = AssetDatabase.AssetPathToGUID(folder + "/" + reference.path);
                if (string.IsNullOrEmpty(guid))
                    throw new FileNotFoundException("Missing Selena effect asset.", reference.path);
                template = template.Replace(reference.marker, guid);
            }
            var relative = "Effects/" + source.label + ".prefab";
            var path = folder + "/" + relative;
            if (!File.Exists(path) || File.ReadAllText(path) != template)
            {
                File.WriteAllText(path, template);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return (LoadSelena<GameObject>(relative, folder), source);
        }

        [Serializable]
        private sealed class SelenaSource
        {
            public ShimmerModel character;
            public SelenaFringe[] fringe;
            public SelenaEffect[] effects;
            public ShimmerMaterial[] materials;
            public ShimmerTexture[] textures;
        }

        [Serializable]
        private sealed class SelenaFringe
        {
            public string material, renderer;
            public string[] maskRenderers, masks;
            public float fadeDistance;
        }

        [Serializable]
        private sealed class SelenaEffect
        {
            public string label, action, mount, template, clip;
            public ShimmerAssetReference[] references;
        }
    }
}

