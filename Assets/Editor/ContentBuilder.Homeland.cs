using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PGRDesktop.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PGRDesktop.Editor
{
    public static partial class ContentBuilder
    {
        private const string HomelandFolder = "Assets/Content/Private/Scenes/Homeland";
        private const string HomelandFbx = HomelandFolder + "/UiMain3dSpace.fbx";
        private const string HomelandMaterialFolder = HomelandFolder + "/Materials";

        [MenuItem("PGR Desktop/Build Homeland Scene")]
        public static void BuildHomeland()
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Home.unity");
            var stage = scene.GetRootGameObjects().Single(root => root.name == StageName);
            var controller = stage.GetComponent<HomeStageController>();
            var previous = controller.Get("homeland");
            if (previous != null)
            {
                UnityEngine.Object.DestroyImmediate(previous.Root);
                controller.Scenes.Remove(previous);
            }

            if (!AddHomeland(stage, controller))
            {
                throw new InvalidOperationException("The private Homeland scene model is missing: " + HomelandFbx);
            }

            controller.Show(controller.Scenes[0].Id);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static bool AddHomeland(GameObject stage, HomeStageController controller)
        {
            if (!(AssetImporter.GetAtPath(HomelandFbx) is ModelImporter importer))
            {
                return false;
            }

            if (importer.globalScale != 1f || importer.useFileScale || importer.importAnimation ||
                importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.globalScale = 1f;
                importer.useFileScale = false;
                importer.importAnimation = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(HomelandFbx);
            var definition = JsonUtility.FromJson<HomelandDefinition>(
                File.ReadAllText(HomelandFolder + "/renderer-materials.json"));
            var bakedLight = HomelandTexture("lightmaps/Lightmap-0_comp_light");
            var materials = BuildHomelandMaterials();
            var root = (GameObject)PrefabUtility.InstantiatePrefab(model, stage.transform);
            root.name = "Homeland";
            var byPath = definition.renderers.GroupBy(row => HomelandPath(row.path.Substring(row.path.IndexOf('/') + 1)))
                .ToDictionary(group => group.Key, group => new Queue<HomelandRenderer>(group));
            var baked = new List<Renderer>();
            var offsets = new List<Vector4>();
            var indices = new List<int>();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var path = AnimationUtility.CalculateTransformPath(renderer.transform, root.transform);
                if (!byPath.TryGetValue(HomelandPath(path), out var candidates) || candidates.Count == 0)
                {
                    throw new InvalidDataException("No authored Homeland material binding for " + path);
                }

                var row = candidates.Dequeue();
                var materialName = row.materials.Single();
                renderer.enabled = row.rendererEnabled && row.activeSelf && materials.ContainsKey(materialName);
                if (!renderer.enabled)
                {
                    continue;
                }

                renderer.sharedMaterial = materials[materialName];
                if (row.HasLightmap)
                {
                    baked.Add(renderer);
                    offsets.Add(row.bake.lightmapOffsetScale);
                    indices.Add(row.bake.lightmapIndex);
                }
                else
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
            }

            // The original sky dome would sit inside the large planet. The skybox draws behind both.
            root.transform.Find("XSkybox").gameObject.SetActive(false);
            root.transform.Find("GroupParticle/S02801_Earth (1)").gameObject.SetActive(false);
            var bakeCount = definition.renderers.Count(row => row.HasLightmap);
            if (baked.Count != bakeCount)
            {
                throw new InvalidDataException($"Bound {baked.Count} of {bakeCount} authored Homeland lightmaps.");
            }

            var lightmaps = root.AddComponent<SceneLightmapSet>();
            lightmaps.LightmapColors = new[] { bakedLight };
            lightmaps.Renderers = baked.ToArray();
            lightmaps.LightmapOffsets = offsets.ToArray();
            lightmaps.LightmapIndices = indices.ToArray();

            var key = CreateEnvironmentLight(root, "HomelandKey", new Color(0.8157f, 0.8707f, 1f), 0.4f,
                root.transform.Find("Directional Light").rotation, false);
            key.renderMode = LightRenderMode.ForcePixel;
            var camera = root.transform.Find("UiCamContainer/CamFarMain");
            controller.Scenes.Add(new HomeSceneBinding
            {
                Id = "homeland",
                DisplayName = "家园",
                Root = root,
                CameraPosition = camera.position,
                CameraEuler = camera.eulerAngles,
                CameraFieldOfView = 45f,
                UseSkybox = true,
                SkyboxMaterial = HomelandMaterial("Starfield", "PGRDesktop/Homeland/Starfield"),
                WideBloomIntensity = 0.32f,
                CharacterLighting = LobbyCharacterLighting.Homeland
            });
            root.SetActive(false);
            Debug.Log($"[PGRDesktop] Homeland: bound {baked.Count} renderers to the original lightmap.");
            return true;
        }

        private static string HomelandPath(string path)
        {
            return string.Join("/", path.Split('/').Select(part =>
            {
                var normalized = NormalizeRendererName(part);
                return NormalizeRendererName(normalized);
            }));
        }

        private static Dictionary<string, Material> BuildHomelandMaterials()
        {
            Directory.CreateDirectory(HomelandMaterialFolder);
            AssetDatabase.Refresh();
            var materials = new Dictionary<string, Material>();
            for (var index = 1; index <= 12; index++)
            {
                var name = $"Uimsp_{index:00}";
                var glass = index == 6;
                var material = HomelandMaterial(name, glass ? "PGRDesktop/Homeland/Glass" : "PGRDesktop/Environment");
                var mask = HomelandTexture(name + "PBR", false);
                material.SetTexture("_MainTex", HomelandTexture(name + "C"));
                if (glass)
                {
                    material.SetTexture("_SurfaceMask", mask);
                }
                else
                {
                    ContentImport.ReimportPackedNormalMapIfNeeded(HomelandFolder + "/" + name + "N.png");
                    material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(HomelandFolder + "/" + name + "N.png"));
                    material.SetTexture("_SurfaceMask", mask);
                    material.SetFloat("_UseSurfaceMask", 1f);
                    material.SetFloat("_BumpScale", index == 1 ? 0f : 1f);
                    material.SetFloat("_DecodeRgbmLightmap", 1f);
                    material.SetFloat("_LightMapIntensity", index == 1 ? 1.10f : 0.81f);
                    material.SetFloat("_Ambient", 0.035f);
                    material.SetFloat("_Specular", 0.055f);
                    if (index == 9 || index == 10)
                    {
                        material.SetFloat("_Cutoff", 0.5f);
                        material.SetFloat("_Cull", index == 9 ? (float)CullMode.Off : (float)CullMode.Back);
                        material.renderQueue = (int)RenderQueue.AlphaTest;
                    }

                    if (index == 4 || index == 7)
                    {
                        material.SetTexture("_EmissionMap", mask);
                        material.SetFloat("_EmissionMaskAlpha", 1f);
                        material.SetColor("_EmissionColor", new Color(0.48f, 0.6f, 0.73f));
                    }
                }

                EditorUtility.SetDirty(material);
                materials.Add(name, material);
            }

            var moon = HomelandMaterial("Uimsp_13", "PGRDesktop/Homeland/Glass");
            moon.SetTexture("_MainTex", HomelandTexture("Uimsp_13C"));
            moon.SetColor("_Tint", new Color(0.79f, 0.79f, 0.80f));
            moon.SetFloat("_UseTextureAlpha", 1f);
            EditorUtility.SetDirty(moon);
            materials.Add("Uimsp_13", moon);

            var earth = HomelandMaterial("Temp_Earth_02", "PGRDesktop/Homeland/Earth");
            earth.SetTexture("_MainTex", HomelandTexture("S02801_24A2"));
            earth.SetTexture("_CloudMap", HomelandTexture("S02801_24A1", false));
            earth.SetTexture("_Ramp", HomelandTexture("S02801_24C1"));
            ContentImport.ReimportPackedNormalMapIfNeeded(HomelandFolder + "/S02801_24N.png");
            earth.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(HomelandFolder + "/S02801_24N.png"));
            EditorUtility.SetDirty(earth);
            materials.Add("Temp_Earth_02", earth);
            var atmosphere = HomelandMaterial("Temp_Earth03", "PGRDesktop/Homeland/Atmosphere");
            atmosphere.SetColor("_AtmosphereColor", new Color(0.60f, 0.76466f, 1f));
            EditorUtility.SetDirty(atmosphere);
            materials.Add("Temp_Earth03", atmosphere);
            return materials;
        }

        private static Texture2D HomelandTexture(string name, bool srgb = true)
        {
            var path = HomelandFolder + "/" + name + ".png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                throw new FileNotFoundException("Missing Homeland texture.", path);
            }

            if (importer.sRGBTexture != srgb || importer.anisoLevel < 4)
            {
                importer.sRGBTexture = srgb;
                importer.anisoLevel = 4;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material HomelandMaterial(string name, string shaderName)
        {
            var path = HomelandMaterialFolder + "/" + name + ".mat";
            var shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException("Missing shader " + shaderName);
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }
            return material;
        }

        [Serializable]
        private sealed class HomelandDefinition
        {
            public HomelandRenderer[] renderers;
        }

        [Serializable]
        private sealed class HomelandRenderer
        {
            public string path;
            public string[] materials;
            public bool activeSelf;
            public bool rendererEnabled;
            public HomelandBake bake;
            public bool HasLightmap => bake != null && bake.lightmapOffsetScale.x > 0f;
        }

        [Serializable]
        private sealed class HomelandBake
        {
            public int lightmapIndex;
            public Vector4 lightmapOffsetScale;
        }
    }
}
