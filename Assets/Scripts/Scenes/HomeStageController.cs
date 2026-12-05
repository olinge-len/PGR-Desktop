using System;
using System.Collections.Generic;
using PGRDesktop.App;
using UnityEngine;

namespace PGRDesktop.Scenes
{
    /// <summary>Runtime description of one switchable home environment.</summary>
    [Serializable]
    public sealed class HomeSceneBinding
    {
        public string Id;
        public string DisplayName;
        public GameObject Root;
        public Vector3 CameraPosition;
        public Vector3 CameraEuler;
        public float CameraFieldOfView = 45f;
        public bool UseSkybox = true;
        public Material SkyboxMaterial;
        public Color SolidBackgroundColor = new Color(0.04f, 0.05f, 0.07f);
        public float WideBloomIntensity;
        public LobbyCharacterLighting CharacterLighting;
        public Color AmbientColor = new Color(0.34f, 0.35f, 0.38f);
    }

    /// <summary>
    /// Owns the switchable home environments: only one environment root is active at a time and the
    /// background has its own camera and lighting. The character uses the shared UiMain framing.
    /// </summary>
    public sealed class HomeStageController : MonoBehaviour
    {
        public List<HomeSceneBinding> Scenes = new List<HomeSceneBinding>();

        public string CurrentSceneId { get; private set; }

        public event Action<string> SceneChanged;

        public IReadOnlyList<HomeSceneBinding> AllScenes => Scenes;

        public const int CharacterLayer = 8;
        public static readonly Vector3 CharacterPosition = new Vector3(-3.1f, 0f, 1.42f);
        public static readonly Quaternion CharacterRotation = new Quaternion(0f, -0.065350935f, 0f, 0.9978624f);
        public static readonly Vector3 NearPosition = new Vector3(-3.654f, 1.062f, 5.708f);
        public static readonly Quaternion HangarCameraRotation = new Quaternion(-0.001076713f, 0.998081267f, 0.018157082f, 0.059186116f);

        public Camera NearCamera { get; private set; }
        public Camera FarCamera { get; private set; }

        private Light keyLight;

        public HomeSceneBinding Get(string id)
        {
            return Scenes.Find(scene => scene.Id == id);
        }

        public bool Show(string id)
        {
            var binding = Get(id);
            if (binding == null || binding.Root == null)
            {
                Debug.LogWarning("[PGRDesktop] unknown home scene: " + id);
                return false;
            }

            foreach (var scene in Scenes)
            {
                if (scene.Root != null)
                {
                    scene.Root.SetActive(scene == binding);
                }
            }

            var camera = Camera.main;
            if (camera != null)
            {
                camera.transform.position = binding.CameraPosition;
                camera.transform.rotation = Quaternion.Euler(binding.CameraEuler);
                camera.fieldOfView = binding.CameraFieldOfView;
                if (Application.isPlaying)
                {
                    ConfigureCameras(camera, binding);
                }
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = binding.AmbientColor;

            if (binding.UseSkybox && binding.SkyboxMaterial != null)
            {
                RenderSettings.skybox = binding.SkyboxMaterial;
                if (camera != null)
                {
                    camera.clearFlags = CameraClearFlags.Skybox;
                }
            }
            else
            {
                RenderSettings.skybox = null;
                if (camera != null)
                {
                    camera.clearFlags = CameraClearFlags.SolidColor;
                    camera.backgroundColor = binding.SolidBackgroundColor;
                }
            }

            var lightmapSet = binding.Root.GetComponent<SceneLightmapSet>();
            if (lightmapSet != null)
            {
                lightmapSet.Apply();
            }

            var character = GameObject.Find("Stage/Character")?.transform;
            if (character != null)
            {
                character.SetPositionAndRotation(CharacterPosition, CharacterRotation);
                SetCharacterLayer(character);
            }

            if (Application.isPlaying)
            {
                (binding.CharacterLighting ?? LobbyCharacterLighting.Hangar).Apply(keyLight, character, NearCamera);
                var postFx = camera != null ? camera.GetComponent<StagePostFx>() : null;
                if (postFx != null)
                {
                    postFx.PreserveCharacterHighlights = character != null &&
                        (character.TryGetComponent<Characters.ShimmerLobbyEffects>(out _) ||
                         character.TryGetComponent<Characters.LobbyPerformance>(out _));
                    postFx.WideBloomIntensity = binding.WideBloomIntensity;
                }
            }

            CurrentSceneId = id;
            SceneChanged?.Invoke(id);
            return true;
        }

        private void ConfigureCameras(Camera far, HomeSceneBinding binding)
        {
            FarCamera = far;
            FarCamera.cullingMask &= ~(1 << CharacterLayer);
            if (NearCamera == null)
            {
                var node = new GameObject("Lobby Character Camera");
                node.transform.SetParent(transform, false);
                NearCamera = node.AddComponent<Camera>();
                NearCamera.enabled = false;
                NearCamera.clearFlags = CameraClearFlags.Depth;
                NearCamera.cullingMask = 1 << CharacterLayer;
                NearCamera.nearClipPlane = 0.3f;
                NearCamera.farClipPlane = 100f;
                NearCamera.fieldOfView = 20f;
                NearCamera.allowMSAA = true;
                NearCamera.renderingPath = RenderingPath.Forward;
                NearCamera.useOcclusionCulling = false;
                NearCamera.depthTextureMode = DepthTextureMode.Depth;
                keyLight = GameObject.Find("Directional Light-Day")?.GetComponent<Light>();
            }
            NearCamera.transform.SetPositionAndRotation(NearPosition, HangarCameraRotation);

            var postFx = far.GetComponent<StagePostFx>() ?? far.gameObject.AddComponent<StagePostFx>();
            postFx.CharacterCamera = NearCamera;
        }

        internal static void SetCharacterLayer(Transform root)
        {
            root.gameObject.layer = CharacterLayer;
            foreach (Transform child in root)
            {
                SetCharacterLayer(child);
            }
        }

        private void Start()
        {
            if (string.IsNullOrEmpty(CurrentSceneId) && Scenes.Count > 0)
            {
                Show(Scenes[0].Id);
            }
        }
    }
}
