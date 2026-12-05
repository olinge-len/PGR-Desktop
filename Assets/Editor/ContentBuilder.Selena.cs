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
        [MenuItem("PGR Desktop/Build Selena Pianissimo")]
        public static void BuildSelena()
        {
            var data = JsonUtility.FromJson<SelenaSource>(LoadSelena<TextAsset>("source.json").text);
            foreach (var texture in data.textures)
                ConfigureShimmerTexture(texture, SelenaFolder);
            EnsureFolder(SelenaFolder + "/Materials");
            EnsureFolder(SelenaFolder + "/Effects");
            var materials = data.materials.ToDictionary(item => item.id, CreateSelenaMaterial);
            var objects = new Dictionary<string, Transform>();
            var root = CreateShimmerModel(data.character, materials, SelenaFolder, objects);
            try
            {
                BuildSelenaAppearance(root, data, materials, objects);
                var animator = root.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.runtimeAnimatorController = BuildSelenaController(root.transform);

                var effects = data.effects
                    .Where(item => string.IsNullOrEmpty(item.action) || LobbyActions.All.Any(action => action.State == item.action))
                    .ToDictionary(item => item.action, BuildSelenaEffect);
                var actions = LobbyActions.All.Select(action =>
                {
                    // These two desktop events use opposite native clip numbers on Selena.
                    var state = action.State switch
                    {
                        "BoardAct1005" => "BoardAct1007",
                        "BoardAct1007" => "BoardAct1005",
                        _ => action.State
                    };
                    return BuildSelenaAction(action.State, state, action.Label, effects);
                }).ToArray();
                root.AddComponent<LobbyPerformance>().Configure(actions);

                var wrist = data.effects.Single(effect => string.IsNullOrEmpty(effect.action));
                var forearm = FindSelenaNode(root, wrist.mount);
                PrefabUtility.InstantiatePrefab(effects[string.Empty].Prefab, forearm);
                root.transform.SetPositionAndRotation(HomeStageController.CharacterPosition, HomeStageController.CharacterRotation);
                SetLayerRecursively(root, HomeStageController.CharacterLayer);
                if (PrefabUtility.SaveAsPrefabAsset(root, SelenaPrefab) == null)
                    throw new InvalidOperationException("Could not save the Selena lobby prefab.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CharacterThumbnailBuilder.CatalogPath)
                ?? throw new InvalidOperationException("Build the home catalog before building Selena.");
            ApplySelenaRoster(catalog);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            if (CharacterThumbnailBuilder.BuildAll(catalog, SelenaId).Count != 1)
                throw new InvalidOperationException("Could not generate the Selena portrait.");
        }

        private static void ApplySelenaRoster(CharacterCatalog catalog)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SelenaPrefab);
            if (prefab == null)
                return;
            var definition = new CharacterDefinition(SelenaId, "赛琳娜·希声", "default", string.Empty,
                new[] { new SkinDefinition("default", "泛用式·终", prefab) });
            var existing = catalog.Characters.FindIndex(character => character != null && character.Id == SelenaId);
            if (existing < 0)
                catalog.Characters.Add(definition);
            else
                catalog.Characters[existing] = definition;
        }

        private static T LoadSelena<T>(string relative) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(SelenaFolder + "/" + relative)
            ?? throw new FileNotFoundException("Missing Selena source asset.", relative);

        private static Transform FindSelenaNode(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Single(node => node.name == name);

        private static void CopySelenaTexture(Material material, ShimmerMaterial data, string property, string source)
        {
            var slot = data.textures.FirstOrDefault(item => item.name == source);
            if (slot == null)
                return;
            material.SetTexture(property, LoadSelena<Texture>(slot.path));
            material.SetTextureScale(property, slot.scale);
            material.SetTextureOffset(property, slot.offset);
        }

        private static Material CreateSelenaMaterial(ShimmerMaterial data)
        {
            const string prefix = "R5SailinnaMd010011";
            var part = data.name.StartsWith(prefix, StringComparison.Ordinal) ? data.name.Substring(prefix.Length) : "";
            var primoPart = part switch { "Face" or "FaceEX" => "Face", "Body" => "Body", "Hair" or "HairEX" => "Hair01", "Eye" => "Eye", _ => null };
            var effect = data.shader.StartsWith("XEffect/", StringComparison.Ordinal);
            var shader = Shader.Find(effect ? "PGRDesktop/Lobby Effect" : "PGRDesktop/Shimmer");
            var configured = primoPart == null ? new Material(shader)
                : new Material(AssetDatabase.LoadAssetAtPath<Material>(PyroathMaterialFolder +
                    "/M_" + PyroathSharedPartPrefix + primoPart + ".mat"));
            configured.name = data.name;
            foreach (var slot in data.textures)
                if (configured.HasProperty(slot.name))
                    CopySelenaTexture(configured, data, slot.name, slot.name);
            if (primoPart != null)
            {
                configured.renderQueue = data.queue;
                configured.SetFloat("_OutlineType", 0f);
                CopySelenaTexture(configured, data, "_LightMapTex", "_MaskTex");
                configured.SetFloat("_PGRLightMapUseUv2", data.shader.Contains("_MASK_UV2") ? 1f : 0f);
                if (primoPart == "Face")
                {
                    CopySelenaTexture(configured, data, "_PGRFaceRamp", "_SkinRamp");
                    configured.SetFloat("_PGRFaceRampStrength", 0.23f);
                    configured.SetFloat("_PGRFaceNormalFromMask", 0.72f);
                    configured.SetColor("_PGRFaceTint", new Color(0.985f, 0.990f, 1.004f));
                    configured.SetVector("_PGRFaceDetail", new Vector4(0f, 0.14f, 1f, 0.25f));
                    configured.SetVector("_PGRFaceOutlineCutout", Vector4.zero);
                }
                if (primoPart == "Body")
                {
                    CopySelenaTexture(configured, data, "_PGRFaceRamp", "_SkinRamp");
                    configured.SetFloat("_PGRBodyRampStrength", data.Float("_SkinRate", 0.15f));
                    configured.SetColor("_PGRDiffuseTint", new Color(0.892f, 0.999f, 1.049f));
                    configured.SetVector("_PGRSurfaceLighting", new Vector4(0.16f, 0.12f, 0.006f, 22f));
                }
                if (primoPart == "Hair01")
                {
                    configured.SetFloat("_HairHETStrength", 0f);
                    CopySelenaTexture(configured, data, "_PGRFaceRamp", "_SkinRamp");
                    configured.SetVector("_PGRHairRamp", SelenaHairRamp(data));
                    CopySelenaTexture(configured, data, "_PGRMatCap", "_MatCapTex");
                    configured.SetFloat("_PGRMatCapStrength", data.shader.Contains("_USE_MATCAP") ? 0.40f : 0f);
                    configured.SetVector("_PGRMatCapParams", new Vector4(data.Float("_MatCapYScale", 0f),
                        data.Float("_MatcapMask", 0f), data.Float("_MapCapShadowStrength", 0f), 0f));
                    configured.SetColor("_PGRMatCapEmission", Color.clear);
                    configured.SetColor("_PGRDiffuseTint", new Color(0.94f, 1.01f, 1.05f));
                    configured.SetColor("_PGRHairSheen", new Color(0.27f, 0.36f, 0.44f, 0.43f));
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
                if (part is "Upper" or "Down" or "Alpha")
                {
                    var transparent = part == "Alpha";
                    // Upper's source cubemap is linear, while the DDS importer samples its RGB as sRGB.
                    var cube = configured.GetTexture("_CubeMap");
                    var decodeCube = part == "Upper" && cube != null && cube.isDataSRGB ? 1f : 0f;
                    configured.SetVector("_SourcePbr", new Vector4(transparent ? 0.55f : 1f,
                        data.Float("_AOScale", 1f), decodeCube, transparent ? 0f : data.Float("_EmissionBloomFactor", 0f)));
                    configured.SetVector("_SourceRampWeight", transparent ? Color.clear : data.Color("_MutliSkinRate", Color.clear));
                    configured.SetVector("_SourceRampGain", data.Color("_MutliSkinIntensity", Color.white));
                    var specular = data.Color("_PBRSpecularColor", Color.white);
                    if (part != "Down")
                        specular *= new Color(0.98f, 1.09f, 0.99f, 1f);
                    configured.SetVector("_SourceSpecularTint", specular);
                    configured.SetVector("_SourceMetalBalance", part switch
                    {
                        "Upper" => new Vector4(0.95f, 1.54f, 0.86f, 0.92f),
                        "Down" => new Vector4(1.08f, 1.12f, 0.92f, 0.97f),
                        _ => new Vector4(1f, 1.45f, 0.88f, 1f)
                    });
                    configured.SetFloat("_BumpScale", data.Float("_BumpScale", 1f) * (part == "Upper" ? 0.64f : 0.76f));
                    configured.SetFloat("_ReflectionStrength", data.Float("_CubemapIntensity", 1f) * 0.70f);
                    configured.SetColor("_EmissionColor", data.Color("_EmissionColor", Color.white));
                    if (transparent)
                        configured.SetFloat("_EmissionIntensity", data.Float("_EmissionIntensity", 0f) * 0.60f);
                    if (part == "Upper")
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

            return SaveSelenaMaterial(configured, data.id);
        }

        private static Vector4 SelenaHairRamp(ShimmerMaterial data) => new Vector4(
            data.Float("_SkinRate", 0f) * data.Float("IF_SKIN", 0f), data.Float("_SkinIntensity", 1f),
            data.Float("_FirstShadow", 0.48f), data.Float("IF_MAIN_ALPHA_FOR_SHADOWMASK", 0f));

        private static Material SaveSelenaMaterial(Material material, string id)
        {
            var path = SelenaFolder + "/Materials/" + id + ".mat";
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
            Dictionary<string, Material> materials, Dictionary<string, Transform> objects)
        {
            var head = FindSelenaNode(root, "Bip001Head");
            var face = FindSelenaNode(root, "R5SailinnaMd010011Face");
            face.gameObject.AddComponent<FaceLightingBasis>().Configure(head, root.transform);
            foreach (var source in data.fringe)
            {
                var hair = objects[source.renderer].GetComponent<SkinnedMeshRenderer>();
                if (source.maskRenderers.Length > 0)
                    face.gameObject.AddComponent<FringeShadow>().Configure(hair);
                var authored = materials[source.material];
                var close = new Material(hair.sharedMaterial) { name = hair.name + "HET", renderQueue = authored.renderQueue };
                close.SetTexture("_HairHETTex", authored.mainTexture);
                close.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                close.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                var material = SaveSelenaMaterial(close, hair.name + "HET");
                var masks = Array.ConvertAll(source.masks, LoadSelena<Texture2D>);
                var renderers = Array.ConvertAll(source.maskRenderers,
                    key => objects[key].GetComponent<SkinnedMeshRenderer>());
                root.AddComponent<ShimmerFringeTransparency>().Configure(head, hair, material, renderers, masks, source.fadeDistance);
            }
        }

        private static AnimatorController BuildSelenaController(Transform root)
        {
            var path = SelenaFolder + "/SelenaDisplay.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
                ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            var idle = SetShimmerState(machine, LobbyActions.IdleState,
                PrepareSelenaClip(root, "StandAct0101", true), null, new Vector3(250, 50));
            var display = machine.states.FirstOrDefault(child => child.state.name == "UiStand1").state;
            if (display != null)
                machine.RemoveState(display);
            var states = LobbyActions.All.Select(action => action.State).ToArray();
            for (var index = 0; index < states.Length; index++)
                SetShimmerState(machine, states[index], PrepareSelenaClip(root, states[index], false), idle,
                    new Vector3(490 + 230 * (index / 5), 65 * (index % 5 + 1)));
            return controller;
        }

        private static AnimationClip PrepareSelenaClip(Transform root, string name, bool loop)
        {
            var clip = LoadSelena<AnimationClip>("Animations/" + name + ".anim");
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            PreparePyroathDisplayCurves(root, clip);
            clip.EnsureQuaternionContinuity();
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static LobbyPerformance.ActionBinding BuildSelenaAction(string lobbyEvent, string state, string label,
            Dictionary<string, (GameObject Prefab, SelenaEffect Source)> effects)
        {
            var binding = new LobbyPerformance.ActionBinding
            {
                Event = lobbyEvent,
                State = state,
                Label = label,
                Voice = LoadSelena<AudioClip>("Voice/" + state + ".wav")
            };
            if (effects.TryGetValue(state, out var effect))
            {
                binding.Effect = effect.Prefab;
                binding.Mount = effect.Source.mount;
                binding.EffectMotion = LoadSelena<AnimationClip>("Animations/" + effect.Source.clip + ".anim");
                // Player sampling of a standalone prop uses the legacy clip path.
                binding.EffectMotion.legacy = true;
                foreach (var track in AnimationUtility.GetCurveBindings(binding.EffectMotion))
                {
                    if (track.type != typeof(Transform))
                        continue;
                    var curve = AnimationUtility.GetEditorCurve(binding.EffectMotion, track);
                    if (FlattenNonFiniteTangents(curve))
                        AnimationUtility.SetEditorCurve(binding.EffectMotion, track, curve);
                }
                binding.EffectMotion.EnsureQuaternionContinuity();
                EditorUtility.SetDirty(binding.EffectMotion);
            }
            if (state is "BoardAct1004" or "BoardAct1005" or "BoardAct1006")
                binding.CameraTrack = LoadSelena<TextAsset>("Camera/" + state + ".json");
            return binding;
        }

        private static (GameObject Prefab, SelenaEffect Source) BuildSelenaEffect(SelenaEffect source)
        {
            var template = LoadSelena<TextAsset>(source.template).text;
            foreach (var reference in source.references.OrderByDescending(item => item.marker.Length))
            {
                var guid = AssetDatabase.AssetPathToGUID(SelenaFolder + "/" + reference.path);
                if (string.IsNullOrEmpty(guid))
                    throw new FileNotFoundException("Missing Selena effect asset.", reference.path);
                template = template.Replace(reference.marker, guid);
            }
            var relative = "Effects/" + source.label + ".prefab";
            var path = SelenaFolder + "/" + relative;
            if (!File.Exists(path) || File.ReadAllText(path) != template)
            {
                File.WriteAllText(path, template);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return (LoadSelena<GameObject>(relative), source);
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

