using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PGRDesktop.Characters;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PGRDesktop.Editor
{
    public static partial class ContentBuilder
    {
        private const string ShimmerFolder = "Assets/Content/Private/Characters/PyroathShimmer";
        private const string ShimmerPrefab = ShimmerFolder + "/R6LuxiyaMd019271.prefab";

        [MenuItem("PGR Desktop/Build Pyroath Shimmer")]
        public static void BuildPyroathShimmer()
        {
            var source = LoadShimmerAsset<TextAsset>("source.json");
            var data = JsonUtility.FromJson<ShimmerSource>(source.text);
            foreach (var texture in data.textures)
                ConfigureShimmerTexture(texture);

            EnsureFolder(ShimmerFolder + "/Materials");
            var shader = Shader.Find("PGRDesktop/Shimmer");
            if (shader == null)
                throw new InvalidOperationException("Shimmer shader is missing.");
            var materials = data.materials.ToDictionary(material => material.id,
                material => CreateShimmerMaterial(shader, material));
            var wrist = BuildShimmerWrist(data.wrist);
            var character = CreateShimmerModel(data.character, materials);
            try
            {
                var head = character.GetComponentsInChildren<Transform>(true).Single(bone => bone.name == "Bip001Head");
                var face = character.transform.Find("R6LuxiyaMd010011Face");
                face.gameObject.AddComponent<FaceLightingBasis>().Configure(head, character.transform);
                ConfigureShimmerFringe(character, head, data.fringe);
                var animator = character.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.runtimeAnimatorController = BuildShimmerController(character.transform);

                character.AddComponent<ShimmerLobbyEffects>();

                var forearm = character.GetComponentsInChildren<Transform>(true)
                    .Single(bone => bone.name == "Bip001RForearm");
                PrefabUtility.InstantiatePrefab(wrist, forearm);
                SetLayerRecursively(character, ChemistryCharacterLayer);
                if (PrefabUtility.SaveAsPrefabAsset(character, ShimmerPrefab) == null)
                    throw new InvalidOperationException("Could not save the Shimmer prefab.");
            }
            finally
            {
                Object.DestroyImmediate(character);
            }

            var catalog = AssetDatabase.LoadAssetAtPath<CharacterCatalog>(CharacterThumbnailBuilder.CatalogPath);
            var definition = catalog != null ? catalog.Get(PyroathId) : null;
            if (definition == null)
                throw new InvalidOperationException("Build the Pyroath character catalog first.");
            ApplyShimmerSkin(definition);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            CharacterThumbnailBuilder.BuildAll(catalog, PyroathId, ShimmerLobbyEffects.SkinId);
        }

        private static void ApplyShimmerSkin(CharacterDefinition character)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ShimmerPrefab);
            if (prefab == null)
                return;
            var existing = character.Skins.FindIndex(skin => skin.Id == ShimmerLobbyEffects.SkinId);
            var definition = new SkinDefinition(ShimmerLobbyEffects.SkinId, "粼海浮荧", prefab);
            if (existing < 0)
                character.Skins.Add(definition);
            else
                character.Skins[existing] = definition;
        }

        private static T LoadShimmerAsset<T>(string relative) where T : Object =>
            LoadStagedAsset<T>(ShimmerFolder, relative);

        private static T LoadStagedAsset<T>(string folder, string relative) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(folder + "/" + relative)
            ?? throw new FileNotFoundException("Staged asset is missing.", folder + "/" + relative);

        private static void ConfigureShimmerFringe(GameObject character, Transform head, ShimmerFringe data,
            string folder = ShimmerFolder, string fringeName = "R6LuxiyaMd019271Hair01", float closeTextureBlend = 0.31f)
        {
            // Older staged content can still be rebuilt before the original textures are restaged.
            if (data == null)
                return;
            var fringe = character.transform.Find(fringeName).GetComponent<SkinnedMeshRenderer>();
            var path = folder + "/Materials/FringeClose.mat";
            if (folder == ShimmerFolder)
                path = folder + "/Materials/ShimmerFringeClose.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(fringe.sharedMaterial);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.CopyPropertiesFromMaterial(fringe.sharedMaterial);
            }
            material.SetTexture("_HairHETTex", LoadStagedAsset<Texture2D>(folder, data.hairTexture));
            material.SetColor("_HairHETTint", Color.white);
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.renderQueue = data.queue;
            EditorUtility.SetDirty(material);
            var renderers = Array.ConvertAll(data.maskRenderers,
                name => character.transform.Find(name).GetComponent<SkinnedMeshRenderer>());
            var textures = Array.ConvertAll(data.masks, mask => LoadStagedAsset<Texture2D>(folder, mask));
            character.AddComponent<ShimmerFringeTransparency>().Configure(head, fringe, material, renderers, textures,
                data.fadeDistance, closeTextureBlend);
        }

        private static GameObject BuildShimmerWrist(ShimmerAssetReference[] references)
        {
            const string prefab = "FxR6LuxiyaBip001RForearm.prefab";
            var template = LoadShimmerAsset<TextAsset>("wrist-template.txt").text;
            foreach (var reference in references.OrderByDescending(item => item.marker.Length))
            {
                var guid = AssetDatabase.AssetPathToGUID(ShimmerFolder + "/" + reference.path);
                if (string.IsNullOrEmpty(guid))
                    throw new FileNotFoundException("Missing wrist effect asset.", reference.path);
                template = template.Replace(reference.marker, guid);
            }
            var path = ShimmerFolder + "/" + prefab;
            if (!File.Exists(path) || File.ReadAllText(path) != template)
            {
                File.WriteAllText(path, template);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            return LoadShimmerAsset<GameObject>(prefab);
        }

        private static GameObject CreateShimmerModel(ShimmerModel data, Dictionary<string, Material> materials,
            string folder = ShimmerFolder, Dictionary<string, Transform> sourceObjects = null)
        {
            foreach (var geometry in data.renderers)
            {
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + "/" + geometry.mesh)
                    ?? throw new FileNotFoundException("Missing character mesh.", geometry.mesh);
                if (mesh.vertexCount == 0 || mesh.bindposes.Length > geometry.bones.Length)
                    throw new InvalidOperationException($"Invalid Shimmer mesh {mesh.name}: {mesh.vertexCount} vertices, " +
                        $"{mesh.bindposes.Length} bind poses and {geometry.bones.Length} bones.");
            }

            var nodes = new Dictionary<string, Transform>();
            GameObject root = null;
            foreach (var node in data.nodes)
            {
                var part = new GameObject(node.name);
                nodes.Add(node.id, part.transform);
                if (sourceObjects != null)
                    sourceObjects.Add(node.sourceObject, part.transform);
                if (string.IsNullOrEmpty(node.parent))
                    root = part;
                else
                    part.transform.SetParent(nodes[node.parent], false);
                part.transform.SetLocalPositionAndRotation(node.position, node.rotation);
                part.transform.localScale = node.scale;
                part.SetActive(node.active);
            }
            foreach (var source in data.renderers)
            {
                var renderer = nodes[source.node].gameObject.AddComponent<SkinnedMeshRenderer>();
                renderer.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + "/" + source.mesh);
                renderer.sharedMaterials = Array.ConvertAll(source.materials, material => materials[material]);
                // Alpha03's source renderer has two trailing joints with no bind poses.
                renderer.bones = source.bones.Take(renderer.sharedMesh.bindposes.Length).Select(bone => nodes[bone]).ToArray();
                renderer.rootBone = nodes[source.root];
                renderer.localBounds = new Bounds(source.center, source.extent * 2f);
                renderer.sortingOrder = source.sort;
                renderer.enabled = source.enabled;
                renderer.receiveShadows = source.receives;
                renderer.shadowCastingMode = source.materials.Length > 0 &&
                    renderer.sharedMaterial.renderQueue < 2500 && !renderer.name.EndsWith("Eye", StringComparison.Ordinal)
                    ? (ShadowCastingMode)source.casts : ShadowCastingMode.Off;
            }
            foreach (var source in data.springs)
            {
                var motion = nodes[source.node].gameObject.AddComponent<ShimmerBoneMotion>();
                var springRoot = nodes[source.root];
                var useXiguangChestTuning = folder == XiguangFolder &&
                    (springRoot.name == "ChestBoneL003" || springRoot.name == "ChestBoneR003");
                var useDawnChestTuning = folder == DawnFolder &&
                    (springRoot.name == "OppeinBoneL00" || springRoot.name == "OppeinBoneR00");
                // Make the short follow-through readable at lobby camera distance.
                var dampingScale = useXiguangChestTuning ? 0.77f : useDawnChestTuning ? 0.90f : 1f;
                var weightScale = useXiguangChestTuning ? 1.65f : useDawnChestTuning ? 1.40f : 1f;
                motion.Configure(springRoot, source.rate, source.damping * dampingScale,
                    source.elasticity, source.stiffness, source.inertia,
                    Mathf.Clamp01(source.weight * weightScale), source.endOffset);
                if (source.colliders?.Length > 0)
                {
                    var curve = new AnimationCurve(Array.ConvertAll(source.radiusCurve, key =>
                        new Keyframe(key.time, key.value, key.inSlope, key.outSlope)));
                    motion.ConfigureCollisions(source.radius, curve, source.colliders.Where(collider => collider.enabled)
                        .Select(collider => new ShimmerBoneMotion.BoneCollider
                        {
                            Node = nodes[collider.node],
                            Center = collider.center,
                            Axis = collider.direction == 0 ? Vector3.right :
                                collider.direction == 1 ? Vector3.up : Vector3.forward,
                            Radius = collider.radius,
                            Height = collider.height
                        }).ToArray());
                }
                motion.enabled = source.enabled;
            }
            return root;
        }

        private static void ConfigureShimmerTexture(ShimmerTexture data, string folder = ShimmerFolder,
            bool filterDistantDetail = false)
        {
            if (data.kind == "cube")
                return;
            var importer = (TextureImporter)AssetImporter.GetAtPath(folder + "/" + data.path);
            var textureType = data.kind == "normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
            var filter = filterDistantDetail ? FilterMode.Trilinear : (FilterMode)Mathf.Clamp(data.filter, 0, 2);
            var mipmaps = filterDistantDetail || data.mipmaps;
            if (importer.textureType == textureType && importer.sRGBTexture == (data.kind == "color") &&
                importer.wrapModeU == (TextureWrapMode)data.wrapU && importer.wrapModeV == (TextureWrapMode)data.wrapV &&
                importer.mipmapEnabled == mipmaps && importer.filterMode == filter &&
                (!filterDistantDetail || importer.anisoLevel == 4) &&
                importer.textureCompression == TextureImporterCompression.CompressedHQ)
                return;

            importer.textureType = textureType;
            importer.sRGBTexture = data.kind == "color";
            importer.wrapModeU = (TextureWrapMode)data.wrapU;
            importer.wrapModeV = (TextureWrapMode)data.wrapV;
            importer.filterMode = filter;
            importer.mipmapEnabled = mipmaps;
            if (filterDistantDetail)
                importer.anisoLevel = 4;
            importer.alphaIsTransparency = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            if (textureType == TextureImporterType.NormalMap)
            {
                importer.swizzleR = TextureImporterSwizzle.A;
                importer.swizzleA = TextureImporterSwizzle.One;
            }
            importer.SaveAndReimport();
        }

        private static Material CreateShimmerMaterial(Shader shader, ShimmerMaterial data)
        {
            var path = ShimmerFolder + "/Materials/" + data.id + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var basePart = data.name switch
            {
                "R6LuxiyaMd019271Face" => "Face",
                "R6LuxiyaMd019271Body" => "Body",
                "R6LuxiyaMd019271Eye" => "Eye",
                "R6LuxiyaMd019271Hair01" => "Hair01",
                _ => null
            };
            var original = basePart == null ? null : AssetDatabase.LoadAssetAtPath<Material>(
                PyroathMaterialFolder + "/M_" + PyroathSharedPartPrefix + basePart + ".mat");
            var wrist = data.name == "FxR6LuxiyaWenli1874" || data.name == "FxR6LuxiyaStar1809" ||
                        data.name == "FxR6LuxiyaPaoPao1801";
            var configured = original != null ? new Material(original)
                : new Material(wrist ? Shader.Find("PGRDesktop/Lobby Effect") : shader);
            configured.name = data.name;
            foreach (var entry in data.textures)
            {
                if (configured.HasProperty(entry.name))
                    SetShimmerTexture(configured, data, entry.name, entry.name);
            }

            if (original != null)
            {
                SetShimmerTexture(configured, data, "_LightMapTex", "_MaskTex");
                configured.renderQueue = data.queue;
                switch (basePart)
                {
                    case "Face":
                        configured.SetFloat("_OutlineType", 0f);
                        configured.SetColor("_PGRFaceTint", new Color(0.982f, 1.002f, 1.004f));
                        configured.SetFloat("_PGRFaceRampStrength", 0.24f);
                        configured.SetVector("_PGRFaceDetail", new Vector4(0.092f, 0.23f, 1f, 0.45f));
                        break;
                    case "Body":
                        configured.SetFloat("_OutlineType", 0f);
                        configured.SetFloat("_UseBumpMap", 1f);
                        configured.SetFloat("_BumpScale", 0.24f);
                        configured.SetColor("_PGRDiffuseTint", new Color(0.881f, 0.987f, 1.037f));
                        configured.SetColor("_PGRVertexOcclusionTint", new Color(0.966f, 0.891f, 0.942f));
                        break;
                    case "Hair01":
                        configured.SetFloat("_OutlineType", 0f);
                        configured.SetFloat("_HairHETStrength", 0f);
                        configured.SetFloat("_PGRHairHighlightMask", 1f);
                        configured.SetColor("_PGRHairSheen", new Color(0.31f, 0.40f, 0.57f, 0.24f));
                        configured.SetVector("_PGRSurfaceLighting", new Vector4(0.15f, 0.13f, 0f, 26f));
                        break;
                    case "Eye":
                        configured.SetColor("_Color", new Color(0.974f, 0.954f, 0.976f));
                        configured.SetFloat("_AlphaHighlight", 0f);
                        break;
                }
            }
            else if (wrist)
            {
                configured.renderQueue = data.queue;
                foreach (var property in new[] { "_SrcBlend", "_DstBlend", "_ZWrite", "_CullMode", "_CustomAlpha" })
                    configured.SetFloat(property, data.Float(property, configured.GetFloat(property)));
                foreach (var property in new[] { "_TintColor", "_MainTexColor", "_SecondColor", "_RimColor" })
                    configured.SetColor(property, data.Color(property, configured.GetColor(property)));
                configured.SetVector("_MainTexAlphaSelectorParams",
                    data.Color("_MainTexAlphaSelectorParams", new Color(0f, 0f, 0f, 1f)));
                configured.SetFloat("_RimStrength", data.keywords.Contains("_RIM_LERP_WITH_ALPHA") ? 0.45f : 0f);
                if (data.name == "FxR6LuxiyaWenli1874")
                {
                    var rim = configured.GetColor("_RimColor");
                    rim.a = 0.34f;
                    configured.SetColor("_RimColor", rim);
                    var main = configured.GetColor("_MainTexColor");
                    main.a = 0.68f;
                    configured.SetColor("_MainTexColor", main);
                    configured.SetColor("_LuminanceTint", new Color(1.03f, 1.55f, 1.86f, 0.68f));
                    configured.SetFloat("_OpacityScale", 2.8f);
                }
                configured.SetFloat("_EffectBrightness", 3.4f);
                configured.SetFloat("_SecondStrength", data.keywords.Contains("_SECOND_TEX") ? 0.65f : 0f);
                configured.SetFloat("_FlowStrength", data.Float("_FlowIntensity", 0.1f) * 0.3f);
                configured.SetVector("_FlowSpeed", data.Color("_FlowSpeed", new Color(0f, 0.1f, 0f, 0f)));
            }
            else
            {
                ConfigureShimmerLayer(configured, data);
            }
            if (material == null)
            {
                material = configured;
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                EditorUtility.CopySerialized(configured, material);
                Object.DestroyImmediate(configured);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ConfigureShimmerLayer(Material material, ShimmerMaterial data)
        {
            material.renderQueue = data.queue >= 0 ? data.queue : 3215;
            material.SetFloat("_SrcBlend", data.Float("_SrcBlend", 1f));
            material.SetFloat("_DstBlend", data.Float("_DstBlend", 0f));
            material.SetFloat("_ZWrite", data.Float("_ZWrite", 1f));
            material.SetFloat("_CullMode", data.Float("_CullMode", data.Float("_Cull", 0f)));
            material.SetFloat("_Alpha", data.Float("_Alpha", 1f));
            material.SetFloat("_Cutoff", data.shader.Contains("_ALPHACLIP") ? data.Float("_Cutoff", 0f) : 0f);
            material.SetColor("_Color", data.Color("_AlbedoColor", Color.white));
            material.SetFloat("_Roughness", data.Float("_Roughness", 0.5f));
            material.SetFloat("_Metallic", data.Float("_Metallic", 0f));
            material.SetFloat("_BumpScale", 0.47f * data.Float("_BumpScale", 1f));
            material.SetFloat("_UseAlpha", data.Float("_DstBlend", 0f) > 0 ? 1f : 0f);
            material.SetFloat("_EmissionIntensity", data.Float("_EmissionIntensity", 0f));
            material.SetFloat("_SpecularStrength", data.Float("_PBRSpecularIntensity", 1f));
            material.SetFloat("_ReflectionStrength", material.GetTexture("_CubeMap") != null
                ? 0.34f * data.Float("_CubemapIntensity", 1f) : 0f);
            if (material.GetTexture("_PBRMask") != null)
                material.SetVector("_PbrMapParams", new Vector4(data.Float("_MetallicMapScale", 1f),
                    data.Float("_RoughnessMapScale", 1f), data.Float("_PBRRate", 1f), 1f));
            if (data.shader.Contains("_USE_MATCAP") && data.textures.Any(item => item.name == "_MatCapTex"))
            {
                material.SetFloat("_MatCapStrength", data.name == "R6LuxiyaMd019271Alpha01" ? 0.68f : 0.26f);
                material.SetVector("_MatCapParams", new Vector4(data.Float("_MatCapYScale", 0f),
                    data.Float("_MatcapMask", 0f), data.Float("_MapCapShadowStrength", 0f), 0f));
            }
            material.SetFloat("_SurfaceRampStrength", data.textures.Any(item => item.name == "_SkinRamp") ? 0.25f : 0f);
            material.SetColor("_ShadowColor", data.Color("_FirstShadowColor", new Color(0.78f, 0.81f, 0.89f)));

            if (data.shader == "XCharacter/Outline")
            {
                material.SetFloat("_Layer", 5f);
                material.SetFloat("_CullMode", 1f);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                var outline = data.Color("_OutlineColor", new Color(0.16f, 0.17f, 0.22f, 0.3f));
                var skinOutline = data.name.EndsWith("FaceOL", StringComparison.Ordinal) ||
                                  data.name.EndsWith("BodyOL", StringComparison.Ordinal);
                outline.a = Mathf.Min(outline.a, skinOutline ? 0.40f : 0.42f);
                material.SetColor("_OutlineColor", outline);
                if (data.keywords.Contains("_MULTI_OUTLINE_COLOR") && data.name == "R6LuxiyaMd019271Hair02OL")
                {
                    var tipColor = data.Color("_OutlineColor2", outline);
                    tipColor.a = 1f;
                    material.SetColor("_OutlineTipColor", tipColor);
                }
                material.SetFloat("_OutlineCoverage", skinOutline ? 1f : 0f);
                material.SetFloat("_OutlineWidth", data.Float("_XCharOutlineWidth", 1f) * 0.00063f);
            }
            else if (data.shader == "XTransparentBloomModify")
            {
                material.SetFloat("_Layer", 4f);
                material.SetFloat("_ColorMask", (float)ColorWriteMask.Alpha);
                material.SetFloat("_BloomFactor", data.Float("_BloomFactor", 0.03f));
                material.SetFloat("_BlendOpAlpha", (float)BlendOp.Max);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
                material.SetFloat("_ZWrite", 0f);
            }
            else if (data.shader == "XCharacter/CharacterSparkle")
            {
                var cloth = data.name.StartsWith("R6LuxiyaMd019271Alpha", StringComparison.Ordinal);
                if (cloth)
                {
                    material.renderQueue = data.queue >= 0 ? data.queue : 3015;
                    material.SetFloat("_ClothSparkle", 0.20f);
                }
                material.SetFloat("_Layer", 3f);
                material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.SetFloat("_EmissionIntensity", data.Float("_Intensity", 1f));
                material.SetVector("_SparklePattern", new Vector4(data.Float("_Power", 1f),
                    data.Float("_MaxBrightness", 1f), data.Float("_ShiningSpeed", 0f), 0f));
                material.SetVector("_SparkleLight", new Vector4(data.Float("_Atten", 0.1f),
                    data.Float("_AttenSmooth", 0.01f), 0f, 0f));
                material.SetColor("_Color", data.Color("_Color", Color.white));
            }
            else if (data.name.StartsWith("FxR6LuxiyaWaterMA", StringComparison.Ordinal))
            {
                var opaque = data.name.EndsWith("1704", StringComparison.Ordinal);
                material.SetFloat("_Layer", opaque ? 1f : 2f);
                SetShimmerTexture(material, data, "_EffectTex", opaque ? "_Effect_MainTex" : "_MainTex");
                SetShimmerTexture(material, data, "_EffectMask", opaque ? "_Effect_MaskTex" : "_MaskTex");
                SetShimmerTexture(material, data, "_DissolutionTex", opaque ? "_Effect_DissolutionTex" : "_DissolutionTex");
                SetShimmerTexture(material, data, "_SecondTex", opaque ? "_Effect_SecondTex" : "_SecondTex");
                material.SetVector("_FlowSpeed", data.Color("_FlowSpeed", new Color(0f, 0.1f, 0f, 0.3f)));
                material.SetFloat("_FlowIntensity", data.Float("_FlowIntensity", 0.05f));
                var prefix = opaque ? "_Effect_" : "_";
                material.SetFloat("_DissolutionThreshold", data.Float(prefix + "DissolutionThreshold", 0.38f));
                material.SetFloat("_DissolutionSoftness", data.Float(prefix + "DissolutionSoftness", 0.15f));
                material.SetFloat("_CharacterDissolutionThreshold", data.Float("_CharacterDissolutionThreshold", 0.848f));
                material.SetFloat("_CharacterDissolutionSoftness", data.Float("_CharacterDissolutionSoftness", 1f));
                material.SetColor("_WaterMainColor", data.Color(prefix + "MainTexColor", Color.white));
                material.SetColor("_WaterSecondColor", data.Color(prefix + "SecondColor", Color.white));
                material.SetColor("_WaterTint", data.Color(prefix + "TintColor", Color.white));
                material.SetColor("_WaterEdgeColor", data.Color(prefix + "DissolutionColor", Color.white));
                material.SetColor("_WaterEdgeStartColor", data.Color("_DissolutionColorStart", Color.clear));
                material.SetVector("_WaterUvRotation", data.Color("_MainRotationParams", new Color(1f, 0f, 0f, 1f)));
                material.SetVector("_WaterMaskRotation", data.Color(prefix + "MaskRotationParams", new Color(1f, 0f, 0f, 1f)));
                if (!opaque)
                {
                    var mapFlow = data.Color("_FlowIntensityToMultiMap", Color.white);
                    material.SetVector("_WaterMapFlow", new Vector4(mapFlow.r * data.Float("IF_MainTexFlowMap", 1f),
                        mapFlow.g, mapFlow.b * data.Float("IF_MaskFlowMapKeyword", 0f),
                        mapFlow.a * data.Float("IF_DissolutionFlowMap", 1f)));
                }
                else
                {
                    var mapFlow = data.Color("_FlowIntensityParamter", new Color(1f, 1f, 2f, 1f));
                    material.SetVector("_WaterMapFlow", new Vector4(mapFlow.r * data.Float("IF_MainTexFlowMap", 1f),
                        1f, mapFlow.g * data.Float("IF_MaskFlowMapKeyword", 0f),
                        mapFlow.b * data.Float("IF_DissolutionFlowMap", 1f)));
                    material.SetVector("_WaterDissolutionSpeed", data.Color("_Effect_DissolutionParamter", Color.clear));
                }
                var brightness = opaque ? "_Effect_Brightness" : "_EffectBrightness";
                material.SetVector("_WaterLight", new Vector4(data.Float(brightness, 1f),
                    data.Float("_DissolutionColorOffset", 0f), data.Float("_DissolutionColorIntensity", 0f), 0f));
                var exposure = opaque ? new Vector3(0.75f, 0.88f, 0.61f) : new Vector3(0.80f, 0.83f, 0.87f);
                material.SetVector("_WaterChannelGain", new Vector4(exposure.x * data.Float(brightness + "R", 1f),
                    exposure.y * data.Float(brightness + "G", 1f), exposure.z * data.Float(brightness + "B", 1f), 0f));
                // The two source passes displace independently. Reduce the displacement for the desktop's shared depth buffer.
                const float displacementScale = 0.28f;
                material.SetVector("_WaterVertexMotion", new Vector4(data.Float("_VertexOffset_Speed_R", 0f),
                    data.Float("_VertexOffset_Speed_G", 0f), data.Float("_VertexOffset_Strength_R", 0f) * displacementScale,
                    data.Float("_VertexOffset_Strength_G", 0f) * displacementScale));
                var skirt = data.name.EndsWith("1706", StringComparison.Ordinal);
                material.SetVector("_WaterRamp", skirt ? new Vector4(0.68f, 0.98f, 1f, 0f) : new Vector4(0.16f, 0.67f, 0f, 0f));
                material.SetColor("_WaterColor", new Color(0.23f, 0.94f, 1.15f));
            }
            else if (data.shader.Contains("_ALBEDO_DETAIL"))
            {
                material.SetFloat("_HasClothDetail", 1f);
                material.SetFloat("_Alpha", data.Float("_Alpha", 1f) * 0.94f);
                material.SetColor("_SilkTint", new Color(0.88f, 0.92f, 1.04f, 0.49f));
                if (data.shader.Contains("_USE_EMISSION_FLOWING"))
                {
                    material.SetColor("_EmissionColor", data.Color("_EmissionColor", Color.white));
                    material.SetFloat("_EmissionIntensity", data.Float("_EmissionIntensity", 0f) * 0.72f);
                }
            }
            else if (data.name == "R6LuxiyaMd019271Cloth")
            {
                material.SetColor("_SilkTint", new Color(1.14f, 0.97f, 1.14f, 0.66f));
                material.SetFloat("_PearlResponse", 1f);
            }
            else if (data.name == "R6LuxiyaMd019271Alpha01")
            {
                material.SetFloat("_PearlResponse", 1f);
            }

            if (material.GetFloat("_DstBlend") != (float)BlendMode.Zero)
            {
                // Color overlays use their own opacity without replacing the underlying bloom weight.
                material.SetFloat("_SrcBlendAlpha", (float)BlendMode.Zero);
                material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            }
        }

        private static void SetShimmerTexture(Material material, ShimmerMaterial data, string property, string source,
            string folder = ShimmerFolder)
        {
            var entry = data.textures.FirstOrDefault(item => item.name == source);
            if (entry == null)
                return;
            material.SetTexture(property, LoadStagedAsset<Texture>(folder, entry.path));
            material.SetTextureScale(property, entry.scale);
            material.SetTextureOffset(property, entry.offset);
        }

        private static AnimatorController BuildShimmerController(Transform root, string folder = ShimmerFolder,
            string name = "ShimmerDisplay", params string[] extraActions)
        {
            var path = folder + "/" + name + ".controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
                ?? AnimatorController.CreateAnimatorControllerAtPath(path);
            var machine = controller.layers[0].stateMachine;
            var idle = SetShimmerState(machine, LobbyActions.IdleState, PrepareShimmerClip(root, "StandAct0101", true, folder),
                null, new Vector3(270, 50));
            var states = LobbyActions.All.Select(entry => entry.State);
            var actions = states.Concat(extraActions).ToArray();
            for (var i = 0; i < actions.Length; i++)
            {
                var action = actions[i];
                SetShimmerState(machine, action, PrepareShimmerClip(root, action, false, folder),
                    idle, new Vector3(510 + 230 * (i / 5), 60 * (i % 5 + 1)));
            }
            var display = machine.states.FirstOrDefault(child => child.state.name == "UiStand1").state;
            if (display != null)
                machine.RemoveState(display);
            return controller;
        }

        private static AnimationClip PrepareShimmerClip(Transform root, string name, bool loop, string folder)
        {
            var clip = LoadStagedAsset<AnimationClip>(folder, "Animations/" + name + ".anim");
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            PreparePyroathDisplayCurves(root, clip);
            clip.EnsureQuaternionContinuity();
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static AnimatorState SetShimmerState(AnimatorStateMachine machine, string name,
            AnimationClip clip, AnimatorState idle, Vector3 position)
        {
            var state = machine.states.FirstOrDefault(child => child.state.name == name).state
                ?? machine.AddState(name, position);
            state.motion = clip;
            if (idle == null)
                machine.defaultState = state;
            else
            {
                var transition = state.transitions.FirstOrDefault(item => item.destinationState == idle)
                    ?? state.AddTransition(idle);
                transition.hasExitTime = true;
                transition.exitTime = 1f;
                transition.hasFixedDuration = true;
                transition.duration = 0.18f;
                EditorUtility.SetDirty(transition);
            }
            EditorUtility.SetDirty(state);
            EditorUtility.SetDirty(machine);
            return state;
        }

        [Serializable] private sealed class ShimmerSource
        {
            public ShimmerModel character;
            public ShimmerMaterial[] materials;
            public ShimmerTexture[] textures;
            public ShimmerAssetReference[] wrist;
            public ShimmerFringe fringe;
        }

        [Serializable] private sealed class ShimmerFringe
        {
            public string hairTexture;
            public string[] maskRenderers, masks;
            public float fadeDistance;
            public int queue;
        }

        [Serializable] private sealed class ShimmerAssetReference
        {
            public string marker, path;
        }

        [Serializable] private sealed class ShimmerModel
        {
            public ShimmerNode[] nodes;
            public ShimmerRenderer[] renderers;
            public ShimmerSpring[] springs;
        }

        [Serializable] private sealed class ShimmerSpring
        {
            public string node, root;
            public Vector3 endOffset;
            public float rate, damping, elasticity, stiffness, inertia, weight, radius;
            public bool enabled;
            public ShimmerCollider[] colliders;
            public ShimmerRadiusKey[] radiusCurve;
        }

        [Serializable] private sealed class ShimmerCollider
        {
            public string node;
            public Vector3 center;
            public int direction;
            public float radius, height;
            public bool enabled;
        }

        [Serializable] private sealed class ShimmerRadiusKey
        {
            public float time, value, inSlope, outSlope;
        }

        [Serializable] private sealed class ShimmerNode
        {
            public string id, parent, name, sourceObject;
            public bool active;
            public Vector3 position, scale;
            public Quaternion rotation;
        }

        [Serializable] private sealed class ShimmerRenderer
        {
            public string node, mesh, root;
            public string[] materials, bones;
            public Vector3 center, extent;
            public int sort, casts;
            public bool enabled, receives;
        }

        [Serializable] private sealed class ShimmerTexture
        {
            public string path, kind;
            public int wrapU, wrapV, filter;
            public bool mipmaps;
        }

        [Serializable] private sealed class ShimmerMaterial
        {
            public string id, name, shader;
            public string[] keywords;
            public int queue;
            public ShimmerSlot[] textures;
            public ShimmerFloat[] floats;
            public ShimmerColor[] colors;
            public float Float(string key, float fallback) => floats.FirstOrDefault(item => item.name == key)?.value ?? fallback;
            public Color Color(string key, Color fallback) => colors.FirstOrDefault(item => item.name == key)?.value ?? fallback;
        }

        [Serializable] private sealed class ShimmerSlot
        {
            public string name, path;
            public Vector2 scale, offset;
        }

        [Serializable] private sealed class ShimmerFloat
        {
            public string name;
            public float value;
        }

        [Serializable] private sealed class ShimmerColor
        {
            public string name;
            public Color value;
        }
    }
}
