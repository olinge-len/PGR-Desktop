using System;
using System.IO;
using System.Linq;
using PGRDesktop.Characters;
using PGRDesktop.Scenes;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PGRDesktop.Editor
{
    public static partial class ContentBuilder
    {
        private const string RadianceFolder = "Assets/Content/Private/Characters/PyroathRadiance";
        private const string RadianceModel = "R6LuxiyaMd019011";
        private const string RadiancePrefab = RadianceFolder + "/" + RadianceModel + ".prefab";
        private const string SharedLobbyFolder = PyroathFolder + "/Resources/PyroathLobby";

        [MenuItem("PGR Desktop/Build Pyroath Radiance")]
        public static void BuildPyroathRadiance()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CharacterThumbnailBuilder.CatalogPath);
            var definition = catalog != null ? catalog.Get(PyroathId) : null;
            if (definition == null)
                throw new InvalidOperationException("Build the Pyroath character catalog first.");

            var data = JsonUtility.FromJson<RadianceSource>(LoadRadiance<TextAsset>("source.json").text);
            foreach (var texture in data.textures)
                ConfigureShimmerTexture(texture, RadianceFolder);
            EnsureFolder(RadianceFolder + "/Materials");
            EnsureFolder(RadianceFolder + "/Effects");
            var materials = data.materials.ToDictionary(item => item.id, BuildRadianceMaterial);
            var effects = data.effects.ToDictionary(effect => effect.label, effect => BuildPyroathEffect(effect, RadianceFolder));
            var root = CreateShimmerModel(data.character, materials, RadianceFolder);
            try
            {
                var head = FindSelenaNode(root, "Bip001Head");
                var face = root.transform.Find("R6LuxiyaMd010011Face");
                var hair = root.transform.Find(RadianceModel + "Hair01");
                face.gameObject.AddComponent<FaceLightingBasis>().Configure(head, root.transform);
                ConfigureShimmerFringe(root, head, data.fringe, RadianceFolder, hair.name);

                var animator = root.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = BuildShimmerController(root.transform, RadianceFolder, "RadianceLobby");
                root.AddComponent<LobbyPerformance>().Configure(LobbyActions.All.Select(action =>
                    new LobbyPerformance.ActionBinding
                    {
                        Event = action.State,
                        State = action.State,
                        Label = action.Label,
                        Voice = LoadStagedAsset<AudioClip>(SharedLobbyFolder, "Voice/" + action.State + ".wav"),
                        CameraTrack = action.State is "BoardAct0201" or "BoardAct0203" or "BoardAct1006" or "BoardAct1007"
                            ? LoadStagedAsset<TextAsset>(SharedLobbyFolder, "Camera/" + action.State + ".json") : null
                    }).ToArray());

                var forearm = data.effects.Single(effect => effect.label == "forearm");
                PrefabUtility.InstantiatePrefab(effects[forearm.label], FindSelenaNode(root, forearm.mount));
                root.transform.SetPositionAndRotation(HomeStageController.CharacterPosition, HomeStageController.CharacterRotation);
                SetLayerRecursively(root, HomeStageController.CharacterLayer);
                if (PrefabUtility.SaveAsPrefabAsset(root, RadiancePrefab) == null)
                    throw new InvalidOperationException("Could not save the Radiance lobby prefab.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            ApplyRadianceSkin(definition);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void ApplyRadianceSkin(CharacterDefinition character)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RadiancePrefab);
            if (prefab == null)
                return;
            var id = LobbyActions.PyroathRadianceSkinId;
            var skin = new SkinDefinition(id, "光耀颂赞", prefab);
            var existing = character.Skins.FindIndex(item => item.Id == id);
            if (existing < 0)
                character.Skins.Add(skin);
            else
                character.Skins[existing] = skin;
        }

        private static T LoadRadiance<T>(string relative) where T : Object => LoadStagedAsset<T>(RadianceFolder, relative);

        private static Material BuildRadianceMaterial(ShimmerMaterial source)
        {
            var part = source.name.StartsWith(RadianceModel, StringComparison.Ordinal)
                ? source.name.Substring(RadianceModel.Length) : string.Empty;
            var sharedPart = part is "Face" or "Body" or "Eye" or "Hair01" or "Hair02";
            var effect = source.shader.StartsWith("XEffect/", StringComparison.Ordinal);
            var material = sharedPart
                ? new Material(LoadStagedAsset<Material>(PyroathMaterialFolder, "M_" + PyroathSharedPartPrefix + part + ".mat"))
                : new Material(Shader.Find(effect ? "PGRDesktop/Lobby Effect" : "PGRDesktop/Shimmer"));
            material.name = source.name;
            foreach (var slot in source.textures)
                if (material.HasProperty(slot.name))
                    SetShimmerTexture(material, source, slot.name, slot.name, RadianceFolder);

            if (sharedPart)
                ConfigureRadianceFaceAndHair(material, source, part);
            else if (effect)
                ConfigureRadianceEffectMaterial(material, source);
            else
                ConfigureRadianceSurface(material, source, part);

            var path = RadianceFolder + "/Materials/" + source.id + ".mat";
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

        private static void ConfigureRadianceFaceAndHair(Material material, ShimmerMaterial source, string part)
        {
            material.renderQueue = source.queue;
            material.SetFloat("_OutlineType", 0f);
            material.SetColor("_Color", source.Color("_AlbedoColor", Color.white));
            SetShimmerTexture(material, source, "_LightMapTex", "_MaskTex", RadianceFolder);
            material.SetFloat("_PGRLightMapUseUv2", source.shader.Contains("_MASK_UV2") ? 1f : 0f);
            SetShimmerTexture(material, source, "_PGRFaceRamp", "_SkinRamp", RadianceFolder);
            if (part is "Hair01" or "Hair02")
            {
                var fringe = part == "Hair01";
                material.SetFloat("_HairHETStrength", 0f);
                material.SetVector("_PGRHairRamp", SelenaHairRamp(source));
                material.SetColor("_PGRDiffuseTint", fringe ? new Color(0.94f, 0.96f, 1.01f) : new Color(0.87f, 0.93f, 1.02f));
                material.SetColor("_PGRHairSheen", new Color(0.34f, 0.38f, 0.47f, fringe ? 0.23f : 0.28f));
                material.SetFloat("_PGRHairHighlightMask", fringe ? 0.86f : 0.32f);
            }
            if (part == "Eye")
                material.SetFloat("_AlphaHighlight", 0f);
            if (part == "Body")
            {
                material.SetFloat("_UseBumpMap", 0f);
                material.SetFloat("_PGRClothShadowWidth", 0.55f);
                material.SetFloat("_PGRClothAOFloor", 0.94f);
                material.SetFloat("_PGRBodyRampStrength", source.Float("_SkinRate", 0.15f) * 0.75f);
                material.SetFloat("_PGRBodyRampSpread", 0.15f);
                material.SetColor("_FirstShadowMultColor", new Color(0.93f, 0.87f, 0.85f));
                material.SetColor("_CoolShadowMultColor", new Color(0.90f, 0.86f, 0.88f));
                material.SetVector("_PGRSurfaceLighting", new Vector4(0.14f, 0.045f, 0f, 22f));
            }
        }

        private static void ConfigureRadianceSurface(Material material, ShimmerMaterial source, string part)
        {
            ConfigurePyroathSurface(material, source);
            if (!source.shader.Contains("-_PBR"))
                return;

            // The original roughness and metal maps distinguish the woven panels from the trim.
            switch (part)
            {
                case "Upper":
                    material.SetFloat("_BumpScale", source.Float("_BumpScale", 1f) * 0.82f);
                    material.SetFloat("_ReflectionStrength", source.Float("_CubemapIntensity", 1f) * 0.59f);
                    material.SetVector("_SourceFabric", new Vector4(0.52f, 0.57f, 0.58f, 0.20f));
                    break;
                case "Down":
                    material.SetFloat("_BumpScale", source.Float("_BumpScale", 1f) * 0.78f);
                    material.SetFloat("_ReflectionStrength", source.Float("_CubemapIntensity", 1f) * 0.57f);
                    material.SetFloat("_MatCapStrength", 0.15f);
                    material.SetVector("_SourceFabric", new Vector4(0.59f, 0.67f, 0.70f, 0.22f));
                    break;
                case "Engine":
                    material.SetFloat("_ReflectionStrength", source.Float("_CubemapIntensity", 1f) * 0.61f);
                    break;
                case "Bead":
                    // Compensate for the source gem tint in our simpler MatCap blend.
                    material.SetColor("_Color", new Color(0.86f, 0.51f, 0.29f));
                    material.SetFloat("_MatCapStrength", 0.28f);
                    material.SetFloat("_SpecularStrength", 2.2f);
                    break;
            }
        }

        private static void ConfigurePyroathSurface(Material material, ShimmerMaterial source)
        {
            ConfigureShimmerLayer(material, source);
            if (!source.shader.Contains("-_PBR"))
                return;
            var cube = material.GetTexture("_CubeMap");
            material.SetVector("_SourcePbr", new Vector4(1f, source.Float("_AOScale", 1f),
                cube != null && cube.isDataSRGB ? 1f : 0f, source.Float("_EmissionBloomFactor", 0f)));
            material.SetVector("_SourceRampWeight", source.shader.Contains("_MUTLI_CHANEL_SKIN")
                ? source.Color("_MutliSkinRate", Color.clear) : Color.clear);
            material.SetVector("_SourceRampGain", source.Color("_MutliSkinIntensity", Color.white));
            material.SetVector("_SourceSpecularTint", source.Color("_PBRSpecularColor", Color.white));
            material.SetFloat("_BumpScale", source.Float("_BumpScale", 1f) * 0.66f);
            material.SetFloat("_ReflectionStrength", source.Float("_CubemapIntensity", 1f) * 0.70f);
            if (source.textures.Any(slot => slot.name == "_MatCapTex"))
            {
                material.SetFloat("_MatCapStrength", source.shader.Contains("_USE_MATCAP") ? 0.48f : 0.25f);
                material.SetVector("_MatCapParams", new Vector4(source.Float("_MatCapYScale", 0f),
                    source.Float("_MatcapMask", 1f), source.Float("_MapCapShadowStrength", 0f), 0f));
            }
            if (source.shader.Contains("_MUTLI_CHANEL_SHADOW_COLOR"))
            {
                var first = source.Color("_FirstShadowColor", Color.white).grayscale;
                material.SetVector("_SourceShadowChannels", new Vector4(first,
                    source.Color("_FirstShadowColor1", Color.white).grayscale,
                    source.Color("_FirstShadowColor2", Color.white).grayscale,
                    source.Color("_FirstShadowColor3", Color.white).grayscale));
                material.SetVector("_SourceShadowBand", new Vector4(source.Float("_FirstShadow", 0.51f),
                    source.Float("_SmoothFactor", 0.015f), first, 1f));
            }
        }

        private static void ConfigureRadianceEffectMaterial(Material material, ShimmerMaterial source)
        {
            material.renderQueue = source.queue;
            foreach (var parameter in source.floats)
                if (material.HasProperty(parameter.name))
                    material.SetFloat(parameter.name, parameter.value);
            foreach (var parameter in source.colors)
                if (material.HasProperty(parameter.name))
                    material.SetVector(parameter.name, parameter.value);
            material.SetFloat("_SecondStrength", source.textures.Any(slot => slot.name == "_SecondTex") ? 1f : 0f);
            material.SetFloat("_FlowStrength", source.textures.Any(slot => slot.name == "_FlowTex")
                ? source.Float("_FlowIntensity", 0f) : 0f);
            material.SetFloat("_RimStrength", source.keywords.Any(keyword => keyword.StartsWith("_RIM_", StringComparison.Ordinal)) ? 0.60f : 0f);
            if (!source.textures.Any(slot => slot.name == "_DissolutionTex"))
                material.SetFloat("_DissolutionThreshold", 1f);
        }

        private static GameObject BuildPyroathEffect(RadianceEffect source, string folder)
        {
            var template = LoadStagedAsset<TextAsset>(folder, source.template).text;
            foreach (var reference in source.references.OrderByDescending(item => item.marker.Length))
            {
                var guid = AssetDatabase.AssetPathToGUID(folder + "/" + reference.path);
                if (string.IsNullOrEmpty(guid))
                    throw new FileNotFoundException("Missing Pyroath effect asset.", reference.path);
                template = template.Replace(reference.marker, guid);
            }
            var relative = "Effects/" + source.label + ".prefab";
            var path = folder + "/" + relative;
            if (!File.Exists(path) || File.ReadAllText(path) != template)
            {
                File.WriteAllText(path, template);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return LoadStagedAsset<GameObject>(folder, relative);
        }

        [Serializable]
        private sealed class RadianceSource
        {
            public ShimmerModel character;
            public ShimmerFringe fringe;
            public ShimmerMaterial[] materials;
            public ShimmerTexture[] textures;
            public RadianceEffect[] effects;
        }

        [Serializable]
        private class RadianceEffect
        {
            public string label, mount, template;
            public ShimmerAssetReference[] references;
        }
    }
}
