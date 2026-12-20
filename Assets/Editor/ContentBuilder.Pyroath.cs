using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PGRDesktop.Characters;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PGRDesktop.Editor
{
    public static partial class ContentBuilder
    {
        internal const string PyroathFolder = "Assets/Content/Private/Characters/Pyroath";
        internal const string PyroathId = LobbyActions.PyroathCharacterId;
        private const string PyroathModelName = "R6LuxiyaMd010031";
        private const string PyroathSharedPartPrefix = "R6LuxiyaMd010011";
        internal const string PyroathFbx = PyroathFolder + "/" + PyroathModelName + ".fbx";
        internal const string PyroathMaskFolder = PyroathFolder + "/ShadingMasks";
        private const string PyroathPrefab = PyroathFolder + "/Prefabs/" + PyroathModelName + ".prefab";
        private const string PyroathMaterialFolder = PyroathFolder + "/Materials/PrimoToon";
        private const string PyroathFaceRamp = "Assets/Content/Rendering/R6LuxiyaFaceRamp.png";
        private const string PyroathDisplayClip = PyroathFolder + "/StandAct0101.anim";
        private const string PyroathIdleClip = PyroathFolder + "/PyroathIdle.anim";
        private const string PyroathController = PyroathFolder + "/PyroathDisplay.controller";

        [MenuItem("PGR Desktop/Build Pyroath Character")]
        public static void BuildPyroath()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CharacterThumbnailBuilder.CatalogPath);
            if (catalog == null)
            {
                throw new InvalidOperationException("Build the Home stage before adding Pyroath.");
            }

            ContentImport.ConfigurePyroath();
            BuildPyroathPrefab();
            ApplyPyroathRoster(catalog);
            CharacterThumbnailBuilder.BuildAll(catalog, PyroathId);

            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("PGR Desktop/Import Pyroath Lobby Actions")]
        public static void ImportPyroathLobbyActions()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PyroathPrefab);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PyroathController);
            var stateMachine = controller != null ? controller.layers[0].stateMachine : null;
            var idle = stateMachine != null ? stateMachine.defaultState : null;
            if (prefab == null || idle == null || idle.name != LobbyActions.IdleState)
            {
                throw new InvalidOperationException("Build Pyroath and its display idle before importing lobby actions.");
            }

            const string sourceFolder = "tools/PGRDesktop/work/pyroath-idle";
            const string destinationFolder = PyroathFolder + "/LobbyActions";
            foreach (var action in LobbyActions.All)
            {
                var source = $"{sourceFolder}/{action.State}.anim";
                if (!File.Exists(source))
                {
                    throw new FileNotFoundException("Pyroath lobby animation export is missing.", source);
                }
            }

            EnsureFolder(destinationFolder);
            var clips = new List<AnimationClip>();
            foreach (var action in LobbyActions.All)
            {
                var path = $"{destinationFolder}/{action.State}.anim";
                File.Copy($"{sourceFolder}/{action.State}.anim", path, overwrite: true);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null || clip.length <= 0f)
                {
                    throw new InvalidOperationException("Could not import Pyroath lobby animation: " + path);
                }

                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = false;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                PreparePyroathDisplayCurves(prefab.transform, clip);
                clip.EnsureQuaternionContinuity();
                EditorUtility.SetDirty(clip);
                clips.Add(clip);
                Debug.Log($"[PGRDesktop] Imported {clip.name} ({clip.length:F2}s).");
            }

            for (var index = 0; index < clips.Count; index++)
            {
                var name = LobbyActions.All[index].State;
                var state = stateMachine.states.FirstOrDefault(child => child.state.name == name).state
                    ?? stateMachine.AddState(name, new Vector3(430f + 220f * (index / 5), 60f * (1 + index % 5), 0f));
                state.motion = clips[index];
                var transition = state.transitions.FirstOrDefault(item => item.destinationState == idle)
                    ?? state.AddTransition(idle);
                transition.hasExitTime = true;
                transition.exitTime = 1f;
                transition.hasFixedDuration = true;
                transition.duration = 0.18f;
                EditorUtility.SetDirty(transition);
                EditorUtility.SetDirty(state);
            }

            EditorUtility.SetDirty(stateMachine);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("PGR Desktop/Refresh Pyroath Materials")]
        public static void RefreshPyroathMaterials()
        {
            var bindings = LoadMaterialBindings(PyroathFolder + "/materials-010031.json");
            EnsureFolder(PyroathMaterialFolder);
            foreach (var binding in bindings.Values)
            {
                var prefix = binding.Name.StartsWith(PyroathModelName, StringComparison.Ordinal)
                    ? PyroathModelName : PyroathSharedPartPrefix;
                BuildPyroathMaterial(PyroathMaterialFolder, binding.Name.Substring(prefix.Length), binding);
            }
            AssetDatabase.SaveAssets();
        }

        private static void BuildPyroathPrefab()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(PyroathFbx);
            if (model == null)
            {
                throw new InvalidOperationException("Pyroath model is missing: " + PyroathFbx);
            }

            EnsureFolder(PyroathMaterialFolder);
            EnsureFolder(PyroathFolder + "/Prefabs");
            var bindings = LoadMaterialBindings(PyroathFolder + "/materials-010031.json");
            var instance = UnityEngine.Object.Instantiate(model);
            instance.name = PyroathModelName;
            try
            {
                var renderers = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var visibleParts = 0;
                foreach (var renderer in renderers)
                {
                    var prefix = renderer.name.StartsWith(PyroathModelName, StringComparison.Ordinal)
                        ? PyroathModelName
                        : PyroathSharedPartPrefix;
                    if (!renderer.name.StartsWith(prefix, StringComparison.Ordinal))
                    {
                        // The combat prefab includes four detached weapon meshes.
                        renderer.gameObject.SetActive(false);
                        continue;
                    }

                    var part = renderer.name.Substring(prefix.Length);
                    if (part.StartsWith("Engine", StringComparison.Ordinal))
                    {
                        renderer.gameObject.SetActive(false);
                        continue;
                    }

                    if (!bindings.TryGetValue(renderer.name, out var binding))
                    {
                        throw new InvalidOperationException("Missing Pyroath material binding for " + renderer.name);
                    }

                    renderer.sharedMaterials = new[] { BuildPyroathMaterial(PyroathMaterialFolder, part, binding) };
                    if (part == "Face")
                    {
                        var head = instance.GetComponentsInChildren<Transform>().Single(bone => bone.name == "Bip001Head");
                        renderer.gameObject.AddComponent<FaceLightingBasis>().Configure(head, instance.transform);
                    }
                    renderer.shadowCastingMode = part == "Eye" || part == "Alpha"
                        ? UnityEngine.Rendering.ShadowCastingMode.Off
                        : UnityEngine.Rendering.ShadowCastingMode.On;
                    visibleParts++;
                }

                if (visibleParts != 10)
                {
                    throw new InvalidOperationException($"Expected ten Pyroath display meshes, found {visibleParts}.");
                }

                SetLayerRecursively(instance, ChemistryCharacterLayer);
                if (!ConfigurePyroathIdle(instance))
                {
                    PosePyroathArms(instance.transform);
                }
                if (PrefabUtility.SaveAsPrefabAsset(instance, PyroathPrefab) == null)
                {
                    throw new InvalidOperationException("Could not save Pyroath prefab.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static Material BuildPyroathMaterial(string materialFolder, string part, MaterialBinding binding)
        {
            var albedoPath = TexturePath(PyroathFolder, binding.Textures["_MainTex"]);
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            if (albedo == null)
            {
                throw new InvalidOperationException("Missing Pyroath albedo: " + albedoPath);
            }

            if (part == "Eye" || part == "Alpha")
            {
                var overlay = CreateOverlayMaterial(materialFolder, "M_" + binding.Name, albedoPath, binding.Floats);
                overlay.color = part == "Eye" ? new Color(0.88f, 0.90f, 0.89f) : Color.white;
                overlay.SetFloat("_AlphaHighlight", part == "Eye" ? 0.040f : 0f);
                overlay.SetFloat("_ShadowFill", part == "Eye" ? 0.012f : 0f);
                return overlay;
            }

            var shader = Shader.Find(PrimoToonTrialBuilder.ShaderName);
            if (shader == null)
            {
                throw new InvalidOperationException("PrimoToon shader is missing.");
            }

            var materialPath = materialFolder + "/M_" + binding.Name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, materialPath);
            }

            material.shader = shader;
            var bump = binding.Textures.TryGetValue("_BumpMap", out var normalName)
                ? AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(PyroathFolder, normalName))
                : null;
            var lightMap = binding.Textures.TryGetValue("_MaskTex", out var maskName)
                ? AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(part == "Face" ? PyroathFolder : PyroathMaskFolder, maskName))
                : null;
            if (lightMap == null)
            {
                throw new InvalidOperationException("Missing Pyroath light map for " + binding.Name);
            }

            PrimoToonTrialBuilder.ConfigurePgrBase(material, albedo, lightMap, bump);
            material.SetFloat("_SpecMulti", 0f);
            material.SetFloat("_MainTexAlphaUse", 0f);
            material.SetFloat("_UseMaterial2", 0f);
            material.SetFloat("_UseMaterial3", 0f);
            material.SetFloat("_UseMaterial4", 0f);
            material.SetFloat("_UseMaterial5", 0f);
            // The game packs exposed cloth at G=89; PrimoToon uses 0.72 as unoccluded fabric.
            material.SetFloat("_PGRAOScale", 0.72f * 255f / 89f);
            material.SetFloat("_EnvironmentLightingStrength", 0.24f);
            material.SetFloat("_PGRClothShadowWidth", 0.115f);
            material.SetFloat("_LightArea", 0.72f);
            material.SetFloat("_BumpScale", 0.65f);
            material.SetFloat("_OutlineType", 1f);
            material.SetFloat("_OutlineWidth", 0.0026f);
            material.SetColor("_OutlineColor", new Color(0.20f, 0.21f, 0.23f));

            var shadow = new Color(0.70f, 0.74f, 0.76f);
            var tint = new Color(0.92f, 0.925f, 0.93f);
            if (part == "Face" || part == "Body")
            {
                PrimoToonTrialBuilder.ConfigurePgrSurface(material, PrimoToonTrialBuilder.Surface.Skin);
                var face = part == "Face";
                tint = face ? new Color(0.903f, 0.999f, 1.036f) : new Color(0.889f, 0.978f, 1.010f);
                shadow = face ? new Color(0.95f, 0.88f, 0.80f) : new Color(0.87f, 0.82f, 0.79f);
                material.SetVector("_PGRSurfaceLighting", face
                    ? new Vector4(0.045f, 0.05f, 0f, 22f)
                    : new Vector4(0.075f, 0.12f, 0.004f, 22f));
                material.SetFloat("_LightArea", 0.61f);
                material.SetFloat("_PGRClothShadowWidth", 0.26f);
                material.SetFloat("_BumpScale", 0.30f);
                material.SetFloat("_OutlineType", face ? 1f : 0f);
                if (face)
                {
                    material.SetFloat("_OutlineWidth", 0.0062f);
                    material.SetColor("_OutlineColor", new Color(0.35f, 0.21f, 0.21f));
                    var ramp = AssetDatabase.LoadAssetAtPath<Texture2D>(PyroathFaceRamp);
                    if (ramp == null)
                    {
                        throw new InvalidOperationException("Missing Pyroath face ramp.");
                    }

                    material.SetTexture("_PGRFaceRamp", ramp);
                    material.SetFloat("_PGRFaceRampStrength", 0.24f);
                    material.SetColor("_PGREarShadowTint", new Color(0.737f, 0.649f, 0.624f, 1f));
                    material.SetVector("_PGRFaceDetail", new Vector4(0.072f, 0.27f, 1f, 0.32f));
                    // The teeth and inner mouth wall occupy a separate strip below the front lip UVs.
                    material.SetVector("_PGRFaceOutlineCutout", new Vector4(0.50f, 0.42f, 0.095f, 0.105f));
                    material.SetVector("_PGRFaceOutlineInnerMouth", new Vector4(0.50f, 0.0362f, 0.337f, 0.0362f));
                    // Both animated eyelid shells use mirrored islands on the face atlas.
                    material.SetVector("_PGRFaceEyelidOutlineCutout", new Vector4(0.262f, 0.149f, 0.105f, 0.083f));
                    // Fade the hull through the lower face atlas where the jaw meets the neck.
                    material.SetVector("_PGRFaceJawOutlineFade", new Vector4(0.178f, 0.192f, 0.31f, 0.46f));
                    material.SetFloat("_EnvironmentLightingStrength", 0.17f);
                }
                else
                {
                    // Body vertex red isolates the occluded neck beneath the jaw.
                    material.SetColor("_PGRVertexOcclusionTint", new Color(0.982f, 0.926f, 0.953f));
                }
            }
            else if (part.StartsWith("Hair", StringComparison.Ordinal))
            {
                var fringe = part == "Hair01";
                // Shape the hair with diffuse lighting and keep the sheen on the masked strands.
                material.SetVector("_PGRSurfaceLighting", fringe
                    ? new Vector4(0.12f, 0.18f, 0f, 26f)
                    : new Vector4(0.075f, 0.18f, 0f, 26f));
                tint = fringe ? new Color(0.85f, 0.86f, 0.865f) : new Color(0.85f, 0.89f, 0.92f);
                shadow = fringe ? new Color(0.70f, 0.72f, 0.74f) : new Color(0.69f, 0.73f, 0.75f);
                material.SetFloat("_LightArea", fringe ? 0.70f : 0.66f);
                material.SetFloat("_PGRClothShadowWidth", fringe ? 0.085f : 0.063f);
                var hasStrandMask = binding.Floats.TryGetValue("IF_MAIN_ALPHA_FOR_SHADOWMASK", out var useAlpha)
                    && useAlpha > 0f;
                material.SetFloat("_PGRHairShadowStrength", hasStrandMask ? (fringe ? 0.30f : 0.52f) : 0f);
                material.SetColor("_PGRHairSheen", new Color(0.43f, 0.44f, 0.55f, hasStrandMask && fringe ? 0.25f : 0f));
                material.SetFloat("_PGRHairHighlightMask", fringe ? 1f : 0f);
                material.SetFloat("_OutlineWidth", fringe ? 0.0026f : 0.0034f);
                material.SetColor("_OutlineColor", new Color(0.15f, 0.15f, 0.16f));
                if (binding.Textures.TryGetValue("_HairHETTex", out var highlightName))
                {
                    var highlight = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(PyroathFolder, highlightName));
                    material.SetTexture("_HairHETTex", highlight);
                    material.SetFloat("_HairHETStrength", highlight != null ? 0.42f : 0f);
                    material.SetColor("_HairHETTint", new Color(2.2f, 1.85f, 1.22f));
                }
            }
            else
            {
                var surface = part == "Baoshi" || part == "Metal"
                    ? PrimoToonTrialBuilder.Surface.Hard
                    : PrimoToonTrialBuilder.Surface.Fabric;
                PrimoToonTrialBuilder.ConfigurePgrSurface(material, surface, highlightMaskStrength: 0.65f);
                if (surface == PrimoToonTrialBuilder.Surface.Fabric)
                {
                    var upper = part == "Upper";
                    tint = upper ? new Color(0.941f, 0.946f, 0.951f) : new Color(0.936f, 0.941f, 0.946f);
                    shadow = upper ? new Color(0.68f, 0.71f, 0.76f) : new Color(0.60f, 0.65f, 0.70f);
                    material.SetFloat("_LightArea", upper ? 0.725f : 0.705f);
                    material.SetFloat("_PGRClothShadowWidth", upper ? 0.135f : 0.128f);
                    material.SetFloat("_PGRClothAOFloor", upper ? 0.70f : 0.68f);
                    material.SetFloat("_PGRClothFill", upper ? 0.033f : 0.012f);
                    material.SetVector("_PGRClothMidtone", upper
                        ? new Vector4(0.79f, 0.81f, 0.84f, 0.600f)
                        : new Vector4(0.76f, 0.80f, 0.84f, 0.605f));
                    material.SetVector("_PGRSurfaceLighting", upper
                        ? new Vector4(0.22f, 0.34f, 0f, 16f)
                        : new Vector4(0.25f, 0.29f, 0f, 16f));
                    material.SetFloat("_BumpScale", upper ? 0.68f : 0.65f);
                }
                else
                {
                    tint = Color.white;
                    material.SetFloat("_BumpScale", part == "Metal" ? 0.76f : 0.88f);
                    if (part == "Metal")
                    {
                        material.SetVector("_PGRSurfaceLighting", new Vector4(0.16f, 0.24f, 0.016f, 42f));
                    }
                }
                ConfigurePyroathReflection(material, part, binding);
            }

            material.SetColor("_PGRDiffuseTint", tint);
            material.SetColor("_FirstShadowMultColor", shadow);
            material.SetColor("_CoolShadowMultColor", shadow);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ConfigurePyroathReflection(Material material, string part, MaterialBinding binding)
        {
            material.SetFloat("_PGRMetallic", 0f);
            material.SetColor("_PGRReflectionColor", Color.clear);
            var gem = part == "Baoshi";
            var metal = part == "Metal";
            if (!binding.Textures.TryGetValue("_CubeMap", out var cubeName))
            {
                return;
            }

            var cubePath = PyroathFolder + "/Reflections/" + cubeName + ".dds";
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(cubePath);
            if (cube == null)
            {
                throw new InvalidOperationException("Missing Pyroath reflection cubemap: " + cubePath);
            }

            binding.Floats.TryGetValue("_Metallic", out var metallic);
            binding.Floats.TryGetValue("_Roughness", out var roughness);
            material.SetTexture("_PGRReflectionCube", cube);
            material.SetFloat("_PGRReflectionMip", gem ? 1.4f : metal ? Mathf.Lerp(2.25f, 4.8f, Mathf.Clamp01(roughness)) : 4f);
            material.SetFloat("_PGRMetallic", gem ? 0f : Mathf.Clamp01(metal ? metallic * 0.78f : metallic * 0.30f));
            material.SetFloat("_PGRMetallicMaskStrength", metal ? 0f : 1f);
            material.SetFloat("_Shininess", gem ? 36f : metal ? 39f : 18f);
            material.SetColor("_PGRReflectionColor", gem ? new Color(1f, 0.94f, 0.82f, 0.30f)
                : metal ? new Color(0.97f, 0.99f, 1f, 0.58f)
                : new Color(0.94f, 0.97f, 1f, 0.065f));

            var reflectionMask = binding.Textures.TryGetValue("_PBRMask", out var maskName)
                ? AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(PyroathFolder, maskName))
                : null;
            material.SetTexture("_PGRReflectionMask", reflectionMask);
            material.SetFloat("_PGRReflectionMaskStrength", reflectionMask == null ? 0f : metal ? 0.28f : 0.9f);

            if (gem)
            {
                var matCap = binding.Textures.TryGetValue("_MatCapTex", out var matCapName)
                    ? AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath(PyroathFolder, matCapName))
                    : null;
                material.SetTexture("_PGRMatCap", matCap);
                material.SetFloat("_PGRMatCapStrength", matCap != null ? 0.41f : 0f);
                binding.Floats.TryGetValue("_EmissionIntensity", out var emission);
                material.SetColor("_PGRMatCapEmission", new Color(0.94f, 0.68f, 0.42f, emission * 0.078f));
            }
        }

        private static bool ConfigurePyroathIdle(GameObject instance)
        {
            var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(PyroathDisplayClip);
            if (source == null)
            {
                Debug.LogWarning("[PGRDesktop] Pyroath display clip is missing: " + PyroathDisplayClip);
                return false;
            }

            var idle = UnityEngine.Object.Instantiate(source);
            idle.name = source.name;
            var settings = AnimationUtility.GetAnimationClipSettings(idle);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(idle, settings);
            PreparePyroathDisplayCurves(instance.transform, idle);
            idle.EnsureQuaternionContinuity();

            var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(PyroathIdleClip);
            if (saved == null)
            {
                AssetDatabase.CreateAsset(idle, PyroathIdleClip);
                saved = idle;
            }
            else
            {
                EditorUtility.CopySerialized(idle, saved);
                UnityEngine.Object.DestroyImmediate(idle);
            }
            saved.name = source.name;

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PyroathController)
                ?? AnimatorController.CreateAnimatorControllerAtPath(PyroathController);
            var stateMachine = controller.layers[0].stateMachine;
            var state = stateMachine.states.FirstOrDefault(child => child.state.name == LobbyActions.IdleState).state
                ?? stateMachine.AddState(LobbyActions.IdleState);
            state.motion = saved;
            stateMachine.defaultState = state;
            EditorUtility.SetDirty(saved);
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(stateMachine);

            var animator = instance.GetComponent<Animator>();
            if (animator == null || animator.avatar == null || !animator.avatar.isValid)
            {
                throw new InvalidOperationException("Pyroath is missing its Generic avatar.");
            }

            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.runtimeAnimatorController = controller;
            return true;
        }

        private static void PreparePyroathDisplayCurves(Transform root, AnimationClip clip)
        {
            const string prefix = "blendShape.";
            var bindings = new List<EditorCurveBinding>();
            var curves = new List<AnimationCurve>();
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                var adjusted = FlattenNonFiniteTangents(curve);
                var target = binding;
                if (binding.type == typeof(SkinnedMeshRenderer) &&
                    binding.propertyName.StartsWith(prefix, StringComparison.Ordinal) &&
                    uint.TryParse(binding.propertyName.Substring(prefix.Length), out var hash))
                {
                    var mesh = root.Find(binding.path)?.GetComponent<SkinnedMeshRenderer>()?.sharedMesh;
                    var shapeName = mesh == null ? null : Enumerable.Range(0, mesh.blendShapeCount)
                        .Select(mesh.GetBlendShapeName)
                        .FirstOrDefault(name => unchecked((uint)Animator.StringToHash(name)) == hash);
                    if (shapeName == null)
                    {
                        throw new InvalidOperationException($"Pyroath blend shape {hash} is missing on {binding.path}.");
                    }

                    bindings.Add(binding);
                    curves.Add(null);
                    target = EditorCurveBinding.FloatCurve(binding.path, binding.type, prefix + shapeName);
                    adjusted = true;
                }

                if (adjusted)
                {
                    bindings.Add(target);
                    curves.Add(curve);
                }
            }

            AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
        }

        private static bool FlattenNonFiniteTangents(AnimationCurve curve)
        {
            // The text export emits non-finite tangents on some channels of the packed transform curves.
            var keys = curve.keys;
            var adjusted = false;
            for (var index = 0; index < keys.Length; index++)
            {
                if (float.IsNaN(keys[index].inTangent) || float.IsInfinity(keys[index].inTangent))
                {
                    keys[index].inTangent = 0f;
                    adjusted = true;
                }
                if (float.IsNaN(keys[index].outTangent) || float.IsInfinity(keys[index].outTangent))
                {
                    keys[index].outTangent = 0f;
                    adjusted = true;
                }
            }

            if (adjusted)
            {
                curve.keys = keys;
            }
            return adjusted;
        }

        private static void PosePyroathArms(Transform root)
        {
            var bones = root.GetComponentsInChildren<Transform>(true);
            foreach (var side in new[] { "L", "R" })
            {
                var upper = bones.Single(bone => bone.name == "Bip001" + side + "UpperArm");
                var forearm = bones.Single(bone => bone.name == "Bip001" + side + "Forearm");
                var hand = bones.Single(bone => bone.name == "Bip001" + side + "Hand");
                var outward = Mathf.Sign(root.InverseTransformPoint(forearm.position).x - root.InverseTransformPoint(upper.position).x);
                // Relax the bind pose in checkouts with model assets only.
                AimBone(upper, forearm, root.TransformDirection(new Vector3(outward * 0.24f, -1f, 0f)));
                AimBone(forearm, hand, root.TransformDirection(new Vector3(outward * 0.13f, -1f, 0.12f)));
            }
        }

        private static void AimBone(Transform bone, Transform joint, Vector3 direction)
        {
            bone.rotation = Quaternion.FromToRotation(joint.position - bone.position, direction) * bone.rotation;
        }

        private static void ApplyPyroathRoster(CharacterCatalog catalog)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PyroathPrefab);
            if (prefab == null)
            {
                return;
            }

            catalog.Characters.RemoveAll(character => character != null && (character.Id == PyroathId || character.Id == "changyu"));
            var luxiya = catalog.Get("luxiya");
            if (luxiya != null)
            {
                foreach (var skin in luxiya.Skins)
                {
                    skin.PreviewOnly = true;
                }
            }

            var pyroath = new CharacterDefinition(PyroathId, "露西亚-誓炎", "default", "hangar",
                new[] { new SkinDefinition("default", "泛用型·终", prefab) });
            ApplyShimmerSkin(pyroath);
            ApplyRadianceSkin(pyroath);
            ApplyDawnSkin(pyroath);
            catalog.Characters.Insert(0, pyroath);
        }
    }
}
