using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Editor
{
    public static class ContentDiagnostics
    {
        [MenuItem("PGR Desktop/Diagnostics/Write Content Report")]
        public static void WriteReport()
        {
            var report = new StringBuilder();
            ReportModel("character", ContentImport.CharacterFbx, report);
            ReportModel("hangar", ContentImport.SceneFbx, report);
            ReportTextures(ContentImport.CharacterFolder, report);
            ReportTextures(ContentImport.SceneFolder + "/Lightmaps", report);

            var output = "artifacts/verify/content-diagnostics.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, report.ToString());
            Debug.Log("[PGRDesktop] content diagnostics written to " + output);
        }

        [MenuItem("PGR Desktop/Diagnostics/Disable Character Outline")]
        public static void DisableCharacterOutline()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Home.unity");
            var character = GameObject.Find("Stage/Character");
            if (character == null)
            {
                Debug.LogWarning("[PGRDesktop] character not found.");
                return;
            }

            foreach (var renderer in character.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var material in renderer.sharedMaterials)
                {
                    if (material != null && material.HasProperty("_OutlineWidth"))
                    {
                        material.SetFloat("_OutlineWidth", 0f);
                        EditorUtility.SetDirty(material);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("PGR Desktop/Diagnostics/Use Unlit Character Materials")]
        public static void UseUnlitCharacterMaterials()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Home.unity");
            var character = GameObject.Find("Stage/Character");
            if (character == null)
            {
                Debug.LogWarning("[PGRDesktop] character not found.");
                return;
            }

            foreach (var renderer in character.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.IndexOf("Eye", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    renderer.name.IndexOf("Cheek", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    renderer.gameObject.SetActive(false);
                    continue;
                }

                foreach (var material in renderer.sharedMaterials)
                {
                    if (material != null)
                    {
                        material.shader = Shader.Find("Unlit/Texture");
                        EditorUtility.SetDirty(material);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("PGR Desktop/Diagnostics/Disable Stage Post Processing")]
        public static void DisableStagePostProcessing()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Home.unity");
            var camera = Camera.main;
            if (camera == null)
            {
                Debug.LogWarning("[PGRDesktop] main camera not found.");
                return;
            }

            var ppv2 = camera.GetComponent<UnityEngine.Rendering.PostProcessing.PostProcessLayer>();
            if (ppv2 != null)
            {
                ppv2.enabled = false;
            }

            var legacy = camera.GetComponent<App.StagePostFx>();
            if (legacy != null)
            {
                legacy.enabled = false;
            }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("PGR Desktop/Diagnostics/Report Lobby Framing")]
        public static void ReportLobbyFraming()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Home.unity");
            var controller = GameObject.Find("Stage")?.GetComponent<Scenes.HomeStageController>();
            if (controller == null)
            {
                Debug.LogWarning("[PGRDesktop] stage controller not found.");
                return;
            }

            Debug.Log($"[PGRDesktop] lobby character: root={Scenes.HomeStageController.CharacterPosition:F4}, " +
                      $"near camera={Scenes.HomeStageController.NearPosition:F4}");
            foreach (var binding in controller.Scenes)
            {
                Debug.Log($"[PGRDesktop] lobby environment {binding.Id}: far camera={binding.CameraPosition:F4}, " +
                          $"rotation={binding.CameraEuler:F4}, field of view={binding.CameraFieldOfView:F4}");
            }
        }

        private static void ReportModel(string label, string path, StringBuilder report)
        {
            report.AppendLine("=== " + label + ": " + path);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null)
            {
                report.AppendLine("missing");
                return;
            }

            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                var mesh = renderer is SkinnedMeshRenderer skinned
                    ? skinned.sharedMesh
                    : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null)
                {
                    report.AppendLine(renderer.name + ": no mesh");
                    continue;
                }

                report.AppendLine(
                    $"{renderer.name}: mesh={mesh.name} vertices={mesh.vertexCount} " +
                    $"uv0={mesh.uv.Length} uv1={mesh.uv2.Length} colors={mesh.colors.Length} " +
                    $"normals={mesh.normals.Length} tangents={mesh.tangents.Length} " +
                    $"materials=[{string.Join(",", renderer.sharedMaterials.Select(m => m == null ? "<null>" : m.name))}]");
            }
        }

        private static void ReportTextures(string folder, StringBuilder report)
        {
            report.AppendLine("=== textures: " + folder);
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter importer)
                {
                    report.AppendLine(
                        $"{Path.GetFileName(path)}: type={importer.textureType} sRGB={importer.sRGBTexture} " +
                        $"alphaTransparency={importer.alphaIsTransparency} compression={importer.textureCompression}");
                }
            }
        }
    }
}
