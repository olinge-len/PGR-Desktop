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
        public float CameraFarClipPlane;
        public float CameraNearClipPlane;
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
        public event Action WeddingPresetChanged;

        public IReadOnlyList<HomeSceneBinding> AllScenes => Scenes;

        public const int CharacterLayer = 8;
        public static readonly Vector3 CharacterPosition = new Vector3(-3.1f, 0f, 1.42f);
        public static readonly Quaternion CharacterRotation = new Quaternion(0f, -0.065350935f, 0f, 0.9978624f);
        public static readonly Vector3 NearPosition = new Vector3(-3.654f, 1.062f, 5.708f);
        public static readonly Quaternion HangarCameraRotation = new Quaternion(-0.001076713f, 0.998081267f, 0.018157082f, 0.059186116f);

        public Camera NearCamera { get; private set; }
        public Camera FarCamera { get; private set; }

        private Light keyLight;
        private float defaultFarClip;
        private float defaultNearClip;
        private DepthTextureMode defaultFarDepth;
        private WeddingEnvironment activeWedding;
        public bool? WeddingNightOverride { get; private set; }
        private float nextWeddingClockCheck;
        internal Func<DateTime> LocalClock { get; set; } = () => DateTime.Now;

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
                if (defaultFarClip <= 0f)
                {
                    defaultFarClip = camera.farClipPlane;
                    defaultNearClip = camera.nearClipPlane;
                    defaultFarDepth = camera.depthTextureMode;
                }
                camera.transform.position = binding.CameraPosition;
                camera.transform.rotation = Quaternion.Euler(binding.CameraEuler);
                camera.fieldOfView = binding.CameraFieldOfView;
                camera.nearClipPlane = binding.CameraNearClipPlane > 0f ? binding.CameraNearClipPlane : defaultNearClip;
                camera.farClipPlane = binding.CameraFarClipPlane > 0f ? binding.CameraFarClipPlane : defaultFarClip;
                camera.depthTextureMode = binding.Root.TryGetComponent<WeddingEnvironment>(out _)
                    ? defaultFarDepth | DepthTextureMode.Depth : defaultFarDepth;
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

            var wedding = binding.Root.GetComponent<WeddingEnvironment>();
            if (wedding != null)
            {
                if (Application.isPlaying)
                    wedding.SetNight(WeddingNightOverride ?? WeddingEnvironment.IsNight(LocalClock()));
                wedding.Apply();
            }
            else
            {
                binding.Root.GetComponent<SceneLightmapSet>()?.Apply();
            }

            var character = FindActiveCharacter();
            if (character != null)
            {
                character.SetPositionAndRotation(CharacterPosition, CharacterRotation);
                SetCharacterLayer(character);
            }

            if (Application.isPlaying)
            {
                (wedding?.CurrentLighting ?? binding.CharacterLighting ?? LobbyCharacterLighting.Hangar)
                    .Apply(keyLight, character, NearCamera, id, wedding != null && wedding.CurrentPreset == 1);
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
            activeWedding = wedding;
            nextWeddingClockCheck = Time.unscaledTime + 1f;
            SceneChanged?.Invoke(id);
            return true;
        }

        private void LateUpdate()
        {
            if (activeWedding == null)
                return;
            if (Time.unscaledTime >= nextWeddingClockCheck)
            {
                nextWeddingClockCheck = Time.unscaledTime + 1f;
                RefreshWeddingClock();
            }
            if (keyLight != null && NearCamera != null && !activeWedding.CurrentLighting.FixedDirection)
                keyLight.transform.rotation = Quaternion.Euler(activeWedding.CurrentLighting.Pitch, NearCamera.transform.eulerAngles.y, 0f);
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
                NearCamera.fieldOfView = 20f;
                NearCamera.allowMSAA = true;
                NearCamera.renderingPath = RenderingPath.Forward;
                NearCamera.useOcclusionCulling = false;
                NearCamera.depthTextureMode = DepthTextureMode.Depth;
                // The environment has an identically named daytime sun. Only the
                // separate, top-level character light should receive the GI preset.
                foreach (var root in gameObject.scene.GetRootGameObjects())
                    if (root.TryGetComponent<Light>(out var light) && light.type == LightType.Directional &&
                        light.cullingMask == 1 << CharacterLayer)
                    {
                        keyLight = light;
                        break;
                    }
            }
            NearCamera.transform.SetPositionAndRotation(NearPosition, HangarCameraRotation);
            NearCamera.fieldOfView = 20f;
            // Scene switches replace both lenses before cancelling the old presentation.
            NearCamera.nearClipPlane = 0.3f;
            NearCamera.farClipPlane = 100f;

            var postFx = far.GetComponent<StagePostFx>() ?? far.gameObject.AddComponent<StagePostFx>();
            postFx.CharacterCamera = NearCamera;
        }

        public void SetWeddingTimeOverride(bool? night)
        {
            if (WeddingNightOverride == night)
                return;
            WeddingNightOverride = night;
            if (!RefreshWeddingClock())
                WeddingPresetChanged?.Invoke();
        }

        internal bool RefreshWeddingClock()
        {
            if (activeWedding == null || !activeWedding.SetNight(WeddingNightOverride ?? WeddingEnvironment.IsNight(LocalClock())))
                return false;
            activeWedding.Apply();
            activeWedding.CurrentLighting.Apply(keyLight, FindActiveCharacter(), NearCamera,
                CurrentSceneId, activeWedding.CurrentPreset == 1);
            WeddingPresetChanged?.Invoke();
            return true;
        }

        private Transform FindActiveCharacter()
        {
            // A skin swap disables the old Character immediately but Destroy
            // removes it only at the end of the frame. Do not relight that
            // same-name sibling instead of the newly visible character.
            foreach (Transform child in transform)
                if (child.name == "Character" && child.gameObject.activeInHierarchy)
                    return child;
            return null;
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
