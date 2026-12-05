using System.IO;
using PGRDesktop.Home;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PGRDesktop.Editor
{
    /// <summary>
    /// Creates and configures the Unity project state that the plan expects (Home scene,
    /// player settings, build settings). Safe to run repeatedly from the command line:
    ///   -executeMethod PGRDesktop.Editor.ProjectBootstrap.Bootstrap -quit
    /// </summary>
    public static class ProjectBootstrap
    {
        public const string HomeScenePath = "Assets/Scenes/Home.unity";

        private const string ProductName = "PGR Desktop Community";
        private const string CompanyName = "olinge";
        private const string ApplicationIdentifier = "com.olinge.pgrdesktop.community";

        [MenuItem("PGR Desktop/1. Bootstrap Project")]
        public static void Bootstrap()
        {
            EnsureFolders();
            EnsureCharacterLayer();
            ConfigurePlayerSettings();
            EnsureHomeScene();
            EnsurePlaceholderPrefabs();
            PrivateUiAssets.Configure();
            ComposePrivateStageIfAvailable();
            RegisterBuildScenes();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PGRDesktop] Bootstrap completed. Scene: " + HomeScenePath);
        }

        private static void EnsurePlaceholderPrefabs()
        {
            CreatePlaceholderPrefab("Assets/Content/Placeholders/HomeBackground.prefab", "HomeBackgroundPlaceholder", new Color(0.05f, 0.07f, 0.09f, 1f), false);
            CreatePlaceholderPrefab("Assets/Content/Placeholders/CharacterPlaceholder.prefab", "CharacterPlaceholder", new Color(0.62f, 0.67f, 0.74f, 0.85f), true);
        }

        private static void CreatePlaceholderPrefab(string path, string name, Color color, bool characterHitArea)
        {
            if (File.Exists(path))
            {
                return;
            }

            var root = new GameObject(name, typeof(RectTransform));
            try
            {
                var image = root.AddComponent<UnityEngine.UI.Image>();
                image.color = color;
                image.raycastTarget = characterHitArea;

                if (characterHitArea)
                {
                    root.AddComponent<CharacterHitArea>();

                    var labelObject = new GameObject("Label", typeof(RectTransform));
                    var labelRect = (RectTransform)labelObject.transform;
                    labelRect.SetParent(root.transform, false);
                    labelRect.anchorMin = Vector2.zero;
                    labelRect.anchorMax = Vector2.one;
                    labelRect.offsetMin = new Vector2(8f, 8f);
                    labelRect.offsetMax = new Vector2(-8f, -8f);

                    var text = labelObject.AddComponent<UnityEngine.UI.Text>();
                    text.text = "占位角色 PLACEHOLDER";
                    text.alignment = TextAnchor.LowerCenter;
                    text.color = Color.white;
                    text.raycastTarget = false;
                }

                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[PGRDesktop] created placeholder prefab: " + path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void ComposePrivateStageIfAvailable()
        {
            if (!File.Exists(ContentImport.CharacterFbx) || !File.Exists(ContentImport.SceneFbx))
            {
                Debug.Log("[PGRDesktop] private content not present; home stage stays in placeholder mode.");
                return;
            }

            ContentImport.ImportAndProbe();
            ContentBuilder.BuildAll();
        }
        private static void EnsureCharacterLayer()
        {
            const int characterLayer = 8;
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0)
            {
                return;
            }

            var serialized = new SerializedObject(assets[0]);
            var layers = serialized.FindProperty("layers");
            if (layers == null || layers.arraySize <= characterLayer)
            {
                return;
            }

            var entry = layers.GetArrayElementAtIndex(characterLayer);
            if (entry.stringValue != "Character")
            {
                entry.stringValue = "Character";
                serialized.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
            }
        }
        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            {
                AssetDatabase.CreateFolder("Assets", "Scenes");
            }

            if (!AssetDatabase.IsValidFolder("Assets/Content"))
            {
                AssetDatabase.CreateFolder("Assets", "Content");
            }

            if (!AssetDatabase.IsValidFolder("Assets/Content/Placeholders"))
            {
                AssetDatabase.CreateFolder("Assets/Content", "Placeholders");
            }
        }

        private static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Standalone, ApplicationIdentifier);
            PlayerSettings.SetScriptingBackend(BuildTargetGroup.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.colorSpace = ColorSpace.Linear;

            PlayerSettings.defaultScreenWidth = AppShellReferenceWidth;
            PlayerSettings.defaultScreenHeight = AppShellReferenceHeight;
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.usePlayerLog = true;
            PlayerSettings.captureSingleScreen = false;
            PlayerSettings.SetApiCompatibilityLevel(BuildTargetGroup.Standalone, ApiCompatibilityLevel.NET_Standard_2_0);

            QualitySettings.vSyncCount = 1;
            QualitySettings.antiAliasing = 2;
            QualitySettings.shadowDistance = 60f;

            GraphicsDeviceType[] apis = { GraphicsDeviceType.Direct3D11 };
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, apis);
        }

        private static int AppShellReferenceWidth => 1920;

        private static int AppShellReferenceHeight => 1080;

        private static void EnsureHomeScene()
        {
            if (File.Exists(HomeScenePath))
            {
                var existing = SceneManager.GetSceneByPath(HomeScenePath);
                var scene = existing.IsValid() ? existing : EditorSceneManager.OpenScene(HomeScenePath, OpenSceneMode.Single);
                EnsureSceneContents(scene);
                EditorSceneManager.SaveScene(scene, HomeScenePath);
                return;
            }

            var newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EnsureSceneContents(newScene);
            EditorSceneManager.SaveScene(newScene, HomeScenePath);
        }

        private static void EnsureSceneContents(Scene scene)
        {
            if (!TryFindRoot(scene, "App", out _))
            {
                var app = new GameObject("App");
                app.AddComponent<App.AppShell>();
            }
            else
            {
                var app = GameObject.Find("App");
                if (app != null && app.GetComponent<App.AppShell>() == null)
                {
                    app.AddComponent<App.AppShell>();
                }

                if (app != null && app.GetComponent<HomeUIController>() == null)
                {
                    app.AddComponent<HomeUIController>();
                }
            }

            var appObject = GameObject.Find("App");
            Debug.Log($"[PGRDesktop] scene App components: shell={(appObject != null && appObject.GetComponent<App.AppShell>() != null)} ui={(appObject != null && appObject.GetComponent<HomeUIController>() != null)}");

            if (!TryFindRoot(scene, "Main Camera", out _))
            {
                var cameraObject = new GameObject("Main Camera");
                cameraObject.tag = "MainCamera";
                var camera = cameraObject.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.055f, 0.07f, 0.09f, 1f);
                camera.fieldOfView = 45f;
                camera.nearClipPlane = 0.3f;
                camera.farClipPlane = 1700f;
                cameraObject.transform.position = new Vector3(0f, 1.2f, -4f);
                cameraObject.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
                cameraObject.AddComponent<AudioListener>();
            }
        }

        private static bool TryFindRoot(Scene scene, string name, out GameObject result)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                {
                    result = root;
                    return true;
                }
            }

            result = null;
            return false;
        }

        private static void RegisterBuildScenes()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(HomeScenePath, true)
            };
        }
    }
}
