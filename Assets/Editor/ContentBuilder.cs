using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PGRDesktop.Editor
{
    /// <summary>
    /// Builds the Task 6 content stage: character materials, hangar materials, idle animator and the
    /// composition inside Assets/Scenes/Home.unity. Everything here operates on the local (git
    /// ignored) private content; the committed repository only holds this builder.
    /// </summary>
    public static partial class ContentBuilder
    {
        public const string CharacterFbx = "Assets/Content/Private/Characters/Honglian/R1LuxiyaMd010011.fbx";
        public const string CharacterMaterialFolder = "Assets/Content/Private/Characters/Honglian/Materials";
        public const string HangarSceneFolder = "Assets/Content/Private/Scenes/Hangar";
        public const string SceneFbx = "Assets/Content/Private/Scenes/Hangar/UiMain3d.fbx";
        public const string SceneMaterialFolder = "Assets/Content/Private/Scenes/Hangar/Materials";
        public const string IdleClipPath = "Assets/Content/Private/Characters/Honglian/Idle_Loop.anim";
        public const string ControllerPath = "Assets/Content/Private/Characters/Honglian/LuxiyaIdle.controller";
        public const string SecondaryFolder = "Assets/Content/Private/Characters/LuxiyaR3";
        public const string SecondaryFbx = SecondaryFolder + "/r3luxiyamd019071.fbx";
        public const string SecondaryMaterialFolder = SecondaryFolder + "/Materials";
        public const string SecondaryIdleClipPath = SecondaryFolder + "/Idle_Loop.anim";
        public const string SecondaryControllerPath = SecondaryFolder + "/R3LuxiyaDisplay.controller";
        public const string SecondaryPrefabPath = SecondaryFolder + "/Prefabs/R3LuxiyaMd019071.prefab";
        public const string ThirdFolder = "Assets/Content/Private/Characters/Changyu";
        public const string ThirdFbx = ThirdFolder + "/r2changyumd010011.fbx";
        public const string ThirdMaterialFolder = ThirdFolder + "/Materials";
        public const string ThirdIdleClipPath = ThirdFolder + "/Idle_Loop.anim";
        public const string ThirdControllerPath = ThirdFolder + "/R2ChangyuDisplay.controller";
        public const string ThirdPrefabPath = ThirdFolder + "/Prefabs/R2ChangyuMd010011.prefab";
        public const string StageName = "Stage";

        [MenuItem("PGR Desktop/5. Probe Idle Clip Root Motion")]
        public static void ProbeIdleClipRootMotion()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
            if (clip == null)
            {
                Debug.LogWarning("[PGRDesktop] loop clip not found");
                return;
            }

            var count = 0;
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.propertyName != "m_LocalPosition" && binding.propertyName != "m_LocalRotation")
                {
                    continue;
                }

                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (curve == null || curve.length == 0)
                {
                    continue;
                }

                var first = curve.keys[0].value;
                var last = curve.keys[curve.length - 1].value;
                if (count < 40 || Mathf.Abs(first) > 10f || Mathf.Abs(last) > 10f)
                {
                    Debug.Log($"[PGRDesktop] clip curve path='{binding.path}' prop={binding.propertyName} keys={curve.length} first={first} last={last}");
                    count++;
                }
            }

            Debug.Log($"[PGRDesktop] total logged curves: {count}");
        }
        [MenuItem("PGR Desktop/4. Build Home Stage")]
        public static void BuildAll()
        {
            if (!File.Exists(CharacterFbx) || !File.Exists(SceneFbx))
            {
                Debug.LogWarning("[PGRDesktop] private content missing; stage build skipped.");
                return;
            }

            EnsureFolder(CharacterMaterialFolder);
            EnsureFolder(SceneMaterialFolder);
            ContentImport.ReimportHangarNormalMapsIfNeeded();

            var characterMaterials = BuildCharacterMaterials();
            var controller = BuildIdleController();
            BuildExtraCharacters();
            ComposeScene(characterMaterials, controller);
            if (Shader.Find(".festivity/PrimoToon") != null &&
                Directory.Exists("Assets/Content/Private/Characters/Honglian/PrimoToonTrial"))
            {
                PrimoToonTrialBuilder.Build();
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PGRDesktop] home stage built.");
        }

        private static void EnsureFolder(string path)
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                var parent = Path.GetDirectoryName(path).Replace('\\', '/');
                var name = Path.GetFileName(path);
                if (!AssetDatabase.IsValidFolder(parent))
                {
                    EnsureFolder(parent);
                }

                AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static string TexturePath(string folder, string name)
        {
            return folder + "/" + name + ".png";
        }

        private static Material CreateSceneMaterial(string folder, string name, string albedoPath, string normalPath = null, float lightmapIntensity = 0.55f, float ambient = 0.16f)
        {
            var assetPath = folder + "/" + name + ".mat";
            var shader = Shader.Find("PGRDesktop/Environment") ?? Shader.Find("Standard");
            var material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            material.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath));
            material.SetFloat("_LightMapIntensity", lightmapIntensity);
            if (name.StartsWith("M_UiSceneMain02", System.StringComparison.OrdinalIgnoreCase))
            {
                material.SetColor("_Color", new Color(0.70f, 0.82f, 0.95f, 1f));
            }
            material.SetFloat("_Ambient", ambient);
            material.SetFloat("_Glossiness", 0.12f);
            if (!string.IsNullOrEmpty(normalPath))
            {
                material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
                material.EnableKeyword("_NORMALMAP");
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateMaterial(string folder, string name, string albedoPath, string normalPath = null, Color? tint = null)
        {
            var assetPath = folder + "/" + name + ".mat";
            var shader = Shader.Find("PGRDesktop/Character") ?? Shader.Find("Standard");
            var material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            material.mainTexture = albedo;
            material.color = tint ?? Color.white;
            material.SetFloat("_Glossiness", 0.18f);
            material.SetFloat("_Metallic", 0f);
            if (material.HasProperty("_Cull"))
            {
                material.SetFloat("_Cull", 0f);
            }

            if (!string.IsNullOrEmpty(normalPath))
            {
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                if (normal != null)
                {
                    material.SetTexture("_BumpMap", normal);
                    material.EnableKeyword("_NORMALMAP");
                }
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateOverlayMaterial(string folder, string name, string albedoPath, Dictionary<string, float> floats)
        {
            var assetPath = folder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                material = new Material(Shader.Find("PGRDesktop/CharacterOverlay") ?? Shader.Find("Sprites/Default"));
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else if (material.shader.name != "PGRDesktop/CharacterOverlay")
            {
                material.shader = Shader.Find("PGRDesktop/CharacterOverlay") ?? material.shader;
            }

            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            var isEyeMaterial = name.IndexOf("Eye", System.StringComparison.OrdinalIgnoreCase) >= 0;
            material.SetColor("_Color", isEyeMaterial ? new Color(0.85f, 0.72f, 0.80f) : Color.white);
            material.SetFloat("_LightColorIntensity", 1f);
            material.SetFloat("_AlphaBoost", isEyeMaterial ? 1f : 1.2f);
            material.SetFloat("_Opaque", isEyeMaterial ? 1f : 0f);
            material.SetFloat("_HETMatcap", isEyeMaterial ? 1f : 0f);
            material.SetFloat("_SrcBlend", isEyeMaterial ? 1f : 5f);
            material.SetFloat("_DstBlend", isEyeMaterial ? 0f : 10f);
            material.SetFloat("_ZWrite", isEyeMaterial ? 1f : 0f);
            if (isEyeMaterial)
            {
                material.SetColor("_ShadowColor", Color.white);
            }
            material.renderQueue = isEyeMaterial ? 2000 : 3010;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void TuneCharacterMaterial(Material material, MaterialBinding binding)
        {
            var materialName = binding.Name;
            var isHair = materialName.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0;
            var isEye = materialName.IndexOf("Eye", StringComparison.OrdinalIgnoreCase) >= 0;
            var isFace = materialName.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0;
            var isSkin = isFace || isEye || materialName.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0;

            // The dump carries the real shader parameters (thresholds, rim, specular, skin rate ...).
            foreach (var pair in binding.Floats)
            {
                material.SetFloat(pair.Key, pair.Value);
            }

            material.SetFloat("_Cutoff", isHair ? 0.35f : 0f);
            material.SetFloat("_AOScale", 1f);
            material.SetColor("_ShadowColor", isFace ? new Color(0.62f, 0.55f, 0.58f) : new Color(0.55f, 0.58f, 0.66f));
            material.SetColor("_RimColor", isHair ? new Color(0.55f, 0.16f, 0.18f) : new Color(0.62f, 0.66f, 0.78f));
            material.SetFloat("_OutlineVertexWidth", 1f);

            // Tricks from the PGR V1 breakdown: two layer shadow on skin/hair, hair shadow offset from
            // ILM.g and a softly thresholded PBR highlight on the cloth materials.
            if (material.HasProperty("_SecondShadowStrength"))
            {
                material.SetFloat("_SecondShadowStrength", isSkin ? 0.72f : (isHair ? 0.62f : 0.48f));
                material.SetFloat("_SecondShadow", isSkin ? 0.58f : 0.62f);
                material.SetColor("_SecondShadowColor", isFace ? new Color(0.52f, 0.44f, 0.50f) : new Color(0.50f, 0.52f, 0.66f));
            }

            if (isHair && material.HasProperty("_HairShadowOffset"))
            {
                material.SetFloat("_HairShadowOffset", 0.32f);
            }

            if (!isSkin && !isHair && material.HasProperty("_SpecularThreshold"))
            {
                material.SetFloat("_SpecularThreshold", 0.06f);
                material.SetFloat("_SpecularSoftness", 0.12f);
                material.SetFloat("_SpecularIntensity", 1.6f);
            }

            if (isHair)
            {
                material.SetColor("_OutlineColor", new Color(0.04f, 0.035f, 0.045f));
                material.SetFloat("_OutlineWidth", 0.0024f);
                // Rim intensity comes from the real material table below.
            }
            else if (isSkin)
            {
                material.SetColor("_OutlineColor", new Color(0.24f, 0.15f, 0.14f));
                material.SetFloat("_OutlineWidth", 0.001f);
                if (isEye)
                {
                    material.SetFloat("_Roughness", 0.45f);
                }

                if (isFace)
                {
                    // Keep the real face specular values from the material table (intensity 25.2,
                    // shininess 5) instead of flattening them.
                    material.SetColor("_Color", new Color(0.94f, 0.94f, 0.98f, 1f));
                }
            }
            else
            {
                material.SetColor("_OutlineColor", new Color(0.05f, 0.045f, 0.055f));
                material.SetFloat("_OutlineWidth", 0.0022f);
            }

            if (!material.HasProperty("_FirstShadow"))
            {
                material.SetFloat("_FirstShadow", 0.5f);
            }

            ConvertToLilToon(material, isHair, isFace, isEye);
        }


        /// <summary>
        /// Replaces the custom PGR-ish character shader with the much more mature open source lilToon
        /// (MIT) shader, keeping the extracted albedo/normal textures and configuring a clean anime
        /// preset: soft two step shadow, tinted outline, subtle rim. Overlay materials keep their own
        /// transparent shader.
        /// </summary>
        private static void ConvertToLilToon(Material material, bool isHair, bool isFace, bool isEye)
        {
            if (material == null || material.shader == null ||
                material.shader.name.ToLowerInvariant().Contains("overlay"))
            {
                return;
            }

            // Eyes keep the extracted overlay shading: the iris highlight does not survive a generic
            // toon shader conversion.
            if (isEye)
            {
                return;
            }

            var shader = Shader.Find("lilToon");
            if (shader == null)
            {
                return;
            }

            var main = material.GetTexture("_MainTex") ?? material.mainTexture;
            var bump = material.GetTexture("_BumpMap");
            var color = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;

            material.shader = shader;
            material.SetTexture("_MainTex", main);
            material.SetColor("_Color", color);

            if (bump != null && material.HasProperty("_UseBumpMap"))
            {
                material.SetFloat("_UseBumpMap", 1f);
                material.SetTexture("_BumpMap", bump);
                material.SetFloat("_BumpScale", 1f);
            }

            if (material.HasProperty("_UseShadow"))
            {
                material.SetFloat("_UseShadow", 1f);
                material.SetColor("_ShadowColor", isFace ? new Color(0.86f, 0.83f, 0.87f) : new Color(0.58f, 0.60f, 0.70f));
                material.SetColor("_Shadow2ndColor", isFace ? new Color(0.74f, 0.70f, 0.76f) : new Color(0.46f, 0.48f, 0.58f));
                material.SetFloat("_ShadowBorder", 0.5f);
                material.SetFloat("_ShadowBlur", 0.22f);
                material.SetFloat("_Shadow2ndBorder", 0.14f);
                material.SetFloat("_Shadow2ndBlur", 0.12f);
                material.SetFloat("_ShadowStrength", 0.85f);
            }

            if (material.HasProperty("_UseOutline"))
            {
                material.SetFloat("_UseOutline", 1f);
                material.SetColor("_OutlineColor", isHair ? new Color(0.20f, 0.05f, 0.08f) : new Color(0.10f, 0.08f, 0.10f));
                material.SetFloat("_OutlineWidth", isHair ? 0.45f : 0.35f);
                material.SetFloat("_OutlineFixWidth", 0f);
                material.SetFloat("_OutlineCull", 1f);
            }

            if (!isFace && !isEye && material.HasProperty("_UseRim"))
            {
                material.SetFloat("_UseRim", 1f);
                material.SetColor("_RimColor", isHair ? new Color(0.62f, 0.48f, 0.52f) : new Color(0.50f, 0.56f, 0.68f));
                material.SetFloat("_RimBorder", 0.88f);
                material.SetFloat("_RimBlur", 0.45f);
                material.SetFloat("_RimFresnelPower", 4f);
                material.SetFloat("_RimMainStrength", isHair ? 0.28f : 0.14f);
            }

            material.SetFloat("_Cull", isHair ? 0f : 2f);
            if (isHair && material.HasProperty("_TransparentMode"))
            {
                material.SetFloat("_TransparentMode", 1f);
                if (material.HasProperty("_Cutoff"))
                {
                    material.SetFloat("_Cutoff", 0.5f);
                }
            }
        }
        private static Dictionary<string, Material> BuildMaterialsFor(string folder, string materialFolder)
        {
            var bindings = LoadMaterialBindings(folder + "/materials.json");
            var materials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            foreach (var binding in bindings.Values)
            {
                if (!binding.Textures.TryGetValue("_MainTex", out var albedoName))
                {
                    continue;
                }

                var albedo = folder + "/" + albedoName.Replace("\\", "/") + ".png";
                if (!File.Exists(albedo))
                {
                    Debug.LogWarning($"[PGRDesktop] missing albedo for material {binding.Name}: {albedo}");
                    continue;
                }

                var normal = binding.Textures.TryGetValue("_BumpMap", out var normalName)
                    ? folder + "/" + normalName.Replace("\\", "/") + ".png"
                    : null;

                var isOverlay = binding.Name.IndexOf("Eye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                binding.Name.IndexOf("Cheek", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                binding.Name.IndexOf("Alpha", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                binding.Name.IndexOf("HairHET", StringComparison.OrdinalIgnoreCase) >= 0;
                var material = isOverlay
                    ? CreateOverlayMaterial(materialFolder, "M_" + binding.Name, albedo, binding.Floats)
                    : CreateMaterial(materialFolder, "M_" + binding.Name, albedo, normal != null && File.Exists(normal) ? normal : null);
                if (!isOverlay)
                {
                    TuneCharacterMaterial(material, binding);
                }

                if (binding.Name.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    material.SetColor("_Color", new Color(0.90f, 0.88f, 0.90f, 1f));
                    material.SetFloat("_HairSpecStrength", 0.25f);
                    material.SetFloat("_HairSpecPower", 32f);
                    material.SetFloat("_HairSpecSecondaryStrength", 0.18f);
                    var hairHighlight = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + albedoName.Replace("\\", "/") + "HET.png");
                    if (hairHighlight != null)
                    {
                        material.SetTexture("_HETTex", hairHighlight);
                        material.SetFloat("_HETStrength", 0.35f);
                    }
                }

                if (!isOverlay && binding.Name.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var faceSdf = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/" + albedoName.Replace("\\", "/") + "HET.png");
                    if (faceSdf != null)
                    {
                        material.SetTexture("_FaceHET", faceSdf);
                        material.SetFloat("_FaceHETStrength", 0.35f);
                    }
                }

                // Real parameters from the extracted material table (may override the style defaults above).
            if (binding.Floats.TryGetValue("IF_RIM", out var ifRim) && ifRim > 0.5f)
            {
                var rimIntensity = binding.Floats.TryGetValue("_RimIntensity", out var rim) ? Mathf.Clamp(rim, 0f, 3f) : 0.3f;
                material.SetFloat("_RimIntensity", rimIntensity);
            }
            else
            {
                material.SetFloat("_RimIntensity", 0f);
            }

            if (binding.Floats.TryGetValue("IF_INVERT_SPECULAR", out var invertSpecular))
            {
                material.SetFloat("IF_INVERT_SPECULAR", invertSpecular > 0.5f ? 1f : 0f);
            }

            if (material.HasProperty("IF_SPECULAR_SHADOW_INTENSITY") &&
                binding.Floats.TryGetValue("IF_SPECULAR_SHADOW_INTENSITY", out var specShadow))
            {
                material.SetFloat("IF_SPECULAR_SHADOW_INTENSITY", specShadow > 0.5f ? 1f : 0f);
            }

            if (material.HasProperty("_BloomFactor") &&
                binding.Floats.TryGetValue("_BloomFactor", out var bloomFactor))
            {
                material.SetFloat("_BloomFactor", Mathf.Clamp(bloomFactor, 0f, 4f));
            }

            if (material.HasProperty("_AlbedoColorIntensity") &&
                binding.Floats.TryGetValue("_AlbedoColorIntensity", out var albedoIntensity))
            {
                material.SetFloat("_AlbedoColorIntensity", Mathf.Clamp(albedoIntensity, 0f, 2f));
            }

            materials[binding.Name] = material;
            }

            return materials;
        }

        private static RuntimeAnimatorController BuildControllerFor(string fbxPath, string controllerPath, string idleClipPath)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>().ToArray();
            var idle = clips.FirstOrDefault(clip => clip.name == "StandAct0101") ?? clips.FirstOrDefault();
            if (idle == null)
            {
                Debug.LogError("[PGRDesktop] no animation clip found in " + fbxPath);
                return null;
            }

            var loopClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(idleClipPath);
            if (loopClip == null)
            {
                loopClip = UnityEngine.Object.Instantiate(idle);
                loopClip.name = Path.GetFileNameWithoutExtension(idleClipPath);
                var settings = AnimationUtility.GetAnimationClipSettings(loopClip);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(loopClip, settings);
                AssetDatabase.CreateAsset(loopClip, idleClipPath);
            }

            var removed = 0;
            foreach (var binding in AnimationUtility.GetCurveBindings(loopClip))
            {
                if (binding.propertyName.StartsWith("m_LocalPosition", StringComparison.Ordinal))
                {
                    AnimationUtility.SetEditorCurve(loopClip, binding, null);
                    removed++;
                }
            }

            if (removed > 0)
            {
                EditorUtility.SetDirty(loopClip);
                AssetDatabase.SaveAssets();
            }

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            if (controller.layers == null || controller.layers.Length == 0)
            {
                controller.AddLayer("Base Layer");
            }

            var stateMachine = controller.layers[0].stateMachine;
            AnimatorState idleState = null;
            foreach (var childState in stateMachine.states)
            {
                if (childState.state.name == "Idle")
                {
                    idleState = childState.state;
                    break;
                }
            }

            if (idleState == null)
            {
                idleState = stateMachine.AddState("Idle");
            }

            idleState.motion = loopClip;
            idleState.speed = 1f;
            stateMachine.defaultState = idleState;
            AddInteractionState(controller, clips, "Enter", "UiStand1");
            AddInteractionState(controller, clips, "Click", "BoardAct1001");
            AddInteractionState(controller, clips, "RepeatedClick", "BoardAct1003");
            AddInteractionState(controller, clips, "IdleTimeout", "Stand2");
            AddInteractionState(controller, clips, "RandomIdle", "BoardAct0201");
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void BuildExtraCharacters()
        {
            BuildExtraCharacter(SecondaryFolder, SecondaryFbx, SecondaryPrefabPath, SecondaryMaterialFolder, SecondaryControllerPath, SecondaryIdleClipPath, "R3LuxiyaMd019071", toneDownBody: true);
            BuildExtraCharacter(ThirdFolder, ThirdFbx, ThirdPrefabPath, ThirdMaterialFolder, ThirdControllerPath, ThirdIdleClipPath, "R2ChangyuMd010011", toneDownBody: false);
            if (File.Exists(PyroathFbx))
            {
                BuildPyroathPrefab();
            }
        }

        private static void BuildExtraCharacter(string folder, string fbxPath, string prefabPath, string materialFolder, string controllerPath, string idleClipPath, string prefabName, bool toneDownBody)
        {
            if (!File.Exists(fbxPath))
            {
                return;
            }

            EnsureFolder(materialFolder);
            EnsureFolder(Path.GetDirectoryName(prefabPath).Replace('\\', '/'));
            var materials = BuildMaterialsFor(folder, materialFolder);
            var controller = BuildControllerFor(fbxPath, controllerPath, idleClipPath);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null || controller == null)
            {
                Debug.LogWarning("[PGRDesktop] secondary skin model/controller missing.");
                return;
            }

            var instance = (GameObject)UnityEngine.Object.Instantiate(model);
            instance.name = prefabName;
            try
            {
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                {

                    var material = ResolveCharacterMaterial(renderer.name, materials);
                    if (material != null)
                    {
                        if (toneDownBody && renderer.name.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            // The official Body texture is a 16x16 skin placeholder; tone it down so it
                            // does not blow out to white where the stockings are transparent.
                            material.SetColor("_Color", new Color(0.82f, 0.70f, 0.64f, 1f));
                        }

                        renderer.sharedMaterial = material;
                    }
                }

                var animator = instance.GetComponent<Animator>();
                if (animator == null)
                {
                    animator = instance.AddComponent<Animator>();
                }

                animator.runtimeAnimatorController = controller;

                var interactions = new List<Characters.InteractionRule>
                {
                    new Characters.InteractionRule(Characters.InteractionTrigger.Enter, "Enter"),
                    new Characters.InteractionRule(Characters.InteractionTrigger.Click, "Click") { Cooldown = 0.6f },
                    new Characters.InteractionRule(Characters.InteractionTrigger.RepeatedClick, "RepeatedClick")
                    {
                        ClickCount = 2,
                        ClickWindow = 0.6f,
                        Cooldown = 1f
                    }
                };
                var driver = instance.GetComponent<Characters.CharacterInteractionDriver>();
                if (driver == null)
                {
                    driver = instance.AddComponent<Characters.CharacterInteractionDriver>();
                }

                driver.Configure(animator, interactions);
                PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
                Debug.Log("[PGRDesktop] extra character prefab saved: " + prefabPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static Dictionary<string, Material> BuildCharacterMaterials()
        {
            var folder = "Assets/Content/Private/Characters/Honglian";
            var bindings = LoadMaterialBindings(folder + "/materials.json");
            var materials = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            if (bindings.Count == 0)
            {
                Debug.LogWarning("[PGRDesktop] no material bindings found for the character.");
                return materials;
            }

            foreach (var binding in bindings.Values)
            {
                if (!binding.Textures.TryGetValue("_MainTex", out var albedoName))
                {
                    continue;
                }

                var albedo = folder + "/" + albedoName.Replace("\\", "/") + ".png";
                if (!File.Exists(albedo))
                {
                    Debug.LogWarning($"[PGRDesktop] missing albedo for material {binding.Name}: {albedo}");
                    continue;
                }

                var normal = binding.Textures.TryGetValue("_BumpMap", out var normalName)
                    ? folder + "/" + normalName.Replace("\\", "/") + ".png"
                    : null;

                var isOverlay = binding.Name.IndexOf("Eye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                binding.Name.IndexOf("Cheek", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                binding.Name.IndexOf("Alpha", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                binding.Name.IndexOf("HairHET", StringComparison.OrdinalIgnoreCase) >= 0;
                var material = isOverlay
                    ? CreateOverlayMaterial(CharacterMaterialFolder, "M_" + binding.Name, albedo, binding.Floats)
                    : CreateMaterial(CharacterMaterialFolder, "M_" + binding.Name, albedo, normal != null && File.Exists(normal) ? normal : null);
                if (!isOverlay)
                {
                    TuneCharacterMaterial(material, binding);
                }

                if (binding.Name.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    material.SetColor("_Color", new Color(0.90f, 0.88f, 0.90f, 1f));
                    material.SetFloat("_HairSpecStrength", 0.25f);
                    material.SetFloat("_HairSpecPower", 32f);
                    material.SetFloat("_HairSpecSecondaryStrength", 0.18f);
                    var hairHighlightPath = folder + "/" + albedoName.Replace("\\", "/") + "HET.png";
                    var hairHighlight = AssetDatabase.LoadAssetAtPath<Texture2D>(hairHighlightPath);
                    if (hairHighlight != null)
                    {
                        material.SetTexture("_HETTex", hairHighlight);
                        material.SetFloat("_HETStrength", 0.35f);
                    }
                }

                if (!isOverlay && binding.Name.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var faceSdfPath = folder + "/" + albedoName.Replace("\\", "/") + "HET.png";
                    var faceSdf = AssetDatabase.LoadAssetAtPath<Texture2D>(faceSdfPath);
                    if (faceSdf != null)
                    {
                        material.SetTexture("_FaceHET", faceSdf);
                        material.SetFloat("_FaceHETStrength", 0.35f);
                    }
                }

                if (isOverlay)
                {
                    var highlightPath = folder + "/" + albedoName.Replace("\\", "/") + "HET.png";
                    var highlight = AssetDatabase.LoadAssetAtPath<Texture2D>(highlightPath);
                    if (highlight != null)
                    {
                        material.SetTexture("_HETTex", highlight);
                        material.SetFloat("_HETStrength", material.name.IndexOf("Eye", System.StringComparison.OrdinalIgnoreCase) >= 0 ? 0.15f : 0.65f);
                    }
                }

                if (binding.Textures.TryGetValue("_MaskTex", out var maskName))
                {
                    var maskPath = folder + "/" + maskName.Replace("\\", "/") + ".png";
                    var maskTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
                    if (maskTexture != null)
                    {
                        material.SetTexture("_MaskTex", maskTexture);
                    }
                }

                if (binding.Textures.TryGetValue("_SkinRamp", out var rampName))
                {
                    var rampPath = folder + "/" + rampName.Replace("\\", "/") + ".png";
                    var ramp = AssetDatabase.LoadAssetAtPath<Texture2D>(rampPath);
                    if (ramp != null)
                    {
                        material.SetTexture("_SkinRamp", ramp);
                    }
                }
                // Real parameters from the extracted material table (may override the style defaults above).
            if (binding.Floats.TryGetValue("IF_RIM", out var ifRim) && ifRim > 0.5f)
            {
                var rimIntensity = binding.Floats.TryGetValue("_RimIntensity", out var rim) ? Mathf.Clamp(rim, 0f, 3f) : 0.3f;
                material.SetFloat("_RimIntensity", rimIntensity);
            }
            else
            {
                material.SetFloat("_RimIntensity", 0f);
            }

            if (binding.Floats.TryGetValue("IF_INVERT_SPECULAR", out var invertSpecular))
            {
                material.SetFloat("IF_INVERT_SPECULAR", invertSpecular > 0.5f ? 1f : 0f);
            }

            if (material.HasProperty("IF_SPECULAR_SHADOW_INTENSITY") &&
                binding.Floats.TryGetValue("IF_SPECULAR_SHADOW_INTENSITY", out var specShadow))
            {
                material.SetFloat("IF_SPECULAR_SHADOW_INTENSITY", specShadow > 0.5f ? 1f : 0f);
            }

            if (material.HasProperty("_BloomFactor") &&
                binding.Floats.TryGetValue("_BloomFactor", out var bloomFactor))
            {
                material.SetFloat("_BloomFactor", Mathf.Clamp(bloomFactor, 0f, 4f));
            }

            if (material.HasProperty("_AlbedoColorIntensity") &&
                binding.Floats.TryGetValue("_AlbedoColorIntensity", out var albedoIntensity))
            {
                material.SetFloat("_AlbedoColorIntensity", Mathf.Clamp(albedoIntensity, 0f, 2f));
            }

            materials[binding.Name] = material;
            }

            return materials;
        }

        private sealed class MaterialBinding
        {
            public string Name;
            public Dictionary<string, string> Textures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, float> Floats = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        }

        private static Dictionary<string, MaterialBinding> LoadMaterialBindings(string jsonPath)
        {
            var result = new Dictionary<string, MaterialBinding>(StringComparer.OrdinalIgnoreCase);
            if (!File.Exists(jsonPath))
            {
                return result;
            }

            var json = File.ReadAllText(jsonPath);
            var index = 0;
            while (true)
            {
                index = json.IndexOf("\"name\"", index, StringComparison.Ordinal);
                if (index < 0)
                {
                    break;
                }

                var nameMatch = System.Text.RegularExpressions.Regex.Match(json.Substring(index), "\"name\"\\s*:\\s*\"([^\"]+)\"");
                if (!nameMatch.Success)
                {
                    break;
                }

                var name = nameMatch.Groups[1].Value;
                var objectStart = json.LastIndexOf('{', index);
                if (objectStart < 0)
                {
                    break;
                }

                var depth = 0;
                var objectEnd = objectStart;
                for (var i = objectStart; i < json.Length; i++)
                {
                    if (json[i] == '{')
                    {
                        depth++;
                    }
                    else if (json[i] == '}')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            objectEnd = i;
                            break;
                        }
                    }
                }

                var block = json.Substring(objectStart, objectEnd - objectStart + 1);
                var binding = new MaterialBinding { Name = name };
                foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(block, "\"(_[A-Za-z0-9_]+)\"\\s*:\\s*\"([^\"]+)\""))
                {
                    binding.Textures[match.Groups[1].Value] = match.Groups[2].Value;
                }

                var floatsStart = block.IndexOf("\"floats\"", StringComparison.Ordinal);
                if (floatsStart >= 0)
                {
                    var floatsBlock = block.Substring(floatsStart);
                    var floatsEnd = floatsBlock.IndexOf('}');
                    if (floatsEnd > 0)
                    {
                        floatsBlock = floatsBlock.Substring(0, floatsEnd);
                    }

                    foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(floatsBlock, "\"([A-Za-z_][A-Za-z0-9_]*)\"\\s*:\\s*(-?[0-9.]+(?:[eE][-+]?[0-9]+)?)"))
                    {
                        if (float.TryParse(match.Groups[2].Value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value))
                        {
                            binding.Floats[match.Groups[1].Value] = value;
                        }
                    }
                }

                result[name] = binding;
                index = objectEnd + 1;
            }

            return result;
        }
        private static Dictionary<string, Material> BuildSceneMaterials()
        {
            var folder = "Assets/Content/Private/Scenes/Hangar";
            var keys = new[] { "a", "c", "e", "f", "h", "i", "m" };
            var materials = new Dictionary<string, Material>();
            foreach (var key in keys)
            {
                var albedo = TexturePath(folder, "uism02" + key + "C");
                if (!File.Exists(albedo))
                {
                    continue;
                }

                materials[key] = CreateMaterial(SceneMaterialFolder, "M_hangar_" + key, albedo);
            }

            materials["glass"] = CreateMaterial(SceneMaterialFolder, "M_hangar_boli", TexturePath(folder, "boli"), tint: new Color(1f, 1f, 1f, 0.25f));
            materials["lamp"] = CreateMaterial(SceneMaterialFolder, "M_hangar_lamp", TexturePath(folder, "diaodeng01"));
            materials["fallback"] = CreateMaterial(
                SceneMaterialFolder,
                "M_hangar_fallback",
                TexturePath(folder, "uism02aC"),
                tint: new Color(0.42f, 0.44f, 0.48f, 1f));

            return materials;
        }

        private static void AddInteractionState(AnimatorController controller, AnimationClip[] clips, string stateName, string clipName)
        {
            var clip = clips.FirstOrDefault(candidate => candidate.name == clipName);
            if (clip == null)
            {
                Debug.LogWarning($"[PGRDesktop] interaction clip {clipName} not found; state {stateName} skipped.");
                return;
            }

            if (controller.layers[0].stateMachine.states.Any(existing => existing.state.name == stateName))
            {
                return;
            }

            var state = controller.layers[0].stateMachine.AddState(stateName);
            state.motion = clip;
            state.writeDefaultValues = true;
        }

        private static RuntimeAnimatorController BuildIdleController()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(CharacterFbx).OfType<AnimationClip>().ToArray();
            var idle = clips.FirstOrDefault(clip => clip.name == "StandAct0101") ?? clips.FirstOrDefault();
            if (idle == null)
            {
                Debug.LogError("[PGRDesktop] no animation clip found in the character FBX.");
                return null;
            }

            var loopClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
            if (loopClip == null)
            {
                loopClip = UnityEngine.Object.Instantiate(idle);
                loopClip.name = "StandAct0101_Loop";
                var settings = AnimationUtility.GetAnimationClipSettings(loopClip);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(loopClip, settings);
                AssetDatabase.CreateAsset(loopClip, IdleClipPath);
            }

            RestoreHonglianIdleEyelid(idle, loopClip);

            // The converted display clips keep their original world-space root translation (the
            // character would fly out of frame). Keep rotations only for the idle loop.
            var removed = 0;
            foreach (var binding in AnimationUtility.GetCurveBindings(loopClip))
            {
                if (binding.propertyName.StartsWith("m_LocalPosition", StringComparison.Ordinal))
                {
                    AnimationUtility.SetEditorCurve(loopClip, binding, null);
                    removed++;
                }
            }

            if (removed > 0)
            {
                EditorUtility.SetDirty(loopClip);
                AssetDatabase.SaveAssets();
                Debug.Log($"[PGRDesktop] removed {removed} position curves from the idle loop clip.");
            }

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            }

            if (controller.layers == null || controller.layers.Length == 0)
            {
                controller.AddLayer("Base Layer");
            }

            var stateMachine = controller.layers[0].stateMachine;
            AnimatorState idleState = null;
            foreach (var childState in stateMachine.states)
            {
                if (childState.state.name == "Idle")
                {
                    idleState = childState.state;
                    break;
                }
            }

            if (idleState == null)
            {
                idleState = stateMachine.AddState("Idle");
            }

            idleState.motion = loopClip;
            idleState.speed = 1f;
            stateMachine.defaultState = idleState;
            AddInteractionState(controller, clips, "Enter", "UiStand1");
            AddInteractionState(controller, clips, "Click", "BoardAct1001");
            AddInteractionState(controller, clips, "RepeatedClick", "BoardAct1003");
            AddInteractionState(controller, clips, "IdleTimeout", "Stand2");
            AddInteractionState(controller, clips, "RandomIdle", "BoardAct0201");
            EditorUtility.SetDirty(controller);

            return controller;
        }

        private static void RestoreHonglianIdleEyelid(AnimationClip source, AnimationClip loop)
        {
            var binding = EditorCurveBinding.FloatCurve("R1Luxiya01001Face", typeof(SkinnedMeshRenderer), "blendShape.eye01");
            var current = AnimationUtility.GetEditorCurve(loop, binding);
            // A previous diagnostic replaced the generated loop's eyelid with this constant.
            if (current == null || current.length != 2 || current[0].value != 70f || current[1].value != 70f ||
                current[0].time != 0f || !Mathf.Approximately(current[1].time, loop.length) ||
                current[0].outTangent != 0f || current[1].inTangent != 0f)
            {
                return;
            }

            var authored = AnimationUtility.GetEditorCurve(source, binding);
            AnimationUtility.SetEditorCurve(loop, binding, authored);
            EditorUtility.SetDirty(loop);
            var keyCount = authored != null ? authored.length : 0;
            Debug.Log($"[PGRDesktop] restored Honglian's source idle eyelid curve ({keyCount} keys).");
        }

        private static void ComposeScene(
            Dictionary<string, Material> characterMaterials,
            RuntimeAnimatorController controller)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || scene.path != "Assets/Scenes/Home.unity")
            {
                scene = EditorSceneManager.OpenScene("Assets/Scenes/Home.unity", OpenSceneMode.Single);
            }

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == StageName)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            var stage = new GameObject(StageName);

            var sceneModel = AssetDatabase.LoadAssetAtPath<GameObject>(SceneFbx);
            GameObject hangar = null;
            if (sceneModel != null)
            {
                hangar = (GameObject)PrefabUtility.InstantiatePrefab(sceneModel, stage.transform);
                hangar.name = "Hangar";
                ApplySceneMap(hangar, HangarSceneFolder, SceneMaterialFolder, "hangar");
                BuildCeilingLights(hangar);
                ApplyLightmaps(hangar, HangarSceneFolder, "hangar");
                ConfigureHangarFloorReflection(hangar);
            }

            var characterModel = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterFbx);
            if (characterModel != null)
            {
                var character = (GameObject)PrefabUtility.InstantiatePrefab(characterModel, stage.transform);
                character.name = "Character";
                SetLayerRecursively(character, ChemistryCharacterLayer);
                character.transform.localPosition = new Vector3(0.764f, 0f, 0.7f);
                character.transform.localRotation = Quaternion.identity;

                foreach (var renderer in character.GetComponentsInChildren<Renderer>(true))
                {
                    var material = ResolveCharacterMaterial(renderer.name, characterMaterials);
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.On;
                    Debug.Log($"[PGRDesktop] character renderer '{renderer.name}' material={(material != null ? material.name : "none")} texture={(material != null && material.mainTexture != null ? material.mainTexture.name : "none")}");
                }

                CreateCharacterCatalog(stage, character);
                var animator = character.GetComponent<Animator>();
                if (animator == null)
                {
                    animator = character.AddComponent<Animator>();
                }
                animator.avatar = AssetDatabase.LoadAllAssetsAtPath(CharacterFbx).OfType<Avatar>().FirstOrDefault();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            ConfigureReflectionProbe(stage);
            ConfigureCamera();
            ConfigureLighting(hangar);
            ConfigureStageController(stage, hangar);
            var composedCharacter = GameObject.Find("Stage/Character");
            if (composedCharacter != null)
            {
                CreateCharacterCatalog(stage, composedCharacter);
            }
            LogStageBounds(stage);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Home.unity");
        }

        private static void LogStageBounds(GameObject stage)
        {
            foreach (var child in stage.transform.Cast<Transform>())
            {
                var renderers = child.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    continue;
                }

                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                {
                    bounds.Encapsulate(renderer.bounds);
                }

                Debug.Log($"[PGRDesktop] stage child '{child.name}' bounds center={bounds.center} size={bounds.size} renderers={renderers.Length}");
            }

            var camera = Camera.main;
            if (camera != null)
            {
                ConfigurePostProcessing(camera.gameObject, camera);
            Debug.Log($"[PGRDesktop] camera pos={camera.transform.position} rot={camera.transform.eulerAngles} fov={camera.fieldOfView} near={camera.nearClipPlane} far={camera.farClipPlane}");
            }
        }

        private static Material ResolveCharacterMaterial(string rendererName, Dictionary<string, Material> materials)
        {
            var clean = rendererName;
            var suffix = clean.IndexOf(" (", StringComparison.Ordinal);
            if (suffix > 0)
            {
                clean = clean.Substring(0, suffix);
            }

            if (materials.TryGetValue(clean, out var exact))
            {
                return exact;
            }

            foreach (var key in materials.Keys)
            {
                if (clean.EndsWith(key, StringComparison.OrdinalIgnoreCase) || key.EndsWith(clean, StringComparison.OrdinalIgnoreCase))
                {
                    return materials[key];
                }
            }

            foreach (var keyword in new[] { "HairHET", "Hair", "Cloth", "Body", "Face", "Eye", "Low" })
            {
                if (clean.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                foreach (var pair in materials)
                {
                    if (pair.Key.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return pair.Value;
                    }
                }
            }

            return materials.Values.FirstOrDefault();
        }
        private static Material ResolveSceneMaterial(string rendererName, Dictionary<string, Material> materials)
        {
            if (rendererName.IndexOf("boli", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return materials.TryGetValue("glass", out var glass) ? glass : null;
            }

            if (rendererName.IndexOf("diaodeng", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return materials.TryGetValue("lamp", out var lamp) ? lamp : null;
            }

            var match = System.Text.RegularExpressions.Regex.Match(rendererName, "uism02([a-z])");
            if (match.Success && materials.TryGetValue(match.Groups[1].Value, out var material))
            {
                return material;
            }

            Debug.Log($"[PGRDesktop] hangar renderer without texture mapping: {rendererName}");
            return materials.TryGetValue("fallback", out var fallback) ? fallback : null;
        }

        private const int ChemistryCharacterLayer = Scenes.HomeStageController.CharacterLayer;

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            root.layer = layer;
            foreach (Transform child in root.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        private static void BuildCeilingLights(GameObject hangar)
        {
            var materialPath = SceneMaterialFolder + "/M_CeilingLights.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Unlit/Color"));
                AssetDatabase.CreateAsset(material, materialPath);
            }

            material.shader = Shader.Find("Unlit/Color");
            material.color = new Color(0.81f, 1.07f, 1.19f, 1f);
            EditorUtility.SetDirty(material);

            for (var index = 1; index <= 4; index++)
            {
                var path = HangarSceneFolder + "/Lights/UiMain3dDeng0" + index + ".fbx";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null)
                {
                    Debug.LogWarning("[PGRDesktop] missing original ceiling light: " + path);
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, hangar.transform);
                instance.name = "UiMain3dDeng0" + index;
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.sharedMaterial = material;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    renderer.lightmapIndex = -1;
                }
            }
        }

        private static void ConfigureHangarFloorReflection(GameObject hangar)
        {
            var renderers = hangar.GetComponentsInChildren<MeshRenderer>();
            var surfaces = renderers
                .Where(renderer =>
                {
                    var name = NormalizeRendererName(renderer.name);
                    return name == "uism02mdimian01" || name == "uism02fdimian01" || name == "uism02mtieban01";
                })
                .ToArray();
            var panel = Array.Find(surfaces, renderer => renderer.name == "uism02mdimian01");
            if (panel == null)
            {
                return;
            }

            var plane = new GameObject("Floor Reflection");
            plane.transform.SetParent(hangar.transform, false);
            var bounds = panel.bounds;
            plane.transform.position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            plane.AddComponent<Scenes.HangarFloorReflection>().Configure(surfaces, 1 << hangar.layer);

            var marking = Array.Find(renderers, renderer => renderer.name == "uism02mtubiao01");
            if (marking != null)
            {
                // Separate the floor graphic from the nearly coplanar metal mesh.
                marking.transform.position += Vector3.up * Mathf.Max(0f, bounds.max.y + 0.001f - marking.bounds.min.y);
            }
        }

        private static GameObject BuildExtraScene(Transform parent, string fbxPath, string name, string materialFolder)
        {
            if (!File.Exists(fbxPath))
            {
                return null;
            }

            EnsureFolder(materialFolder);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null)
            {
                Debug.LogWarning("[PGRDesktop] missing scene model: " + fbxPath);
                return null;
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            instance.name = name;

            var sceneFolder = Path.GetDirectoryName(fbxPath).Replace('\\', '/');
            ApplySceneMap(instance, sceneFolder, materialFolder, name);
            ApplyLightmaps(instance, sceneFolder, name);

            instance.SetActive(false);
            return instance;
        }

        /// <summary>
        /// Applies the exporter produced material map (materials.tsv / renderers.tsv) to a scene:
        /// renderers marked "hide" are disabled, the rest get materials with their real textures.
        /// </summary>
        private static void ApplySceneMap(GameObject instance, string sceneFolder, string materialFolder, string label)
        {
            var mapPath = sceneFolder + "/materials.tsv";
            var rendererMapPath = sceneFolder + "/renderers.tsv";
            if (!File.Exists(mapPath) || !File.Exists(rendererMapPath))
            {
                Debug.LogWarning($"[PGRDesktop] no material map for scene {label} ({mapPath}); scene stays untextured.");
                return;
            }

            var materialDefs = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            var materialByPathId = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in File.ReadAllLines(mapPath).Skip(1))
            {
                var parts = line.Split('\t');
                if (parts.Length < 6 || string.IsNullOrEmpty(parts[0]))
                {
                    continue;
                }

                materialDefs[parts[0]] = parts;
                if (!string.IsNullOrEmpty(parts[1]))
                {
                    materialByPathId[parts[1]] = parts;
                }
            }

            var rendererDefs = new Dictionary<string, List<string[]>>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in File.ReadAllLines(rendererMapPath).Skip(1))
            {
                var parts = line.Split('\t');
                if (parts.Length < 3 || string.IsNullOrEmpty(parts[0]))
                {
                    continue;
                }

                var key = NormalizeRendererName(parts[0]);
                if (!rendererDefs.TryGetValue(key, out var list))
                {
                    list = new List<string[]>();
                    rendererDefs[key] = list;
                }

                list.Add(parts);
            }

            var materialCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            var hidden = 0;
            var textured = 0;
            var fallback = 0;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var name = NormalizeRendererName(renderer.name);
                string[] definition = null;
                if (!rendererDefs.TryGetValue(name, out var candidates))
                {
                    candidates = null;
                }

                if (candidates != null && candidates.Count > 0)
                {
                    definition = candidates[0];
                    candidates.RemoveAt(0);
                }

                if (name.StartsWith("UimainPingmu", StringComparison.OrdinalIgnoreCase))
                {
                    renderer.gameObject.SetActive(false);
                    hidden++;
                    continue;
                }

                if (definition != null && string.Equals(definition[1], "hide", StringComparison.OrdinalIgnoreCase))
                {
                    renderer.gameObject.SetActive(false);
                    hidden++;
                    continue;
                }

                var materialNames = definition != null ? definition[2].Split(',') : Array.Empty<string>();
                var material = ResolveMappedMaterial(materialNames, materialDefs, materialByPathId, materialCache, materialFolder, sceneFolder);
                if (material == null)
                {
                    foreach (var materialName in materialDefs.Keys)
                    {
                        if (materialName.Length > 6 && name.StartsWith(materialName, StringComparison.OrdinalIgnoreCase))
                        {
                            material = ResolveMappedMaterial(new[] { materialName }, materialDefs, materialByPathId, materialCache, materialFolder, sceneFolder);
                            if (material != null)
                            {
                                break;
                            }
                        }
                    }
                }
                if (material != null)
                {
                    renderer.sharedMaterial = material;
                    textured++;
                }
                else
                {
                    var colour = ColourFallbackFor(name);
                    if (colour.HasValue)
                    {
                        renderer.sharedMaterial = GetColourMaterial(materialFolder, colour.Value);
                        fallback++;
                    }
                    else
                    {
                        renderer.gameObject.SetActive(false);
                        hidden++;
                    }
                }
            }

            Debug.Log($"[PGRDesktop] scene {label}: {hidden} hidden, {textured} textured, {fallback} fallback.");
            var unmatchedNames = new List<string>();
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var key = NormalizeRendererName(renderer.name);
                if (!rendererDefs.ContainsKey(key) && unmatchedNames.Count < 25)
                {
                    unmatchedNames.Add(renderer.name);
                }
            }

            if (unmatchedNames.Count > 0)
            {
                Debug.Log($"[PGRDesktop] scene {label} unmatched renderers: {string.Join(", ", unmatchedNames)}");
            }
            if (fallback > 0)
            {
                var samples = new List<string>();
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                {
                    if (samples.Count >= 8)
                    {
                        break;
                    }

                    if (renderer.sharedMaterial != null && renderer.sharedMaterial.name.StartsWith("M_fallback"))
                    {
                        samples.Add(renderer.name);
                    }
                }

                Debug.Log($"[PGRDesktop] scene {label} fallback renderers: {string.Join(", ", samples)}");
            }
        }

        private static Color? ColourFallbackFor(string name)
        {
            if (name.IndexOf("Shatan", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Shitou", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new Color(0.72f, 0.63f, 0.47f);
            }

            if (name.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Sea", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("He", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new Color(0.32f, 0.52f, 0.66f);
            }

            return null;
        }

        private static Material GetColourMaterial(string folder, Color colour)
        {
            var path = folder + "/M_colour_" + ColorUtility.ToHtmlStringRGB(colour) + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard"));
                material.color = colour;
                material.SetFloat("_Glossiness", 0.1f);
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        private static void ApplyLightmaps(GameObject instance, string sceneFolder, string label)
        {
            var mapsPath = sceneFolder + "/lightmaps.tsv";
            var renderersPath = sceneFolder + "/lightmap_renderers.tsv";
            if (!File.Exists(mapsPath) || !File.Exists(renderersPath))
            {
                return;
            }

            var textures = new List<Texture2D>();
            foreach (var line in File.ReadAllLines(mapsPath).Skip(1))
            {
                var parts = line.Split('\t');
                if (parts.Length < 2)
                {
                    continue;
                }

                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(sceneFolder + "/Lightmaps/" + parts[1]);
                if (texture == null)
                {
                    Debug.LogWarning($"[PGRDesktop] missing lightmap texture {parts[1]} for {label}");
                    continue;
                }

                textures.Add(texture);
            }

            if (textures.Count == 0)
            {
                return;
            }

            var definitions = new Dictionary<string, List<string[]>>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in File.ReadAllLines(renderersPath).Skip(1))
            {
                var parts = line.Split('\t');
                if (parts.Length < 6)
                {
                    continue;
                }

                var key = NormalizeRendererName(parts[0]);
                if (!definitions.TryGetValue(key, out var list))
                {
                    list = new List<string[]>();
                    definitions[key] = list;
                }

                list.Add(parts);
            }

            var renderers = new List<Renderer>();
            var indices = new List<int>();
            var offsets = new List<Vector4>();
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var key = NormalizeRendererName(renderer.name);
                if (!definitions.TryGetValue(key, out var candidates) || candidates.Count == 0)
                {
                    continue;
                }

                var definition = candidates[0];
                candidates.RemoveAt(0);
                if (!int.TryParse(definition[1], out var lightmapIndex) || lightmapIndex < 0 || lightmapIndex >= textures.Count)
                {
                    continue;
                }

                renderers.Add(renderer);
                indices.Add(lightmapIndex);
                offsets.Add(new Vector4(
                    float.Parse(definition[2], System.Globalization.CultureInfo.InvariantCulture),
                    float.Parse(definition[3], System.Globalization.CultureInfo.InvariantCulture),
                    float.Parse(definition[4], System.Globalization.CultureInfo.InvariantCulture),
                    float.Parse(definition[5], System.Globalization.CultureInfo.InvariantCulture)));
            }

            var set = instance.GetComponent<Scenes.SceneLightmapSet>();
            if (set == null)
            {
                set = instance.AddComponent<Scenes.SceneLightmapSet>();
            }

            set.LightmapColors = textures.ToArray();
            set.Renderers = renderers.ToArray();
            set.LightmapIndices = indices.ToArray();
            set.LightmapOffsets = offsets.ToArray();
            Debug.Log($"[PGRDesktop] scene {label}: {textures.Count} lightmaps bound to {renderers.Count} renderers.");
        }

        private static string NormalizeRendererName(string name)
        {
            name = System.Text.RegularExpressions.Regex.Replace(name, @" \(\d+\)$", string.Empty);
            name = System.Text.RegularExpressions.Regex.Replace(name, @" \d+$", string.Empty);
            return name.Trim();
        }

        private static Material ResolveMappedMaterial(string[] materialTokens, Dictionary<string, string[]> defs, Dictionary<string, string[]> byPathId, Dictionary<string, Material> cache, string materialFolder, string textureFolder)
        {
            foreach (var token in materialTokens)
            {
                if (string.IsNullOrEmpty(token))
                {
                    continue;
                }

                var clean = token.Trim().Trim('<', '>');
                string[] def = null;
                string defKey = null;
                if (byPathId.TryGetValue(clean, out var byId))
                {
                    def = byId;
                    defKey = byId[0];
                }
                else if (defs.TryGetValue(clean, out var byName))
                {
                    def = byName;
                    defKey = byName[0];
                }

                if (def == null)
                {
                    var bare = clean.Split(':')[0];
                    if (defs.TryGetValue(bare, out var byBare))
                    {
                        def = byBare;
                        defKey = byBare[0];
                    }
                }

                if (def == null)
                {
                    continue;
                }

                if (cache.TryGetValue(defKey, out var cached))
                {
                    return cached;
                }

                var mainPath = ResolveTexturePath(def[2], textureFolder);
                if (mainPath == null)
                {
                    continue;
                }

                var isHangar = materialFolder.IndexOf("Hangar", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (isHangar && string.Equals(defKey, "uism02b", StringComparison.OrdinalIgnoreCase))
                {
                    var glass = CreateHangarGlassMaterial(materialFolder, "M_" + Sanitize(defKey), mainPath);
                    cache[defKey] = glass;
                    return glass;
                }

                var material = CreateSceneMaterial(
                    materialFolder,
                    "M_" + Sanitize(defKey),
                    mainPath,
                    ResolveTexturePath(def[4], textureFolder),
                    isHangar ? 1.00f : 0.55f,
                    isHangar ? 0.45f : 0.16f);

                var emissionPath = ResolveTexturePath(def[5], textureFolder);
                if (emissionPath != null)
                {
                    var emission = AssetDatabase.LoadAssetAtPath<Texture2D>(emissionPath);
                    if (emission != null)
                    {
                        material.EnableKeyword("_EMISSION");
                        material.SetTexture("_EmissionMap", emission);
                        material.SetColor("_EmissionColor", Color.white);
                    }
                }

                if (isHangar)
                {
                    var maskPath = defKey.Equals("uism02d", StringComparison.OrdinalIgnoreCase)
                        ? ResolveTexturePath(def[3], textureFolder)
                        : null;
                    ConfigureHangarMaterial(material, defKey, maskPath);
                }

                cache[defKey] = material;
                return material;
            }

            return null;
        }

        private static void ConfigureHangarMaterial(Material material, string name, string lampMaskPath)
        {
            switch (name.ToLowerInvariant())
            {
                case "uism02a":
                    material.color = new Color(0.80f, 0.86f, 0.91f);
                    material.SetVector("_LightMapShadowGain", new Vector4(0.61f, 0.70f, 0.81f, 1f));
                    break;
                case "uism02c":
                    material.color = new Color(0.74f, 0.78f, 0.82f);
                    material.SetVector("_LightMapShadowGain", new Vector4(0.54f, 0.64f, 0.73f, 1f));
                    break;
                case "uism02d":
                    material.color = new Color(0.49f, 0.57f, 0.63f);
                    if (!string.IsNullOrEmpty(lampMaskPath))
                    {
                        material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(lampMaskPath));
                        // The mask has RGB detail underneath its transparent pixels. Only the strips emit.
                        material.SetFloat("_EmissionMaskAlpha", 1f);
                        material.SetColor("_EmissionColor", new Color(1.12f, 1.36f, 1.46f));
                    }
                    break;
                case "uism02e":
                    material.color = new Color(0.84f, 0.86f, 0.88f);
                    break;
                case "uism02fyuanjing":
                    material.color = new Color(0.65f, 0.72f, 0.81f);
                    material.SetVector("_HazeRange", new Vector4(5f, 15f, 0f, 0f));
                    material.SetColor("_HazeTint", new Color(0.24f, 0.28f, 0.32f, 0.50f));
                    break;
                case "uism02f":
                    material.color = new Color(0.81f, 0.82f, 0.83f);
                    material.SetFloat("_LightMapIntensity", 0.82f);
                    material.SetVector("_LightMapShadowGain", new Vector4(0.51f, 0.63f, 0.75f, 1f));
                    material.SetFloat("_FloorReflectionStrength", 0.26f);
                    material.SetFloat("_FloorReflectionMip", 2.6f);
                    break;
                case "uism02h":
                    material.color = new Color(0.66f, 0.73f, 0.80f);
                    material.SetVector("_LightMapShadowGain", new Vector4(0.54f, 0.65f, 0.78f, 1f));
                    break;
                case "uism02i":
                    material.color = new Color(0.72f, 0.77f, 0.83f);
                    break;
                case "uism02m":
                    material.color = new Color(0.98f, 0.925f, 0.85f);
                    material.SetFloat("_LightMapIntensity", 0.97f);
                    material.SetVector("_LightMapShadowGain", new Vector4(0.40f, 0.51f, 0.66f, 1f));
                    material.SetFloat("_FloorReflectionStrength", 0.42f);
                    material.SetFloat("_FloorReflectionMip", 1.35f);
                    break;
            }
            EditorUtility.SetDirty(material);
        }

        private static Material CreateHangarGlassMaterial(string folder, string name, string albedoPath)
        {
            var assetPath = folder + "/" + name + ".mat";
            var shader = Shader.Find("PGRDesktop/HangarGlass");
            var material = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, assetPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            material.renderQueue = -1;
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            material.color = new Color(0.49f, 0.58f, 0.61f, 0.17f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static string ResolveTexturePath(string textureName, string folder)
        {
            if (string.IsNullOrEmpty(textureName))
            {
                return null;
            }

            var path = folder + "/" + textureName + ".png";
            return File.Exists(path) ? path : null;
        }

        private static string Sanitize(string value)
        {
            foreach (var invalid in Path.GetInvalidFileNameChars())
            {
                value = value.Replace(invalid, '_');
            }

            return value;
        }
        private static string FindSceneTexture(string rendererName, string[] textures)
        {
            var digits = System.Text.RegularExpressions.Regex.Match(rendererName, "(\\d{2})");
            if (!digits.Success)
            {
                return null;
            }

            var suffix = "_" + digits.Groups[1].Value + "C";
            return textures.FirstOrDefault(path => Path.GetFileNameWithoutExtension(path).EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
        }

        private static Material GetSceneFallbackMaterial(string folder)
        {
            var path = folder + "/M_fallback.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("PGRDesktop/Character") ?? Shader.Find("Standard"));
                material.color = new Color(0.22f, 0.24f, 0.28f);
                AssetDatabase.CreateAsset(material, path);
            }

            return material;
        }

        private static void ConfigureStageController(GameObject stage, GameObject hangar)
        {
            var controller = stage.GetComponent<Scenes.HomeStageController>();
            if (controller == null)
            {
                controller = stage.AddComponent<Scenes.HomeStageController>();
            }

            controller.Scenes.Clear();
            if (hangar != null)
            {
                controller.Scenes.Add(new Scenes.HomeSceneBinding
                {
                    Id = "hangar",
                    DisplayName = "机库",
                    Root = hangar,
                    CameraPosition = new Vector3(-3.55f, 1.095f, 4.856f),
                    CameraEuler = Scenes.HomeStageController.HangarCameraRotation.eulerAngles,
                    CameraFieldOfView = 43.60282135f,
                    UseSkybox = false,
                    SolidBackgroundColor = new Color(0.165f, 0.205f, 0.235f),
                    WideBloomIntensity = 0.58f,
                    CharacterLighting = Scenes.LobbyCharacterLighting.Hangar
                });
            }

            AddHomeland(stage, controller);
            AddDawnWedding(stage, controller);
            var defaultScene = controller.Scenes.Count > 0 ? controller.Scenes[0].Id : null;
            if (!string.IsNullOrEmpty(defaultScene))
            {
                controller.Show(defaultScene);
            }
        }
        private static void AddContactShadow(GameObject character, string folder)
        {
            var shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            UnityEngine.Object.DestroyImmediate(shadow.GetComponent<Collider>());
            shadow.name = "ContactShadow";
            shadow.transform.SetParent(character.transform, false);
            shadow.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadow.transform.localScale = new Vector3(1.5f, 1.1f, 1f);

            var renderer = shadow.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = CreateContactShadowMaterial(folder);
        }

        private static Material CreateContactShadowMaterial(string folder)
        {
            var materialPath = folder + "/M_ContactShadow.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material != null)
            {
                return material;
            }

            var texturePath = folder + "/contact_shadow.png";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture == null)
            {
                const int size = 128;
                texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                var pixels = new Color[size * size];
                var center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
                for (var y = 0; y < size; y++)
                {
                    for (var x = 0; x < size; x++)
                    {
                        var distance = Vector2.Distance(new Vector2(x, y), center) / (size * 0.5f);
                        var alpha = Mathf.Clamp01(1f - distance);
                        alpha = alpha * alpha * 0.55f;
                        pixels[y * size + x] = new Color(0f, 0f, 0f, alpha);
                    }
                }

                texture.SetPixels(pixels);
                texture.Apply();
                File.WriteAllBytes(texturePath, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(texturePath);
                texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            }

            material = new Material(Shader.Find("Unlit/Transparent"));
            material.mainTexture = texture;
            material.color = new Color(1f, 1f, 1f, 1f);
            AssetDatabase.CreateAsset(material, materialPath);
            return material;
        }

        private static void CreateCharacterCatalog(GameObject stage, GameObject character)
        {
            var prefabFolder = "Assets/Content/Private/Characters/Honglian/Prefabs";
            EnsureFolder(prefabFolder);
            var prefabPath = prefabFolder + "/R1LuxiyaMd010011.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(character, prefabPath);

            var catalogPath = CharacterThumbnailBuilder.CatalogPath;
            var catalog = AssetDatabase.LoadAssetAtPath<Characters.CharacterCatalog>(catalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<Characters.CharacterCatalog>();
                AssetDatabase.CreateAsset(catalog, catalogPath);
            }

            var interactions = new List<Characters.InteractionRule>
            {
                new Characters.InteractionRule(Characters.InteractionTrigger.Enter, "Enter"),
                new Characters.InteractionRule(Characters.InteractionTrigger.Click, "Click") { Cooldown = 0.6f },
                new Characters.InteractionRule(Characters.InteractionTrigger.RepeatedClick, "RepeatedClick")
                {
                    ClickCount = 2,
                    ClickWindow = 0.6f,
                    Cooldown = 1f
                },
                new Characters.InteractionRule(Characters.InteractionTrigger.IdleTimeout, "IdleTimeout") { IdleTimeout = 30f },
                new Characters.InteractionRule(Characters.InteractionTrigger.RandomIdle, "RandomIdle") { ChancePerSecond = 0.02f }
            };

            var driver = character.GetComponent<Characters.CharacterInteractionDriver>();
            if (driver == null)
            {
                driver = character.AddComponent<Characters.CharacterInteractionDriver>();
            }

            driver.Configure(character.GetComponent<Animator>(), interactions);
            prefab = PrefabUtility.SaveAsPrefabAsset(character, prefabPath);

            catalog.Characters.Clear();
            catalog.Characters.Add(new Characters.CharacterDefinition(
                "luxiya",
                "露西亚",
                "honglian",
                "hangar",
                new[]
                {
                    new Characters.SkinDefinition("honglian", "红莲", prefab)
                })
            {
                Interactions = interactions
            });
            var packMessages = ContentPackImporter.ImportAll(catalog);
            foreach (var message in packMessages)
            {
                Debug.Log("[PGRDesktop] content pack: " + message);
            }
            ApplyPyroathRoster(catalog);
            ApplySelenaRoster(catalog);
            ApplyLivJimengRoster(catalog);
            ApplyAlphaNimianRoster(catalog);

            Debug.Log("[PGRDesktop] catalog stats: " + catalog.Characters.Count + " characters, " +
                      catalog.Characters.Sum(character => character.Skins != null ? character.Skins.Count : 0) + " skins");

            var thumbnails = CharacterThumbnailBuilder.BuildAll(catalog);
            foreach (var thumbnail in thumbnails)
            {
                Debug.Log("[PGRDesktop] thumbnail: " + thumbnail);
            }

            EditorUtility.SetDirty(catalog);

            var managerObject = GameObject.Find("CharacterManager") ?? new GameObject("CharacterManager");
            managerObject.transform.SetParent(stage.transform, false);
            var manager = managerObject.GetComponent<Characters.CharacterManager>();
            if (manager == null)
            {
                manager = managerObject.AddComponent<Characters.CharacterManager>();
            }

            manager.Catalog = catalog;
            manager.Parent = stage.transform;
            var clipNames = AssetDatabase.LoadAllAssetsAtPath(CharacterFbx).OfType<AnimationClip>().Select(clip => clip.name).OrderBy(name => name).ToArray();
            Debug.Log("[PGRDesktop] clips (" + clipNames.Length + "): " + string.Join(", ", clipNames));
            Debug.Log("[PGRDesktop] character catalog bound: " + prefabPath);
        }

        private static void ConfigureReflectionProbe(GameObject stage)
        {
            var probeObject = GameObject.Find("StageReflectionProbe");
            if (probeObject == null)
            {
                probeObject = new GameObject("StageReflectionProbe");
            }

            probeObject.transform.SetParent(stage.transform, false);
            probeObject.transform.localPosition = new Vector3(0.76f, 1.2f, 0f);
            var probe = probeObject.GetComponent<ReflectionProbe>();
            if (probe == null)
            {
                probe = probeObject.AddComponent<ReflectionProbe>();
            }

            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(18f, 8f, 18f);
            probe.resolution = 128;
            probe.cullingMask = ~(1 << ChemistryCharacterLayer);
            probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
        }

        private static void ConfigurePostProcessing(GameObject cameraObject, Camera camera)
        {
            // The custom StagePostFx pipeline is the only post stack. Remove the leftover PPv2 layer
            // and volume so the camera never carries two post processing pipelines.
            var layer = cameraObject.GetComponent<PostProcessLayer>();
            if (layer != null)
            {
                UnityEngine.Object.DestroyImmediate(layer);
            }

            var volumeObject = GameObject.Find("PostProcessVolume");
            if (volumeObject != null)
            {
                UnityEngine.Object.DestroyImmediate(volumeObject);
            }
        }
        private static void ConfigureCamera()
        {
            var cameraObject = GameObject.Find("Main Camera");
            if (cameraObject == null)
            {
                cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                cameraObject.AddComponent<Camera>();
                cameraObject.AddComponent<AudioListener>();
            }

            var camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.05f, 0.07f);
            camera.fieldOfView = 42f;
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 500f;
            cameraObject.transform.position = new Vector3(0.764f, 1.3f, 3.05f);
            cameraObject.transform.rotation = Quaternion.LookRotation(new Vector3(0.764f, 1.05f, 0.7f) - cameraObject.transform.position);
        }

        private static void ConfigureLighting(GameObject hangar)
        {
            foreach (var existing in GameObject.FindObjectsOfType<Light>())
            {
                if (existing.type == LightType.Directional)
                {
                    UnityEngine.Object.DestroyImmediate(existing.gameObject);
                }
            }

            var characterMask = 1 << ChemistryCharacterLayer;

            var day = new GameObject("Directional Light-Day");
            var dayLight = day.AddComponent<Light>();
            dayLight.type = LightType.Directional;
            dayLight.color = new Color(1f, 0.965f, 0.945f);
            dayLight.intensity = 0.92f;
            dayLight.shadows = LightShadows.Soft;
            dayLight.cullingMask = characterMask;
            day.transform.rotation = new Quaternion(-0.492965f, -0.777511f, 0.369493f, 0.126239f);

            var rim = new GameObject("Directional Light-Rim");
            var rimLight = rim.AddComponent<Light>();
            rimLight.type = LightType.Directional;
            rimLight.color = new Color(0.72f, 0.80f, 0.95f);
            rimLight.intensity = 0.15f;
            rimLight.shadows = LightShadows.None;
            rimLight.cullingMask = characterMask;
            rim.transform.rotation = Quaternion.Euler(-18f, 160f, 0f);

            var front = new GameObject("Directional Light-Front");
            var frontLight = front.AddComponent<Light>();
            frontLight.type = LightType.Directional;
            frontLight.color = new Color(1f, 0.96f, 0.92f);
            frontLight.intensity = 0.30f;
            frontLight.shadows = LightShadows.None;
            frontLight.cullingMask = characterMask;
            front.transform.rotation = Quaternion.Euler(6f, 180f, 0f);

            var fill = new GameObject("Directional Light-Fill");
            var fillLight = fill.AddComponent<Light>();
            fillLight.type = LightType.Directional;
            fillLight.color = new Color(0.62f, 0.72f, 0.95f);
            fillLight.intensity = 0.18f;
            fillLight.shadows = LightShadows.None;
            fillLight.cullingMask = characterMask;
            fill.transform.rotation = Quaternion.Euler(28f, 200f, 0f);

            CreateEnvironmentLight(hangar, "HangarKey", new Color(1f, 0.95f, 0.92f), 1.1f, Quaternion.Euler(38f, 205f, 0f), true);
            CreateEnvironmentLight(hangar, "HangarFill", new Color(0.62f, 0.72f, 1f), 0.5f, Quaternion.Euler(18f, 20f, 0f), false);


            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.3f, 0.31f, 0.34f);
            RenderSettings.fog = false;
        }

        private static Light CreateEnvironmentLight(GameObject parent, string name, Color color, float intensity, Quaternion rotation, bool shadows)
        {
            if (parent == null)
            {
                return null;
            }

            var lightObject = new GameObject(name);
            lightObject.transform.SetParent(parent.transform, false);
            lightObject.transform.rotation = rotation;
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.cullingMask = ~(1 << ChemistryCharacterLayer);
            return light;
        }
    }
}
