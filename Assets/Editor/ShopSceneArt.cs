using System;
using System.IO;
using PGRDesktop.App;
using PGRDesktop.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace PGRDesktop.Editor
{
    internal static class ShopSceneArt
    {
        private const string HomeScene = "Assets/Scenes/Home.unity";
        private const string Output = "Assets/Content/Private/Shop/Resources/Shop/HomelandWide.jpg";

        [MenuItem("PGR Desktop/Capture Homeland Shop Art")]
        public static void CaptureHomeland()
        {
            if (SceneManager.GetSceneByPath(HomeScene).isLoaded)
                throw new InvalidOperationException("Close the Home scene before capturing shop art.");

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene(HomeScene, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var stage = FindInScene<HomeStageController>(scene);
                var camera = FindInScene<Camera>(scene);
                var location = stage.Get("homeland");
                if (location?.Root == null)
                    throw new InvalidOperationException("Build the Homeland environment before capturing its shop art.");

                foreach (var binding in stage.AllScenes)
                    binding.Root.SetActive(binding == location);
                camera.transform.SetPositionAndRotation(location.CameraPosition, Quaternion.Euler(location.CameraEuler));
                camera.fieldOfView = location.CameraFieldOfView;
                camera.cullingMask &= ~(1 << HomeStageController.CharacterLayer);
                camera.clearFlags = location.UseSkybox ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                camera.backgroundColor = location.SolidBackgroundColor;
                // The editor scene contains a stand-in that the runtime normally replaces.
                stage.transform.Find("Character")?.gameObject.SetActive(false);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = location.AmbientColor;
                RenderSettings.skybox = location.SkyboxMaterial;
                location.Root.GetComponent<SceneLightmapSet>()?.Apply();

                var texture = ScreenshotCapture.CaptureStage(camera, 1440, 810);
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Output));
                    File.WriteAllBytes(Output, texture.EncodeToJPG(93));
                }
                finally
                {
                    Object.DestroyImmediate(texture);
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
                if (previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
            }
            AssetDatabase.ImportAsset(Output);
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var component = root.GetComponentInChildren<T>(true);
                if (component != null)
                    return component;
            }
            throw new InvalidOperationException("Home scene is missing " + typeof(T).Name);
        }
    }
}
