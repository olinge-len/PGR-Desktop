using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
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
        internal const string AlphaNimianId = "alpha-nimian";
        private const string AlphaNimianFolder = "Assets/Content/Private/Characters/AlphaNimian";
        private const string AlphaNimianPrefab = AlphaNimianFolder + "/R7LuxiyaMd010031.prefab";
        private const string AlphaNimianResource = "Resources/Lobby/alpha-nimian/";
        private static readonly string[] AlphaCameraStates =
        {
            "BoardAct0201", "BoardAct0203", "BoardAct1001", "BoardAct1004", "BoardAct1006", "BoardAct1007"
        };
        // XObjectContainer's Onijinka tag is the transformed (EX) form. The
        // common Alpha02/03/05/shade shells are not part of either form tag
        // and must stay visible in the normal lobby; hiding them loses the
        // black chest/neck armor from the reference.
        private static readonly string[] AlphaNimianOnijinkaParts =
        {
            "R7LuxiyaMd010011AlphaEX", "R7LuxiyaMd010011Alpha01EX", "R7LuxiyaMd010011Alpha04EX",
            "R7LuxiyaMd010011BodyEX01", "R7LuxiyaMd010011BodyEX02", "R7LuxiyaMd010011Down01EX",
            "R7LuxiyaMd010011EyeEX", "R7LuxiyaMd010011FaceEX", "R7LuxiyaMd010011Hair01EX",
            "R7LuxiyaMd010011Hair02EX", "R7LuxiyaMd010011Upper01EX", "R7LuxiyaMd010011Upper03EX",
            "R7LuxiyaMd010011Upper04EX", "R7LuxiyaMd010021Alpha01EX", "R7LuxiyaMd010031DownEX",
            "R7LuxiyaMd010031Upper02EX"
        };

        [MenuItem("PGR Desktop/Build Alpha Nimian")]
        public static void BuildAlphaNimian()
        {
            var data = JsonUtility.FromJson<AlphaNimianSource>(
                LoadStagedAsset<TextAsset>(AlphaNimianFolder, "source.json").text);
            foreach (var action in LobbyActions.All)
                LoadStagedAsset<AudioClip>(AlphaNimianFolder, AlphaNimianResource + "Sfx/" + action.State + ".wav");
            foreach (var texture in data.textures)
                ConfigureShimmerTexture(texture, AlphaNimianFolder, filterDistantDetail:
                    texture.kind == "normal" || texture.path.Contains("Hair0", StringComparison.Ordinal));
            EnsureFolder(AlphaNimianFolder + "/Materials");
            EnsureFolder(AlphaNimianFolder + "/Effects");
            var materials = data.materials.ToDictionary(item => item.id, BuildAlphaNimianMaterial);
            var builtEffects = data.effects
                .Where(item => item.label is "wrist" or "gift" or "xiaosan" or "absence-prop" or "pingban")
                .ToDictionary(item => item.label, item => BuildPyroathEffect(
                    new RadianceEffect
                    {
                        label = item.label, mount = item.mount, template = item.template,
                        references = item.references
                    }, AlphaNimianFolder));
            var root = CreateShimmerModel(data.character, materials, AlphaNimianFolder);
            try
            {
                var onijinkaParts = new HashSet<string>(AlphaNimianOnijinkaParts, StringComparer.Ordinal);
                foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (onijinkaParts.Contains(renderer.name))
                        renderer.gameObject.SetActive(false);
                // The extra ribbon mesh uses an EffectCharacter transition pass. Its
                // _Effect_MainTex is the burning EX atlas. Use the matching normal
                // ribbon pass for the lobby, including its cutout and packed masks.
                var ribbon = root.transform.Find("R7LuxiyaMd010021Alpha01").GetComponent<SkinnedMeshRenderer>();
                var ribbonSlots = ribbon.sharedMaterials;
                ribbonSlots[0] = root.transform.Find("R7LuxiyaMd010011Alpha04")
                    .GetComponent<SkinnedMeshRenderer>().sharedMaterial;
                ribbon.sharedMaterials = ribbonSlots;
                var head = FindSelenaNode(root, "Bip001Head");
                var face = root.transform.Find("R7LuxiyaMd010011Face");
                var hair = root.transform.Find("R7LuxiyaMd010011Hair01").GetComponent<SkinnedMeshRenderer>();
                face.gameObject.AddComponent<FaceLightingBasis>().Configure(head, root.transform);
                ConfigureShimmerFringe(root, head, data.fringe, AlphaNimianFolder, hair.name, closeTextureBlend: 0.16f);

                var animator = root.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController =
                    BuildShimmerController(root.transform, AlphaNimianFolder, "AlphaNimianLobby");
                root.AddComponent<LobbyAnimationEventReceiver>();
                root.AddComponent<LobbyPerformance>().Configure(LobbyActions.All.Select(action =>
                {
                    // Alpha's source feedback maps the two long-absence / idle states
                    // to the opposite clip numbers from the desktop event names.
                    var state = action.State == LobbyActions.ExternalActivity ? LobbyActions.AfterAppClose :
                        action.State == LobbyActions.AfterAppClose ? LobbyActions.ExternalActivity : action.State;
                    var binding = new LobbyPerformance.ActionBinding
                    {
                        Event = action.State,
                        State = state,
                        Label = action.Label,
                        Voice = LoadStagedAsset<AudioClip>(AlphaNimianFolder,
                            AlphaNimianResource + "Voice/" + state + ".wav"),
                        CameraTrack = Array.IndexOf(AlphaCameraStates, state) >= 0
                            ? LoadStagedAsset<TextAsset>(AlphaNimianFolder,
                                AlphaNimianResource + "Camera/" + state + ".json")
                            : null,
                        AdditionalEffects = Array.Empty<LobbyPerformance.EffectBinding>()
                    };
                    if (state == LobbyActions.TrustIncrease)
                    {
                        binding.Effect = builtEffects["gift"];
                        binding.Mount = "WeaponCase1";
                        binding.EffectMotion = LoadAlphaEffectMotion(
                            "FxR7LuxiyaBoardAct1001WeaponCase1Lihe");
                    }
                    else if (state == LobbyActions.Unattended)
                    {
                        binding.Effect = builtEffects["xiaosan"];
                        binding.Mount = "";
                        // The body clip animates this socket, including the scale
                        // change at 30.53s. The short prop clip supplies its pose.
                        binding.AdditionalEffects = new[]
                        {
                            new LobbyPerformance.EffectBinding
                            {
                                Prefab = builtEffects["absence-prop"],
                                Mount = "WeaponCase1",
                                Motion = LoadAlphaEffectMotion("AbsenceProp1006")
                            }
                        };
                    }
                    else if (state == LobbyActions.AfterAppClose)
                    {
                        binding.Effect = builtEffects["pingban"];
                        binding.Mount = "WeaponCase1";
                        binding.EffectMotion = LoadAlphaEffectMotion(
                            "FxR7LuxiyaBoardAct1007WeaponCase1Pingban");
                    }
                    return binding;
                }).ToArray());

                var forearm = FindSelenaNode(root, "Bip001RForearm");
                PrefabUtility.InstantiatePrefab(builtEffects["wrist"], forearm);
                root.transform.SetPositionAndRotation(HomeStageController.CharacterPosition,
                    HomeStageController.CharacterRotation);
                SetLayerRecursively(root, HomeStageController.CharacterLayer);
                if (PrefabUtility.SaveAsPrefabAsset(root, AlphaNimianPrefab) == null)
                    throw new InvalidOperationException("Could not save the Alpha Nimian lobby prefab.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            var catalog = LoadStagedAsset<CharacterCatalog>("Assets/Content/Private/Characters",
                "CharacterCatalog.asset");
            ApplyAlphaNimianRoster(catalog);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            CharacterThumbnailBuilder.BuildAll(catalog, AlphaNimianId);
            const string shopArt = "Assets/Content/Private/Shop/Resources/Shop/AlphaNimian.png";
            if (!System.IO.File.Exists(shopArt))
                throw new InvalidOperationException("Stage the original Alpha Nimian shop artwork before building.");
            AssetDatabase.ImportAsset(shopArt, ImportAssetOptions.ForceSynchronousImport);
            WriteAlphaNimianResourceReport(data);
            Debug.Log("[PGRDesktop] Alpha Nimian model built.");
        }

        private static AnimationClip LoadAlphaEffectMotion(string name)
        {
            var motion = LoadStagedAsset<AnimationClip>(AlphaNimianFolder, "Animations/" + name + ".anim");
            // Standalone prop sampling in the player requires legacy clips.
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
            return motion;
        }

        private static void ApplyAlphaNimianRoster(CharacterCatalog catalog)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AlphaNimianPrefab);
            if (prefab == null)
                return;
            var character = new CharacterDefinition(AlphaNimianId, "露西亚·逆冕", "default", string.Empty,
                new[] { new SkinDefinition("default", "泛用式·终", prefab) });
            var index = catalog.Characters.FindIndex(item => item != null && item.Id == AlphaNimianId);
            if (index < 0)
                catalog.Characters.Add(character);
            else
                catalog.Characters[index] = character;
        }

        private static void WriteAlphaNimianResourceReport(AlphaNimianSource data)
        {
            var dependencies = AssetDatabase.GetDependencies(AlphaNimianPrefab, true)
                .ToHashSet(StringComparer.Ordinal);
            var rows = new List<string> { "kind\tstatus\tpath" };
            foreach (var texture in data.textures)
            {
                var path = AlphaNimianFolder + "/" + texture.path;
                rows.Add("texture\t" + (dependencies.Contains(path) ? "referenced" : "unreferenced") + "\t" + path);
            }
            foreach (var material in data.materials)
            {
                var path = AlphaNimianFolder + "/Materials/" + material.id + ".mat";
                rows.Add("material\t" + (dependencies.Contains(path) ? "referenced" : "unreferenced") + "\t" + path);
            }
            var output = "tools/PGRDesktop/work/alpha-nimian/resource-usage.tsv";
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(output));
            System.IO.File.WriteAllLines(output, rows);
            Debug.Log("[PGRDesktop] Alpha Nimian resource references " +
                rows.Count(row => row.Contains("\treferenced\t")) + "/" + (rows.Count - 1) + ". " + output);
        }

        private static Material BuildAlphaNimianMaterial(ShimmerMaterial source)
        {
            var part = Regex.Replace(source.name, "^R7LuxiyaMd0100(?:11|21|31)", "");
            var basePart = part is "Face" or "Body" or "Hair01" or "Hair02" ? part : null;
            var effect = source.shader.StartsWith("XEffect/", StringComparison.Ordinal);
            Material material;
            if (basePart != null)
            {
                material = new Material(LoadStagedAsset<Material>(PyroathMaterialFolder,
                    "M_" + PyroathSharedPartPrefix + basePart + ".mat"));
                material.name = source.name;
                CopyAlphaNimianTextures(material, source);
                ConfigureAlphaNimianPrimo(material, source, basePart);
            }
            else if (effect)
            {
                material = new Material(Shader.Find("PGRDesktop/Lobby Effect"));
                material.name = source.name;
                CopyAlphaNimianTextures(material, source);
                ConfigureRadianceEffectMaterial(material, source);
                material.renderQueue = source.queue;
            }
            else
            {
                material = new Material(Shader.Find("PGRDesktop/Shimmer"));
                material.name = source.name;
                CopyAlphaNimianTextures(material, source);
                ConfigureAlphaNimianSurface(material, source, part);
            }
            return SaveSelenaMaterial(material, source.id, AlphaNimianFolder);
        }

        private static void CopyAlphaNimianTextures(Material material, ShimmerMaterial source)
        {
            // The special EffectCharacter materials keep their albedo in _Effect_MainTex.
            // Shimmer samples _MainTex, so wire the source texture explicitly.
            if (source.textures.Any(slot => slot.name == "_Effect_MainTex") &&
                !source.textures.Any(slot => slot.name == "_MainTex"))
            {
                SetShimmerTexture(material, source, "_MainTex", "_Effect_MainTex", AlphaNimianFolder);
            }
            foreach (var slot in source.textures)
                if (material.HasProperty(slot.name))
                    SetShimmerTexture(material, source, slot.name, slot.name, AlphaNimianFolder);
        }

        private static void ConfigureAlphaNimianPrimo(Material material, ShimmerMaterial source, string part)
        {
            material.renderQueue = source.queue;
            material.SetFloat("_OutlineType", 0f);
            SetShimmerTexture(material, source, "_LightMapTex", "_MaskTex", AlphaNimianFolder);
            material.SetFloat("_PGRLightMapUseUv2", source.shader.Contains("_MASK_UV2") ? 1f : 0f);
            SetShimmerTexture(material, source, "_PGRFaceRamp", "_SkinRamp", AlphaNimianFolder);
            if (part == "Face")
            {
                // R7 supplies object-space mask normals, with no separate face ramp.
                // Clear the inherited R6 ramp. The portrait pass also samples the
                // animated fringe depth and only runs with a positive ramp weight.
                material.SetTexture("_PGRFaceRamp", null);
                material.SetFloat("_PGRFaceRampStrength", 0.28f);
                material.SetFloat("_PGRFaceNormalFromMask", 0.52f);
                material.SetFloat("_LightArea", source.Float("_FirstShadow", 0.51f));
                material.SetColor("_FirstShadowMultColor", source.Color("_FirstShadowColor", Color.white));
                material.SetColor("_PGRDiffuseTint", Color.white);
                material.SetColor("_PGRFaceTint", new Color(0.846f, 0.921f, 0.989f));
                material.SetVector("_PGRFaceDetail", new Vector4(0.048f, 0f, 1f, 0.24f));
                material.SetVector("_PGRFaceOutlineCutout", Vector4.zero);
                material.SetVector("_PGRFaceComplexion", new Vector4(0.45f, 0.04f, 0.15f, 0.12f));
            }
            else if (part == "Body")
            {
                material.SetFloat("_LightArea", source.Float("_FirstShadow", 0.49f) + 0.05f);
                material.SetFloat("_PGRClothShadowWidth", 0.44f);
                material.SetFloat("_PGRClothAOFloor", 0.94f);
                material.SetFloat("_PGRBodyRampStrength", source.Float("_SkinRate", 0.2f) * 0.48f);
                material.SetFloat("_PGRBodyRampSpread", 0.16f);
                material.SetColor("_PGRDiffuseTint", new Color(0.864f, 1.024f, 1.026f));
                SetShimmerTexture(material, source, "_PGRReflectionMask", "_PBRMask", AlphaNimianFolder);
                SetShimmerTexture(material, source, "_PGRReflectionCube", "_CubeMap", AlphaNimianFolder);
                material.SetFloat("_PGRReflectionMaskStrength", 1f);
                material.SetColor("_PGRReflectionColor", new Color(1f, 0.98f, 0.95f, 0.12f));
                material.SetVector("_PGRSurfaceLighting", new Vector4(0.14f, 0.045f, 0.004f, 22f));
                material.SetColor("_FirstShadowMultColor", source.Color("_FirstShadowColor", Color.white));
                material.SetColor("_CoolShadowMultColor", source.Color("_SecondShadowColor", Color.white));
            }
            else
            {
                material.SetFloat("_HairHETStrength", 0f);
                material.SetTexture("_HairHETTex", null);
                material.SetVector("_PGRHairRamp", SelenaHairRamp(source));
                var fringe = part == "Hair01";
                material.SetFloat("_UseBumpMap", 1f);
                material.EnableKeyword("_USEBUMPMAP_ON");
                material.SetFloat("_BumpScale", source.Float("_BumpScale", 0.4f) * 0.72f);
                material.SetColor("_PGRDiffuseTint", fringe
                    ? new Color(0.918f, 0.994f, 1.020f)
                    : new Color(0.954f, 1.003f, 1.026f));
                material.SetVector("_PGRSurfaceLighting", new Vector4(0.12f, 0.09f, 0f, 26f));
                material.SetFloat("_PGRClothShadowWidth", 0.19f);
                material.SetVector("_PGRHairSoftDetail", new Vector4(1.5f, 0.32f, 0.15f, 0.06f));
                // Hair AO.G is constant. R carries the broad band, B the fine
                // streaks, both in the same UV set as the diffuse strand mask.
                material.SetFloat("_PGRHairHighlightMask", 0.96f);
                material.SetVector("_PGRHairHighlightChannels", new Vector4(0.105f, 0f, 0.895f, 1f));
                material.SetVector("_PGRHairStrandLighting", new Vector4(fringe ? 0.14f : 0.08f,
                    0.06f, source.Float("_FirstShadow", 0.51f), 0.14f));
                var sheen = source.Color("_SpecularColor", Color.white);
                sheen.a = Mathf.Clamp(source.Float("_SpecularIntensity", 1.5f) * 0.15f, 0f, 0.24f);
                material.SetColor("_PGRHairSheen", sheen);
            }
        }

        private static void ConfigureAlphaNimianSurface(Material material, ShimmerMaterial source, string part)
        {
            ConfigurePyroathSurface(material, source);
            if (part == "Eye")
            {
                // The regular iris uses a normal map, packed PBR, studio cube and
                // emission flow. Only the small AO alpha region should glow.
                material.SetFloat("_ReflectionStrength", source.Float("_CubemapIntensity", 1f) * 0.14f);
                material.SetFloat("_SpecularStrength", source.Float("_PBRSpecularIntensity", 1f) * 0.30f);
                material.SetColor("_EmissionColor", source.Color("_EmissionColor2", Color.white));
                material.SetFloat("_EmissionIntensity", source.Float("_EmissionIntensity", 0f) * 0.09f);
                material.SetVector("_EmissionScroll", new Vector4(0f, 0f, 1f, 1f));
                return;
            }
            if (source.shader.Contains("-_PBR", StringComparison.Ordinal) && !part.Contains("EX"))
            {
                ConfigureDawnSurfaceLighting(material, source);
                if (!source.textures.Any(slot => slot.name == "_SkinRamp"))
                    material.SetVector("_AuthoredSingleRamp", Vector4.zero);
                if (part == "Down01")
                {
                    // The original 3x ramp gain clips the red buckles in the desktop LUT.
                    var rate = source.Float("_SkinRate", 0.73f);
                    material.SetVector("_AuthoredSingleRamp", new Vector4(1.15f, 1.35f, 1.35f, rate * 0.67f));
                }
                var ribbon = part.StartsWith("Alpha", StringComparison.Ordinal);
                if (!ribbon && source.shader.Contains("_CHAR_SHADOWMAP"))
                {
                    material.EnableKeyword("PGR_DAWN_SHADOWS");
                    material.SetVector("_DawnShading", new Vector4(0.09f, 0.15f, 0f, 0f));
                    material.SetVector("_GarmentFinish", new Vector4(0.08f, 0.08f, 0.24f, 0.32f));
                    if (part is "Upper01" or "Upper02" or "Upper04" or "Down" or "Down01")
                        material.SetFloat("_MetalReflectionDetail", 0.82f);
                    // The pale satin preset's diffuse fill turns black armor gray.
                    material.SetFloat("_FabricDiffuseFill", 0.015f);
                }
                material.SetFloat("_ReflectionStrength", source.Float("_CubemapIntensity", 1f) *
                    (ribbon ? 0.32f : 0.40f));
                material.SetFloat("_SourceFabricFill", 0.36f);
                material.SetVector("_SourceFabric", new Vector4(0.78f, 0.84f, 0.93f, 0.12f));
                material.SetColor("_Color", source.Color("_AlbedoColor", Color.white) *
                    new Color(0.87f, 0.91f, 0.935f));
                material.SetColor("_EmissionColor", source.Color("_EmissionColor", Color.white));
                material.SetFloat("_EmissionIntensity", source.Float("_EmissionIntensity", 0f) *
                    (ribbon ? 0.04f : 0.16f));
                if (source.shader.Contains("_USE_EMISSION_FLOWING"))
                {
                    // XEmissionFlowController on Alpha04 and Upper02 scrolls along Y.
                    var speed = part is "Alpha041" or "Upper02" ? 0.10f : 0f;
                    material.SetVector("_EmissionScroll", new Vector4(0f, speed, 1f, 1f));
                }
            }
            if (part == "Alpha01")
            {
                // The simple PBR panel has no packed mask. Its source PBR rate
                // limits how much of the studio cube reaches the ivory cloth.
                material.SetFloat("_ReflectionStrength",
                    material.GetFloat("_ReflectionStrength") * source.Float("_PBRRate", 0.2f));
                material.SetColor("_Color", new Color(0.81f, 0.83f, 0.85f));
            }
            if (source.shader == "XCharacter/CharacterSparkle")
            {
                SetShimmerTexture(material, source, "_SkinRamp", "_RampTex", AlphaNimianFolder);
                material.SetFloat("_ClothSparkle", part == "Alpha01SK" ? 0.065f : 0.18f);
                material.SetFloat("_BumpScale", 0f);
            }
            if (source.shader == "XCharacter/Outline" && part is "FaceOL" or "Hair01OL" or "Hair02OL")
            {
                var outline = material.GetColor("_OutlineColor");
                outline.a *= part == "FaceOL" ? 0.20f : 0.55f;
                material.SetColor("_OutlineColor", outline);
            }
            if (part.StartsWith("Hair02", StringComparison.Ordinal) && source.textures.Any(slot => slot.name == "_SkinRamp"))
                material.SetVector("_SourceHairRamp", SelenaHairRamp(source));
            if (source.shader.Contains("-_PBR", StringComparison.Ordinal) && part.StartsWith("Hair", StringComparison.Ordinal))
                material.SetVector("_SourceHairRamp", SelenaHairRamp(source));
        }

        [Serializable]
        private sealed class AlphaNimianSource
        {
            public ShimmerModel character;
            public ShimmerFringe fringe;
            public ShimmerMaterial[] materials;
            public ShimmerTexture[] textures;
            public AlphaNimianEffect[] effects;
        }

        [Serializable]
        private sealed class AlphaNimianEffect
        {
            public string label, mount, template;
            public ShimmerAssetReference[] references;
        }
    }
}
