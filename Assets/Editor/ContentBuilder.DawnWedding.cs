using System;
using System.IO;
using System.Linq;
using PGRDesktop.Characters;
using PGRDesktop.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PGRDesktop.Editor
{
    public static partial class ContentBuilder
    {
        private const string WeddingFolder = "Assets/Content/Private/Scenes/DawnWedding";
        private const string WeddingActionFolder = DawnFolder + "/Wedding";
        internal const string WeddingDisplayName = "拂晓长誓 · 婚礼殿堂";
        private const string WeddingCinematicPrefab = WeddingActionFolder + "/Cinematic.prefab";

        [MenuItem("PGR Desktop/Build Dawn Wedding Scene and Action")]
        public static void BuildDawnWedding()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Home.unity");
            var stage = scene.GetRootGameObjects().Single(root => root.name == StageName);
            var controller = stage.GetComponent<HomeStageController>();
            var previous = controller.Get(LobbyActions.DawnWeddingSceneId);
            if (previous != null)
            {
                Object.DestroyImmediate(previous.Root);
                controller.Scenes.Remove(previous);
            }
            if (!AddDawnWedding(stage, controller))
                throw new InvalidOperationException("Run the local wedding resource staging pipeline first.");
            controller.Show(controller.Scenes[0].Id);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            BuildPyroathDawn();
            AssetDatabase.SaveAssets();
        }

        // Graphics-enabled batch entry: generate the product card from the exact authored far camera.
        public static void BuildAndCaptureDawnWedding()
        {
            BuildDawnWedding();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ShopSceneArt.CaptureDawnWedding();
        }

        public static void BuildDawnWeddingWindowsPreview()
        {
            BuildAndCaptureDawnWedding();
            PGRDesktop.Build.WindowsModular();
        }

        private static bool AddDawnWedding(GameObject stage, HomeStageController controller)
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(WeddingFolder + "/scene.json");
            if (json == null)
                return false;
            var data = JsonUtility.FromJson<WeddingSource>(json.text);
            PrepareWeddingMaterials(WeddingFolder, data.materials, data.textures);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(BuildPyroathEffect(data.model, WeddingFolder), stage.transform);
            root.name = "Dawn Wedding";
            var camera = ResolveWeddingNode(root.transform, data.farNode);
            var builder = root.AddComponent<WeddingEnvironment>();
            builder.Water = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.sharedMaterials.Any(m => m != null && m.shader.name == "PGRDesktop/Wedding/Water")).ToArray();
            builder.Atmosphere = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.sharedMaterials.Any(m => m != null && m.shader.name == "PGRDesktop/Environment")).ToArray();
            builder.DefaultPreset = data.defaultPreset;
            var effects = new System.Collections.Generic.Dictionary<Renderer, WeddingEnvironment.EffectTint>();
            builder.Motion = (data.animations ?? Array.Empty<WeddingSceneMotion>()).Select(motion =>
            {
                var target = ResolveWeddingNode(root.transform, motion.node);
                var clip = LoadStagedAsset<AnimationClip>(WeddingFolder, "Animations/" + motion.clip + ".anim");
                clip.legacy = true; // Directly sampled by WeddingEnvironment; keep curves in player builds.
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                {
                    if (binding.type == typeof(Animator))
                        AnimationUtility.SetEditorCurve(clip, binding, null);
                    else if (motion.preset >= 0 && binding.propertyName.StartsWith("material.", StringComparison.Ordinal))
                    {
                        var part = string.IsNullOrEmpty(binding.path) ? target : target.Find(binding.path);
                        var renderer = part?.GetComponent<Renderer>();
                        var parameter = binding.propertyName.Split('.')[1];
                        const string tintPrefix = "material._TintColor.";
                        if (renderer is ParticleSystemRenderer && renderer.sharedMaterial != null &&
                            renderer.sharedMaterial.HasProperty("_TintColor") &&
                            binding.propertyName.StartsWith(tintPrefix, StringComparison.Ordinal))
                        {
                            if (!effects.TryGetValue(renderer, out var tint))
                                tint = new WeddingEnvironment.EffectTint { Renderer = renderer,
                                    Day = renderer.sharedMaterial.GetColor("_TintColor"), Night = renderer.sharedMaterial.GetColor("_TintColor") };
                            int channel = "rgba".IndexOf(binding.propertyName[tintPrefix.Length]);
                            var curve = AnimationUtility.GetEditorCurve(clip, binding);
                            if (channel >= 0 && curve != null)
                            {
                                var value = curve.keys.Last().value;
                                if (motion.preset == 0)
                                    tint.Day[channel] = value;
                                else
                                    tint.Night[channel] = value;
                                effects[renderer] = tint;
                            }
                            // Keep original tint curves available for subsequent builds.
                            // The runtime applies their bake as a renderer override.
                        }
                        if (renderer == null || !renderer.sharedMaterials.Any(m => m != null && m.HasProperty(parameter)))
                            AnimationUtility.SetEditorCurve(clip, binding, null);
                    }
                }
                EditorUtility.SetDirty(clip);
                return new WeddingEnvironment.SceneMotion { Target = target.gameObject, Clip = clip, Preset = motion.preset };
            }).ToArray();
            builder.EffectTints = effects.Values.ToArray();
            var skyNodes = root.transform.Find("XSkyboxDefaultS00002");
            builder.NightStars = BuildWeddingStars(root.transform, data);
            skyNodes.gameObject.SetActive(false); // The source dome is rendered by the desktop sky pass.
            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                light.cullingMask = ~(1 << HomeStageController.CharacterLayer);
                light.renderMode = LightRenderMode.ForcePixel;
            }
            // The source foliage uses an instanced depth/color pair. In the
            // desktop forward pass draw the cutout once and use its baked
            // shadowmask; the static shadow/depth silhouette disagrees with wind.
            foreach (var renderer in builder.Atmosphere)
                if (renderer.sharedMaterials.All(m => m != null && m.HasProperty("_Cutoff") && m.GetFloat("_Cutoff") > 0f))
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
            foreach (var plane in root.GetComponentsInChildren<MeshFilter>(true)
                         .Where(f => !f.sharedMesh && (f.name is "Plane" or "Plane (1)")))
                plane.sharedMesh = Resources.GetBuiltinResource<Mesh>("Plane.fbx");
            builder.Presets = data.presets.Select((preset, index) => MakeWeddingPreset(root, preset, index, data.materials)).ToArray();
            var reflected = root.GetComponentsInChildren<Renderer>(true)
                .Where(r => r.sharedMaterials.Any(m => m != null && m.HasProperty("_WeddingMirror") &&
                    m.GetFloat("_WeddingMirror") > 0f)).ToArray();
            if (reflected.Length > 0)
            {
                var plane = new GameObject("Wedding Reflection Plane").transform;
                plane.SetParent(root.transform, false);
                // The original clip plane is at 325.41; the polished surface
                // is at 325.397. Mirroring at the nominal 326 origin instead
                // of the slab puts the camera projection off by 60 cm.
                var mirror = data.presets[0].info.MirrorInfo;
                float height = reflected[0].bounds.center.y;
                plane.position = new Vector3(mirror.Position.x, height, mirror.Position.z);
                var reflection = plane.gameObject.AddComponent<HangarFloorReflection>();
                reflection.Configure(reflected, ~(1 << HomeStageController.CharacterLayer));
                reflection.ConfigureMirror(Mathf.Max(0.005f, mirror.Position.y + mirror.ClipPlaneOffset - height),
                    mirror.OverrideTextureSize);
                builder.FloorReflection = reflection;
            }
            var selected = builder.Presets[data.defaultPreset];
            controller.Scenes.Add(new HomeSceneBinding
            {
                Id = LobbyActions.DawnWeddingSceneId, DisplayName = WeddingDisplayName, Root = root,
                CameraPosition = camera.position, CameraEuler = camera.eulerAngles,
                CameraFieldOfView = data.lens.FieldOfView, CameraFarClipPlane = data.lens.FarClipPlane,
                CameraNearClipPlane = data.lens.NearClipPlane,
                UseSkybox = true, SkyboxMaterial = selected.Sky, AmbientColor = selected.Ambient,
                WideBloomIntensity = 0.26f, CharacterLighting = selected.Character,
            });
            root.SetActive(false);
            Debug.Log($"[PGRDesktop] Wedding scene: {string.Join("/", data.presets.Select(preset => preset.bake.Length))} source baked mappings.");
            return true;
        }

        private static WeddingEnvironment.LightingPreset MakeWeddingPreset(GameObject root, WeddingPreset preset, int index,
            ShimmerMaterial[] sourceMaterials)
        {
            var info = preset.info;
            var sky = preset.sky;
            var skyCube = LoadStagedAsset<Cubemap>(WeddingFolder, preset.skyCube);
            var material = new Material(Shader.Find("PGRDesktop/Wedding/Sky")) { name = index == 0 ? "Wedding Day" : "Wedding Night" };
            material.SetTexture("_SkyCube", skyCube);
            material.SetColor("_SkyTint", Color.Lerp(Color.white, sky.CubemapColor, index == 0 ? 0.08f : 0.35f));
            material.SetColor("_Zenith", sky.NightSkyColor);
            material.SetColor("_Horizon", sky.FogColor);
            material.SetFloat("_SkyMix", Mathf.Lerp(0.78f, 0.92f, sky.CubemapBlendFactor));
            material.SetFloat("_Brightness", sky.Brightness * (index == 0 ? 1.05f : 1.07f));
            var horizon = index == 0 ? new Color(0.39f, 0.47f, 0.68f, 0.88f) : new Color(0.067f, 0.073f, 0.147f, 0.69f);
            material.SetVector("_WeddingHorizon", horizon);
            material.SetColor("_CubemapFogColor", sky.CubemapFogColor);
            material.SetVector("_SkyAir", new Vector4(sky.CubemapFogIntensity, sky.Fogginess, sky.Contrast,
                sky.RayleighMultiplier));
            material.SetColor("_RayleighColor", sky.RayleighColor);
            material.SetColor("_CloudSunColor", sky.XGlobalCloudSunColor);
            material.SetVector("_CloudResponse", new Vector4(
                index == 0 && sky.UseCloudSSS != 0 ? sky.XGlobalCloudSSSIntensity : 0f,
                sky.XGlobalCloudSSSPower, index == 0 ? 1f : 0f, 0f));
            if (index == 1)
            {
                SetShimmerTexture(material, sourceMaterials.Single(m => m.name == "UiMain3dLuxiya_37"),
                    "_NightCloudTex", "_MainTex", WeddingFolder);
                SetShimmerTexture(material, sourceMaterials.Single(m => m.name == "starsky601601"),
                    "_NightStarsTex", "_MainTex", WeddingFolder);
                material.SetFloat("_NightAtmosphere", 1f);
            }
            float theta = sky.SunTheta * Mathf.Deg2Rad, phi = sky.SunPi * Mathf.Deg2Rad;
            material.SetVector("_SunDir", new Vector4(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Cos(theta),
                Mathf.Sin(theta) * Mathf.Sin(phi), 0f));
            material.SetColor("_MieColor", sky.MieColor);
            material.SetVector("_Mie", new Vector4(sky.MieMultiplier, sky.Directionality, 0f, 0f));
            material = SaveWeddingMaterial(material, WeddingFolder, "Sky-" + index);
            var baked = root.AddComponent<SceneLightmapSet>();
            baked.LightmapColors = preset.colors.Select(path => LoadStagedAsset<Texture2D>(WeddingFolder, path)).ToArray();
            baked.ShadowMasks = preset.masks.Select(path => LoadStagedAsset<Texture2D>(WeddingFolder, path)).ToArray();
            baked.UseShadowMask = true;
            baked.BakedShadowsOnly = true;
            baked.Renderers = preset.bake.Select(row => ResolveWeddingNode(root.transform, row.node).GetComponent<Renderer>()).ToArray();
            if (baked.Renderers.Any(renderer => renderer == null))
                throw new InvalidDataException("A wedding lightmap binding has no renderer.");
            baked.LightmapIndices = preset.bake.Select(row => row.index).ToArray();
            baked.LightmapOffsets = preset.bake.Select(row => row.offset).ToArray();
            baked.EnvironmentReflection = LoadStagedAsset<Cubemap>(WeddingFolder, preset.reflection);
            baked.FogRange = new Vector4(info.FogLinear.LinearFogStart, info.FogLinear.LinearFogEnd, 0f, 0f);
            baked.FogTint = info.FogLinear.LinearFogColor;
            baked.FogTint.a = info.DistanceFog != 0 ? info.DistanceFogIntensity : 0f;
            baked.HeightFogRange = new Vector4(info.FogLinearHeight.LinearFogStart + info.XShadowMeshHeight,
                info.FogLinearHeight.LinearFogEnd + info.XShadowMeshHeight, 0f, 0f);
            baked.HeightFogTint = info.FogLinearHeight.LinearFogColor;
            baked.HeightFogTint.a = info.HeightFog != 0 ? info.HeightFogIntensity * 0.36f : 0f;
            var character = new LobbyCharacterLighting
            {
                FixedDirection = info.XFixedCharacterLightDir != 0, Yaw = info.XGlobalCharacterLightDir,
                Pitch = info.XGlobalXCharacterLightDir, KeyColor = info.XGlobalCharacterLightColor,
                KeyIntensity = info.XGlobalCharacterLightIntensity, Ambient = info.XGlobalCharacterAmbientColor,
                ClothLit = info.XGlobalCharacterNoShadowColor, ClothShadow = info.XGlobalCharacterOneShadowColor,
                SkinLit = info.XGlobalCharacterSkinNoShadowColor, SkinShadow = info.XGlobalCharacterSkinOneShadowColor,
                SpecularIntensity = info.XGlobalCharSpecularIntensity,
                // The native character key stays nearly unchanged, but scene bounce
                // drops from 2.0 to 0.76 at night. Our split character camera does
                // not get that lighting through a baked probe. Transfer a limited
                // portion to its toon materials rather than changing the source key.
                MaterialAmbientGain = Mathf.Pow(Mathf.Max(0.01f, info.XGlobalAmbientIntensity), 0.22f),
                WeddingFabricDaylight = index == 0 ? 1f : 0f,
                // Stage bounce is separate from the neutral GI key. Keep bare skin
                // neutral, while cloth and hair pick up the cooler night ambience.
                ReflectedLight = index == 0 ? new Color(1.09f, 1.065f, 1.041f) : new Color(0.98f, 0.995f, 1.065f),
                ReflectedShadow = index == 0 ? new Color(0.99f, 0.95f, 0.98f) : new Color(0.83f, 0.86f, 0.97f),
                GradeMix = index == 0 ? new Vector4(0.86f, 0.83f, 0.83f, 0.43f)
                                     : new Vector4(0.80f, 0.78f, 0.835f, 0.45f)
            };
            var light = root.transform.Find(index == 0 ? "Directional Light-Day" : "Directional Light-Night");
            return new WeddingEnvironment.LightingPreset
            {
                Directional = light.gameObject, Lightmaps = baked, Sky = material, SkyCube = skyCube,
                Character = character, Ambient = info.XGlobalAmbientColor * (0.25f + 0.20f * info.XGlobalAmbientIntensity),
                FogRange = baked.FogRange, FogTint = baked.FogTint,
                HorizonTint = horizon, SeaDaylight = index == 0 ? 1f : 0f
            };
        }

        private static Transform ResolveWeddingNode(Transform root, int[] path)
        {
            foreach (var index in path)
                root = root.GetChild(index);
            return root;
        }

        private static GameObject BuildWeddingStars(Transform root, WeddingSource spec)
        {
            var source = ResolveWeddingNode(root, spec.starNode);
            var data = JsonUtility.FromJson<WeddingStars>(LoadStagedAsset<TextAsset>(WeddingFolder, spec.stars).text);
            var count = data.centers.Length;
            if (count == 0 || data.colors.Length != count || data.sizes.Length != count)
                throw new InvalidDataException("Incomplete wedding GPU star frame.");
            var positions = new Vector3[count * 4];
            var corners = new[] { new Vector2(-1, -1), new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1) };
            var uv = new System.Collections.Generic.List<Vector3>(positions.Length);
            var colors = new Color[positions.Length];
            var indices = new int[count * 6];
            for (var i = 0; i < count; i++)
            {
                var j = i * 4;
                for (var corner = 0; corner < 4; corner++)
                {
                    positions[j + corner] = data.centers[i];
                    colors[j + corner] = data.colors[i];
                    uv.Add(new Vector3(corners[corner].x, corners[corner].y, data.sizes[i]));
                }
                var k = i * 6;
                indices[k] = j; indices[k + 1] = j + 1; indices[k + 2] = j + 2;
                indices[k + 3] = j; indices[k + 4] = j + 2; indices[k + 5] = j + 3;
            }
            var meshPath = WeddingFolder + "/Stars.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "Wedding Source Stars" };
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            mesh.Clear();
            mesh.vertices = positions;
            mesh.colors = colors;
            mesh.SetUVs(0, uv);
            mesh.triangles = indices;
            // Vertex shader places the dome at the far camera, not at the CPU bounds.
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 3400f);
            EditorUtility.SetDirty(mesh);
            var obj = new GameObject("Wedding Source Stars");
            obj.transform.SetParent(root, false);
            obj.transform.SetPositionAndRotation(source.position, source.rotation);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = SaveWeddingMaterial(new Material(Shader.Find("PGRDesktop/Wedding/Stars")),
                WeddingFolder, "Stars");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.allowOcclusionWhenDynamic = false;
            obj.SetActive(false);
            return obj;
        }

        private static void PrepareWeddingMaterials(string folder, ShimmerMaterial[] materials, ShimmerTexture[] textures)
        {
            EnsureFolder(folder + "/Materials");
            EnsureFolder(folder + "/Effects");
            foreach (var texture in textures)
                ConfigureShimmerTexture(texture, folder, texture.path.Contains("Lightmap", StringComparison.Ordinal));
            foreach (var source in materials)
            {
                var effect = source.shader.StartsWith("XEffect/", StringComparison.Ordinal) || source.shader == "XGPUParticle";
                var water = source.shader.StartsWith("XWater/", StringComparison.Ordinal);
                var depth = source.shader == "XEarlyZPass";
                var sky = source.shader.StartsWith("XSkybox/", StringComparison.Ordinal);
                var fur = source.shader == "XFur";
                var actor = source.shader.Contains("XCharacter", StringComparison.Ordinal) || fur;
                var shader = Shader.Find(effect ? "PGRDesktop/Lobby Effect" : water ? "PGRDesktop/Wedding/Water" :
                    depth ? "PGRDesktop/Wedding/Alpha Depth" : actor ? "PGRDesktop/Shimmer" : "PGRDesktop/Environment");
                var material = new Material(shader) { name = source.name };
                foreach (var slot in source.textures)
                    if (material.HasProperty(slot.name))
                        SetShimmerTexture(material, source, slot.name, slot.name, folder);
                foreach (var parameter in source.floats)
                    if (material.HasProperty(parameter.name))
                        material.SetFloat(parameter.name, parameter.value);
                foreach (var parameter in source.colors)
                    if (material.HasProperty(parameter.name))
                        material.SetVector(parameter.name, parameter.value);
                if (effect)
                {
                    ConfigureRadianceEffectMaterial(material, source);
                    material.SetFloat("_CullMode", source.Float("_CullMode", source.Float("_Cull", 0f)));
                    material.SetFloat("_IgnoreVertexAlpha", 0f);
                    if (source.name is "UiMain3dLuxiya_37" or "Wenli5341006")
                    {
                        // The RGB channel is a star atlas, not a cloud opacity
                        // mask. Keep nebula and stars as separate contributions.
                        material.SetFloat("_CloudStarLayer", 1f);
                        material.SetFloat("_IgnoreVertexRgb", 1f);
                    }
                }
                else if (actor)
                {
                    ConfigurePyroathSurface(material, source);
                    if (source.textures.Any(slot => slot.name == "_PBRMask"))
                        SetShimmerTexture(material, source, "_PBRMask", "_PBRMask", folder);
                    // The client's flower fuzz is a separate shell pass. Keep the source
                    // fringe mesh and trace its opacity rather than rendering opaque cards.
                    if (fur)
                    {
                        material.SetFloat("_UseAlpha", 1f);
                        material.SetFloat("_Alpha", 0.48f);
                        material.SetFloat("_Cutoff", 0.04f);
                        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        material.SetFloat("_ZWrite", 0f);
                        material.renderQueue = 2700;
                    }
                }
                else if (depth)
                    material.renderQueue = source.queue;
                else if (!water && !sky)
                {
                    var scenePbr = source.shader.StartsWith("Variant/XScene/", StringComparison.Ordinal);
                    var transparent = source.shader.Contains("_ALPHABLEND_ON", StringComparison.Ordinal) &&
                        !source.shader.Contains("_XMIRROR_ON", StringComparison.Ordinal);
                    var cutout = source.name.EndsWith("_EZPColor", StringComparison.Ordinal) || source.Float("_Mode", 0f) == 1f;
                    var hasMask = source.textures.Any(slot => slot.name == "_MaskMap");
                    if (hasMask)
                        SetShimmerTexture(material, source, "_SurfaceMask", "_MaskMap", folder);
                    material.SetFloat("_UseSurfaceMask", hasMask ? 1f : 0f);
                    material.SetFloat("_UseMaskEmission", hasMask ? 1f : 0f);
                    material.SetFloat("_Cutoff", cutout ? source.Float("_Cutoff", 0.5f) : 0f);
                    material.SetFloat("_SrcBlend", transparent ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
                    material.SetFloat("_DstBlend", transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
                    material.SetFloat("_ZWrite", transparent ? 0f : 1f);
                    material.SetOverrideTag("RenderType", transparent ? "Transparent" : cutout ? "TransparentCutout" : "Opaque");
                    material.renderQueue = transparent ? Mathf.Max(2600, source.queue) : cutout ? 2450 : 2000;
                    material.SetFloat("_Ambient", 0.46f);
                    material.SetFloat("_LightMapIntensity", source.Float("_LightmapIntensity", 1f) * 0.72f);
                    material.SetFloat("_DecodeRgbmLightmap", scenePbr ? 1f : 0f);
                    material.SetFloat("_DirectLightWeight", 0.24f);
                    material.SetFloat("_BumpScale", source.textures.Any(t => t.name == "_BumpMap") ? source.Float("_BumpScale", 1f) : 0f);
                    material.SetFloat("_Specular", source.Float("_SpecularIntensity", 0f) * 0.24f);
                    material.SetFloat("_Glossiness", 1f - source.Float("_Roughness", 0.8f));
                    material.SetFloat("_EnvironmentReflection", hasMask ? 0.26f : 0.07f);
                    if (source.shader.Contains("_XMIRROR_ON", StringComparison.Ordinal))
                    {
                        material.SetFloat("_WeddingMirror", 1f);
                        material.SetFloat("_FloorReflectionStrength", source.Float("_Mirror_Reflection", 0.4f));
                        material.SetFloat("_FloorReflectionMip", 0.85f);
                        material.SetFloat("_WeddingRoughnessScale", source.Float("_RoughnessMapScale", 1f));
                    }
                    if (source.textures.Any(slot => slot.name == "_CubeMap"))
                    {
                        SetShimmerTexture(material, source, "_LocalEnvironmentCube", "_CubeMap", folder);
                        material.SetFloat("_LocalEnvironmentWeight", 0.6f);
                        material.SetFloat("_EnvironmentReflection", source.Float("_CubemapIntensity", 0.4f) * 0.36f);
                    }
                    var emission = source.Color("_EmissionColor", Color.black) * (source.Float("_EmissionIntensity", 0f) * 0.24f);
                    material.SetColor("_EmissionColor", emission);
                    // The source serializes default wind values even on stone.
                    // Only the vegetation shader variant actually enables them.
                    if (source.shader.Contains("_VEGETATION_WIND", StringComparison.Ordinal) ||
                        source.keywords.Contains("_VEGETATION_WIND"))
                    {
                        var wind = source.Color("_Wind_Dir", new Color(1f, 0f, 0f, 0f));
                        material.SetVector("_Wind", new Vector4(wind.r, wind.b, source.Float("_Wind_BlendScalar", 0f),
                            source.Float("_Wind_WindFrequency", 0f) * 2f));
                    }
                }
                SaveWeddingMaterial(material, folder, source.id);
            }
        }

        private static Material SaveWeddingMaterial(Material material, string folder, string id)
        {
            var path = folder + "/Materials/" + id + ".mat";
            var asset = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (asset == null)
            {
                AssetDatabase.CreateAsset(material, path);
                return material;
            }
            EditorUtility.CopySerialized(material, asset);
            Object.DestroyImmediate(material);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static WeddingCinematic BuildWeddingCinematic()
        {
            var file = AssetDatabase.LoadAssetAtPath<TextAsset>(WeddingActionFolder + "/action.json");
            if (file == null)
                return null;
            var data = JsonUtility.FromJson<WeddingActionSource>(file.text);
            PrepareWeddingMaterials(WeddingActionFolder, data.materials, data.textures);
            var root = new GameObject("Dawn Wedding Cinematic");
            try
            {
                var anchor = AddWeddingAnchor(root.transform, "Actors", data.actorAnchor);
                var effect = AddWeddingAnchor(root.transform, "Effects", data.effectAnchor);
                var production = root.AddComponent<WeddingCinematic>();
                // The native UI mounts a screen matte with a separate projection.
                // The desktop uses the uncropped 16:9 framing seen in the reference.
                production.Layers = data.motion.Where(track => track.mount != "near-camera").Select(track =>
                {
                    var container = track.mount == "anchor" ? anchor : track.mount == "effects" ? effect : root.transform;
                    var prefab = BuildPyroathEffect(track, WeddingActionFolder);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, container);
                    instance.transform.SetLocalPositionAndRotation(track.position, track.rotation);
                    instance.SetActive(false);
                    var motionRoot = string.IsNullOrEmpty(track.clipRoot) ? instance.transform : instance.transform.Find(track.clipRoot);
                    var clip = string.IsNullOrEmpty(track.clip) ? null : PrepareWeddingClip(track.clip, motionRoot);
                    if (track.label == "Commander" || track.label == "display-bouquet")
                        foreach (var mesh in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                            mesh.updateWhenOffscreen = true;
                    if (track.label == "Commander" && instance.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                        .Count(mesh => mesh.name is "R1Zhihuiguan01001Hand01" or "R1Zhihuiguan01001Hand02") != 2)
                        throw new InvalidDataException("Both commander gloves must be present in the original cinematic.");
                    return new WeddingCinematic.Layer
                    {
                        Target = instance, Motion = clip, Start = track.start, End = track.end, Seed = track.seed,
                        MotionRoot = motionRoot, ActorMount = container == root.transform ? track.mount : null,
                        FadePetals = track.label == "FxUiMain3dLuxiya03"
                    };
                }).ToArray();
                var commander = production.Layers[0].Target.transform;
                production.Ring = commander.GetComponentsInChildren<Transform>(true).Single(t => t.name == "R6LuxiyaMd019371Ring");
                production.RingStart = data.ringStart;
                production.RingEnd = data.ringEnd;
                production.RingMotion = PrepareWeddingClip("Ring", production.Ring);
                production.Ring.gameObject.SetActive(false);
                // Both props use the same source skeleton/materials. Keep the
                // first instance under the cinematic so it is destroyed with it.
                production.HeldRing = Object.Instantiate(production.Ring.gameObject, root.transform, false).transform;
                production.HeldRing.name = "Held Wedding Ring";
                production.HeldRingMotion = PrepareWeddingClip("HeldRing", production.HeldRing);
                production.HeldRingStart = data.heldRingStart;
                production.HeldRingEnd = data.heldRingEnd;
                production.PetalOpacity = LobbyTrackKey.CreateCurve(data.petalFade);
                return PrefabUtility.SaveAsPrefabAsset(root, WeddingCinematicPrefab).GetComponent<WeddingCinematic>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static AnimationClip PrepareWeddingClip(string name, Transform root)
        {
            var clip = LoadStagedAsset<AnimationClip>(WeddingActionFolder, "Animations/" + name + ".anim");
            // Props have no Animator controller and are sampled directly. A non-legacy
            // clip loses its direct curves when Unity cooks it for a player AssetBundle.
            clip.legacy = true;
            PreparePyroathDisplayCurves(root, clip);
            foreach (var binding in AnimationUtility.GetCurveBindings(clip).Where(b => b.type == typeof(Animator)))
                AnimationUtility.SetEditorCurve(clip, binding, null);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static Transform AddWeddingAnchor(Transform root, string name, WeddingPose pose)
        {
            var transform = new GameObject(name).transform;
            transform.SetParent(root, false);
            transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
            return transform;
        }

        [Serializable] private sealed class WeddingSource
        {
            public RadianceEffect model;
            public WeddingPreset[] presets;
            public int defaultPreset;
            public int[] farNode;
            public WeddingLens lens;
            public string stars;
            public int[] starNode;
            public WeddingSceneMotion[] animations;
            public ShimmerMaterial[] materials;
            public ShimmerTexture[] textures;
        }

        [Serializable] private sealed class WeddingStars
        {
            public Vector3[] centers;
            public float[] sizes;
            public Color[] colors;
        }

        [Serializable] private sealed class WeddingPreset
        {
            public WeddingGi info;
            public WeddingSky sky;
            public string skyCube, reflection;
            public string[] colors, masks;
            public WeddingBake[] bake;
        }

        [Serializable] private struct WeddingBake { public int[] node; public int index; public Vector4 offset; }
        [Serializable] private struct WeddingLens { public float FieldOfView, NearClipPlane, FarClipPlane; }
        [Serializable] private struct WeddingFog { public Color LinearFogColor; public float LinearFogStart, LinearFogEnd; }
        [Serializable] private struct WeddingMirror
        {
            public Vector3 Position;
            public float ClipPlaneOffset;
            public int OverrideTextureSize;
        }
        [Serializable] private struct WeddingPose { public Vector3 position; public Quaternion rotation; }
        [Serializable] private struct WeddingSceneMotion { public string clip; public int[] node; public int preset; }

        [Serializable] private sealed class WeddingGi
        {
            public Color XGlobalCharacterLightColor, XGlobalCharacterAmbientColor, XGlobalAmbientColor;
            public Color XGlobalCharacterNoShadowColor, XGlobalCharacterOneShadowColor;
            public Color XGlobalCharacterSkinNoShadowColor, XGlobalCharacterSkinOneShadowColor;
            public int XFixedCharacterLightDir, DistanceFog, HeightFog;
            public float XGlobalCharacterLightDir, XGlobalXCharacterLightDir, XGlobalCharacterLightIntensity;
            public float XGlobalAmbientIntensity, XGlobalCharSpecularIntensity, XShadowMeshHeight;
            public float DistanceFogIntensity, HeightFogIntensity;
            public WeddingFog FogLinear, FogLinearHeight;
            public WeddingMirror MirrorInfo;
        }

        [Serializable] private sealed class WeddingSky
        {
            public Color CubemapColor, FogColor, NightSkyColor, MieColor;
            public Color CubemapFogColor, RayleighColor, XGlobalCloudSunColor;
            public float CubemapBlendFactor, Brightness, SunTheta, SunPi, MieMultiplier, Directionality, XGlobalCloudSSSIntensity;
            public float CubemapFogIntensity, Fogginess, Contrast, RayleighMultiplier, XGlobalCloudSSSPower;
            public int UseCloudSSS;
        }

        [Serializable] private sealed class WeddingActionSource
        {
            public WeddingPose actorAnchor, effectAnchor;
            public WeddingMotion[] motion;
            public float ringStart, ringEnd, heldRingStart, heldRingEnd;
            public LobbyTrackKey[] petalFade;
            public ShimmerMaterial[] materials;
            public ShimmerTexture[] textures;
        }

        [Serializable] private sealed class WeddingMotion : RadianceEffect
        {
            public string clip, clipRoot;
            public float start, end;
            public int seed;
            public Vector3 position;
            public Quaternion rotation;
        }
    }
}
