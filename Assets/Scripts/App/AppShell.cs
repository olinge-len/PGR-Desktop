using System;
using System.Collections;
using System.IO;
using System.Linq;
using PGRDesktop.Shortcuts;
using UnityEngine;
using UnityEngine.EventSystems;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace PGRDesktop.App
{
    /// <summary>
    /// Application shell: owns the single instance, full screen state, minimize and quit.
    /// Settings are applied by Task 4; until then the app starts full screen at 1920x1080,
    /// except when started with <c>-pgrWindowed</c> (verification / debugging aid).
    /// </summary>
    public sealed class AppShell : MonoBehaviour
    {
        /// <summary>Default window size used when the app starts.</summary>
        public const int ReferenceWidth = 1920;

        /// <summary>Default window height used when the app starts.</summary>
        public const int ReferenceHeight = 1080;

        /// <summary>Command line flag that starts the app in windowed mode instead of full screen.</summary>
        public const string WindowedCommandLineFlag = "-pgrWindowed";

        /// <summary>Command line flag that captures the player framebuffer to a PNG and exits (verification aid).</summary>
        public const string ScreenshotCommandLineFlag = "-pgrScreenshot";

        private const string InstanceMutexName = @"Local\PGRDesktop.SingleInstance";

        private static AppShell s_instance;

        private SingleInstanceGuard instanceGuard;
        private bool isFullScreen = true;
        private bool initialized;
        private bool quitRequested;

        public static AppShell Instance => s_instance;

        /// <summary>True when the window is in full screen mode.</summary>
        public bool IsFullScreen => isFullScreen;

        internal bool OwnsDesktopSession => instanceGuard?.IsOwner == true;

        /// <summary>
        /// Window controller seam. Production code uses the platform default; tests replace it.
        /// </summary>
        public IWindowController WindowController { get; set; }

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }

            s_instance = this;

            if (!Application.isEditor)
            {
                instanceGuard = new SingleInstanceGuard(InstanceMutexName);
                if (!instanceGuard.IsOwner)
                {
                    // A second copy must exit quietly instead of running twice.
                    Application.Quit();
                    enabled = false;
                    return;
                }

                if (!Application.isBatchMode)
                {
                    Application.wantsToQuit += CanQuit;
                }
            }

            WindowController = WindowsWindowController.Create();
            Initialize();
        }

        private void Initialize()
        {
            initialized = true;
            Application.runInBackground = true;

            var windowedArgument = GetArgumentValue(WindowedCommandLineFlag);
            if (windowedArgument != null)
            {
                var size = ParseWindowSize(windowedArgument);
                ApplyWindowSize(size.x, size.y);
                SetFullScreen(false);
            }
            else
            {
                Screen.SetResolution(
                    Display.main.systemWidth,
                    Display.main.systemHeight,
                    FullScreenMode.FullScreenWindow);
                SetFullScreen(true);
            }

            if (GetComponent<FocusPowerController>() == null)
            {
                gameObject.AddComponent<FocusPowerController>();
            }

            if (GetArgumentValue("-pgrWireframe") != null)
            {
                GL.wireframe = true;
            }

            ApplySavedUserSettings();

            var screenshotPath = GetArgumentValue(ScreenshotCommandLineFlag);
            if (!string.IsNullOrEmpty(screenshotPath))
            {
                StartCoroutine(CaptureScreenshotAndQuit(screenshotPath));
            }
        }

        private static IEnumerator ApplyCalibration(string calib)
        {
            yield return new WaitForSecondsRealtime(0.6f);
            var parts = calib.Replace('_', ',').Split(',');
            if (parts.Length < 6)
            {
                Debug.LogWarning("[PGRDesktop] calib needs 6 values: " + calib);
                yield break;
            }

            StagePostFx postFx = null;
            for (var attempt = 0; attempt < 20 && postFx == null; attempt++)
            {
                postFx = FindObjectOfType<StagePostFx>();
                if (postFx == null)
                {
                    yield return new WaitForSecondsRealtime(0.25f);
                }
            }

            if (postFx == null)
            {
                Debug.LogWarning("[PGRDesktop] calib: StagePostFx missing");
                yield break;
            }

            postFx.Configure(
                float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(parts[3], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(parts[4], System.Globalization.CultureInfo.InvariantCulture),
                float.Parse(parts[5], System.Globalization.CultureInfo.InvariantCulture));
            Debug.Log("[PGRDesktop] calib applied: " + calib);
        }

        private static string StageDiagnostics()
        {
            var stageController = FindObjectOfType<Scenes.HomeStageController>();
            var character = GameObject.Find("Stage/Character");
            var hangar = GameObject.Find("Stage/Hangar");
            var builder = new System.Text.StringBuilder();
            AppendCamera("camera", Camera.main);
            AppendCamera("characterCamera", stageController?.NearCamera);

            void AppendCamera(string name, Camera camera)
            {
                builder.Append(",\"").Append(name).Append("\":{");
                builder.Append(camera != null
                    ? FormattableString.Invariant($"\"pos\":\"{camera.transform.position:F4}\",\"rot\":\"{camera.transform.eulerAngles:F4}\",\"fov\":{camera.fieldOfView},\"near\":{camera.nearClipPlane}")
                    : "\"missing\":true");
                builder.Append("}");
            }

            builder.Append(",\"character\":{");
            if (character == null)
            {
                builder.Append("\"missing\":true");
            }
            else
            {
                var renderers = character.GetComponentsInChildren<Renderer>();
                var bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(character.transform.position, Vector3.zero);
                for (var i = 1; i < renderers.Length; i++)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }
                var animator = character.GetComponent<Animator>();
                var state = animator != null && animator.isActiveAndEnabled ? animator.GetCurrentAnimatorStateInfo(0) : default(AnimatorStateInfo);
                builder.Append(string.Format(
                    "\"pos\":\"{0}\",\"active\":{1},\"renderers\":{2},\"boundsCenter\":\"{3}\",\"boundsSize\":\"{4}\",\"animator\":{5},\"stateHash\":{6},\"normalizedTime\":{7}",
                    character.transform.position,
                    character.activeInHierarchy ? "true" : "false",
                    renderers.Length,
                    bounds.center,
                    bounds.size,
                    animator != null ? "true" : "false",
                    state.shortNameHash,
                    state.normalizedTime));
                if (stageController?.NearCamera != null)
                {
                    var near = stageController.NearCamera;
                    builder.Append(",\"landmarks\":{");
                    var bones = character.GetComponentsInChildren<Transform>();
                    var separator = "";
                    foreach (var bone in bones)
                    {
                        if (bone.name != "Bip001Head" && bone.name != "Bip001Neck" && bone.name != "Bip001")
                        {
                            continue;
                        }

                        var point = near.WorldToViewportPoint(bone.position);
                        builder.Append(FormattableString.Invariant(
                            $"{separator}\"{bone.name}\":[{point.x:F6},{1f - point.y:F6},{point.z:F6}]"));
                        separator = ",";
                    }
                    builder.Append("}");
                }

            }

            builder.Append("}");
            var interaction = GameObject.Find("Stage/Character");
            var interactionDriver = interaction != null ? interaction.GetComponent<Characters.CharacterInteractionDriver>() : null;
            var uiControllerSelection = FindObjectOfType<Home.HomeUIController>()?.CharacterSelection;
            builder.Append(",\"scene\":");
            if (stageController != null)
            {
                var activeScenes = new System.Text.StringBuilder();
                foreach (var scene in stageController.AllScenes)
                {
                    if (scene.Root != null && scene.Root.activeInHierarchy)
                    {
                        if (activeScenes.Length > 0)
                        {
                            activeScenes.Append(",");
                        }

                        activeScenes.Append("\"" + scene.Id + "\"");
                    }
                }

                builder.Append("{\"current\":\"");
                builder.Append(stageController.CurrentSceneId);
                builder.Append("\",\"active\":[");
                builder.Append(activeScenes);
                builder.Append("]");
                if (stageController.Get(stageController.CurrentSceneId)?.Root?.GetComponent<Scenes.WeddingEnvironment>()
                    is Scenes.WeddingEnvironment wedding)
                    builder.Append(",\"weddingPreset\":" + wedding.CurrentPreset);
                builder.Append("}");
            }
            else
            {
                builder.Append("null");
            }

            builder.Append(",\"interaction\":");
            if (interactionDriver != null)
            {
                var stateInfo = interactionDriver.Animator != null ? interactionDriver.Animator.GetCurrentAnimatorStateInfo(0) : default;
                builder.Append("{\"state\":\"");
                builder.Append(interactionDriver.Controller.State);
                builder.Append("\",\"animatorStateHash\":");
                builder.Append(stateInfo.fullPathHash);
                builder.Append(",\"normalizedTime\":");
                builder.Append(stateInfo.normalizedTime.ToString(System.Globalization.CultureInfo.InvariantCulture));
                builder.Append("}");
            }
            else
            {
                builder.Append("null");
            }

            if (uiControllerSelection != null)
            {
                builder.Append(",\"selection\":{\"character\":\"");
                builder.Append(uiControllerSelection.CurrentCharacterId);
                builder.Append("\",\"skin\":\"");
                builder.Append(uiControllerSelection.CurrentSkinId);
                builder.Append("\"}");
            }

            builder.Append(",\"rendering\":{\"mode\":\"");
            var usesPrimoToon = character != null && character.GetComponentsInChildren<Renderer>().Any(renderer =>
                renderer.sharedMaterials.Any(material => material != null && material.shader.name == ".festivity/PrimoToon"));
            builder.Append(usesPrimoToon ? "primotoon" : "liltoon");
            builder.Append("\",\"shaders\":[");
            if (character != null)
            {
                var firstShader = true;
                foreach (var renderer in character.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (var material in renderer.sharedMaterials)
                    {
                        if (material == null)
                        {
                            continue;
                        }

                        if (!firstShader)
                        {
                            builder.Append(",");
                        }

                        firstShader = false;
                        builder.Append("\"");
                        builder.Append(material.shader.name);
                        builder.Append("\"");
                    }
                }
            }

            builder.Append("],\"renderers\":[");
            if (character != null)
            {
                var firstRenderer = true;
                foreach (var renderer in character.GetComponentsInChildren<Renderer>(true))
                {
                    if (!firstRenderer)
                    {
                        builder.Append(",");
                    }

                    firstRenderer = false;
                    builder.Append("{\"name\":\"");
                    builder.Append(renderer.name);
                    builder.Append("\",\"materials\":[");
                    var firstMaterial = true;
                    foreach (var material in renderer.sharedMaterials)
                    {
                        if (!firstMaterial)
                        {
                            builder.Append(",");
                        }

                        firstMaterial = false;
                        builder.Append("{\"name\":\"");
                        builder.Append(material != null ? material.name : string.Empty);
                        builder.Append("\",\"shader\":\"");
                        builder.Append(material != null && material.shader != null ? material.shader.name : string.Empty);
                        builder.Append("\"}");
                    }

                    builder.Append("]}");
                }
            }

            builder.Append("]}");
            builder.Append(",\"perf\":{\"avgFps\":");
            builder.Append((Time.frameCount / Mathf.Max(0.001f, Time.realtimeSinceStartup)).ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.Append(",\"memoryMb\":");
            builder.Append((GC.GetTotalMemory(false) / (1024f * 1024f)).ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.Append(",\"uptimeSeconds\":");
            builder.Append(Time.realtimeSinceStartup.ToString(System.Globalization.CultureInfo.InvariantCulture));
            builder.Append("}");
            builder.Append(",\"hangar\":");
            builder.Append(hangar != null ? hangar.GetComponentsInChildren<Renderer>(true).Length.ToString() : "null");
            return builder.ToString();
        }
        private static void ApplySavedUserSettings()
        {
            try
            {
                var store = new Settings.SettingsStore(Path.Combine(Application.persistentDataPath, "settings.json"));
                var settings = store.Load();
                RuntimeSettings.ApplyAudio(settings);
                ApplyDisplaySettings(settings);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] could not apply saved settings: " + exception.Message);
            }
        }

        internal static void ApplyDisplaySettings(Settings.UserSettings settings)
        {
            var pacing = Instance != null ? Instance.GetComponent<FocusPowerController>() : null;
            if (pacing != null && settings != null)
            {
                pacing.Configure(settings.FrameRateLimit, pacing.UnfocusedFrameRate, settings.VerticalSync);
            }

            var request = RuntimeSettings.ResolveScreen(
                settings, StartedWindowed(), Display.main.systemWidth, Display.main.systemHeight);
            if (!Application.isEditor && !request.WindowedOverride)
            {
                if (Instance != null)
                {
                    Instance.isFullScreen = request.FullScreen;
                }
                Screen.SetResolution(request.Width, request.Height,
                    request.FullScreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            }
        }

        public static bool ApplyCharacterShaderMode(string mode)
        {
            var trial = FindObjectOfType<Characters.CharacterShaderTrial>();
            var character = GameObject.Find("Stage/Character");
            if (trial == null || character == null)
            {
                return false;
            }

            var applied = trial.Apply(character, mode);
            if (!applied)
            {
                trial.Apply(character, "liltoon");
            }

            return applied;
        }

        private static void SetBlendShapeForCapture(GameObject character, string argument, string rendererName)
        {
            var value = GetArgumentValue(argument);
            if (character == null || string.IsNullOrEmpty(value) || !int.TryParse(value, out var shape))
            {
                return;
            }

            var weight = 100f;
            var weightArg = GetArgumentValue("-pgrShapeWeight");
            if (!string.IsNullOrEmpty(weightArg))
            {
                float.TryParse(weightArg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out weight);
            }

            var changed = false;
            foreach (var renderer in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.name == rendererName && shape >= 0 && shape < renderer.sharedMesh.blendShapeCount)
                {
                    renderer.SetBlendShapeWeight(shape, Mathf.Clamp(weight, 0f, 100f));
                    changed = true;
                }
            }

            if (changed)
            {
                var animator = character.GetComponent<Animator>();
                if (animator != null)
                {
                    animator.enabled = false;
                }
            }
        }

        public static void FreezeCharacterForCapture(GameObject character) => FreezeCharacterForCapture(character, 0.25f);

        private static void FreezeCharacterForCapture(GameObject character, float normalizedTime)
        {
            if (character == null)
            {
                return;
            }

            var driver = character.GetComponent<Characters.CharacterInteractionDriver>();
            if (driver != null)
            {
                driver.enabled = false;
            }

            var animator = character.GetComponent<Animator>();
            if (animator == null || animator.runtimeAnimatorController == null)
            {
                return;
            }

            animator.speed = 1f;
            animator.Play("Idle", 0, Mathf.Repeat(normalizedTime, 1f));
            animator.Update(0f);
            animator.speed = 0f;
        }

        private IEnumerator CaptureScreenshotAndQuit(string path)
        {
            yield return new WaitForSeconds(1.0f);

            var stageController = FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            var sceneId = GetArgumentValue("-pgrScene");
            if (!string.IsNullOrEmpty(sceneId))
            {
                if (stageController != null)
                {
                    stageController.Show(sceneId);
                    Debug.Log("[PGRDesktop] requested scene: " + sceneId);
                }
            }

            var uiController = FindObjectOfType<Home.HomeUIController>();
            if (GetArgumentValue("-pgrScenePanel") != null)
            {
                if (uiController != null && uiController.SceneButton != null)
                {
                    uiController.SceneButton.onClick.Invoke();
                }
            }

            var pageArg = GetArgumentValue("-pgrPage");
            if (!string.IsNullOrEmpty(pageArg) && uiController != null && Enum.TryParse<Shortcuts.InternalPage>(pageArg, true, out var page))
            {
                uiController.OpenInternalPage(page);
                if (page == Shortcuts.InternalPage.Settings && GetArgumentValue("-pgrFilterPanel") != null)
                    uiController.DesktopSettings.OpenFilterPage();
                if (page == Shortcuts.InternalPage.Shop &&
                    Enum.TryParse<Settings.ShopCategory>(GetArgumentValue("-pgrShopTab"), true, out var tab))
                {
                    uiController.ShowShopCategory(tab);
                }
                Debug.Log("[PGRDesktop] requested page: " + page);
            }

            var interactArg = GetArgumentValue("-pgrInteract");
            if (!string.IsNullOrEmpty(interactArg))
            {
                var stageCharacter = GameObject.Find("Stage/Character");
                var interactionDriver = stageCharacter != null ? stageCharacter.GetComponent<Characters.CharacterInteractionDriver>() : null;
                if (interactionDriver != null)
                {
                    if (string.Equals(interactArg, "click", StringComparison.OrdinalIgnoreCase))
                    {
                        interactionDriver.HandleClick();
                    }
                    else if (string.Equals(interactArg, "repeat", StringComparison.OrdinalIgnoreCase))
                    {
                        interactionDriver.HandleClick();
                        yield return new WaitForSeconds(0.1f);
                        interactionDriver.HandleClick();
                    }
                    else
                    {
                        interactionDriver.Enter();
                    }

                    Debug.Log("[PGRDesktop] requested interaction: " + interactArg +
                              " state=" + interactionDriver.Controller.State +
                              " rule=" + (interactionDriver.Controller.CurrentRule != null ? interactionDriver.Controller.CurrentRule.AnimatorTrigger : "none"));
                }
            }

            var calib = GetArgumentValue("-pgrCalib");
            if (!string.IsNullOrEmpty(calib))
            {
                Debug.Log("[PGRDesktop] calib raw: " + calib);
                if (s_instance != null)
                {
                    s_instance.StartCoroutine(ApplyCalibration(calib));
                }
            }

            if (GetArgumentValue("-pgrLegacyShading") != null)
            {
                foreach (var renderer in FindObjectsOfType<Renderer>())
                {
                    foreach (var material in renderer.materials)
                    {
                        if (material.HasProperty("_SecondShadowStrength"))
                        {
                            material.SetFloat("_SecondShadowStrength", 0f);
                        }

                        if (material.HasProperty("_HairShadowOffset"))
                        {
                            material.SetFloat("_HairShadowOffset", 0f);
                        }

                        if (material.HasProperty("_SpecularThreshold"))
                        {
                            material.SetFloat("_SpecularThreshold", 0f);
                        }
                    }
                }

                Debug.Log("[PGRDesktop] legacy shading enabled");
            }

            var launcherPreview = Application.isBatchMode && GetArgumentValue("-pgrScreenshotUi") != null
                ? GetArgumentValue("-pgrLauncherPreview") : null;
            if (uiController != null && launcherPreview == "appearance")
            {
                uiController.OpenInternalPage(InternalPage.Settings);
                uiController.DesktopSettings.OpenLauncherAppearance();
            }
            else if (uiController != null && (launcherPreview == "disc" || launcherPreview == "apps" || launcherPreview == "system"))
            {
                uiController.SetMiniDockLayout(false);
                uiController.SetHudExpanded(launcherPreview != "disc", persist: false);
                uiController.SetLauncherSystemPage(launcherPreview == "system");
            }
            else if (GetArgumentValue("-pgrHudToggle") != null && uiController != null)
            {
                uiController.SetHudExpanded(!uiController.HudExpanded, persist: false);
                Debug.Log("[PGRDesktop] hud toggled: expanded=" + uiController.HudExpanded);
            }

            var switchSceneArg = GetArgumentValue("-pgrSwitchScene");
            if (!string.IsNullOrEmpty(switchSceneArg) && uiController != null && uiController.SceneSelection != null)
            {
                uiController.SceneSelection.Select(switchSceneArg);
                Debug.Log("[PGRDesktop] requested async scene: " + switchSceneArg);
            }

            var selectCharacterArg = GetArgumentValue("-pgrSelectCharacter");
            var selectSkinArg = GetArgumentValue("-pgrSelectSkin");
            var selection = uiController?.CharacterSelection;
            if (selection != null && (!string.IsNullOrEmpty(selectCharacterArg) || !string.IsNullOrEmpty(selectSkinArg)))
            {
                var character = selection.Catalog.Get(selectCharacterArg ?? selection.CurrentCharacterId);
                var skin = selectSkinArg ?? character?.DefaultSkinId;
                var changed = selection.SelectForCapture(character?.Id, skin);
                Debug.Log("[PGRDesktop] capture selection: " + selectCharacterArg + "/" + skin + " ok=" + changed + " error=" + selection.LastError);
            }

            var idleTimeArg = GetArgumentValue("-pgrIdleTime");
            if (Application.isBatchMode && stageController != null &&
                TimeSpan.TryParseExact(GetArgumentValue("-pgrWeddingClock"), @"hh\:mm\:ss",
                    System.Globalization.CultureInfo.InvariantCulture, out var weddingClock))
            {
                stageController.LocalClock = () => DateTime.Today + weddingClock;
                stageController.RefreshWeddingClock();
            }
            var hasIdleTime = float.TryParse(idleTimeArg, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var idleTime);
            var characterShaderMode = GetArgumentValue("-pgrCharacterShader");
            if (!string.IsNullOrEmpty(characterShaderMode))
            {
                if (stageController != null)
                {
                    stageController.Show("hangar");
                }

                if (uiController != null && uiController.CharacterSelection != null)
                {
                    uiController.CharacterSelection.SelectForCapture("luxiya", "honglian");
                }

                var applied = ApplyCharacterShaderMode(characterShaderMode);
                var character = GameObject.Find("Stage/Character");
                FreezeCharacterForCapture(character, hasIdleTime ? idleTime : 0.25f);
                var animatorStateArg = GetArgumentValue("-pgrAnimatorState");
                if (!string.IsNullOrEmpty(animatorStateArg) && character != null)
                {
                    var animator = character.GetComponent<Animator>();
                    if (animator != null && animator.runtimeAnimatorController != null)
                    {
                        animator.speed = 1f;
                        animator.Play(animatorStateArg, 0, 0f);
                        animator.Update(0f);
                        animator.speed = 0f;
                    }
                }

                SetBlendShapeForCapture(character, "-pgrFaceShape", "R1Luxiya01001Face");
                SetBlendShapeForCapture(character, "-pgrEyeShape", "R1Luxiya01001Eye");
                if (GetArgumentValue("-pgrHideFace") != null && character != null)
                {
                    foreach (var renderer in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        if (renderer.name == "R1Luxiya01001Face")
                        {
                            renderer.enabled = false;
                        }
                    }
                }

                if (GetArgumentValue("-pgrFaceCamera") != null && character != null)
                {
                    var camera = stageController?.NearCamera ?? Camera.main;
                    if (camera != null)
                    {
                        camera.transform.LookAt(character.transform.position + Vector3.up * 1.48f);
                        camera.fieldOfView = 15f;
                    }
                }

                Debug.Log("[PGRDesktop] character shader mode=" + characterShaderMode + " applied=" + applied);
            }
            else if (hasIdleTime)
            {
                FreezeCharacterForCapture(GameObject.Find("Stage/Character"), idleTime);
            }

            var captureCharacter = uiController?.CharacterSelection?.Current;
            if (captureCharacter != null && GetArgumentValue("-pgrRearView") != null)
            {
                captureCharacter.Root.transform.Rotate(Vector3.up, 180f, Space.World);
            }
            var lobbyState = GetArgumentValue("-pgrLobbyPose");
            if (captureCharacter != null && hasIdleTime && !string.IsNullOrEmpty(lobbyState) && uiController.TryPlayLobbyAction(lobbyState))
            {
                var animator = captureCharacter.Animator;
                animator.Play(Characters.LobbyActions.StateHash(lobbyState), 0, Mathf.Clamp01(idleTime));
                animator.Update(0f);
                animator.speed = 0f;
                var sequence = GetArgumentValue("-pgrLobbySequence")?.Split(',');
                if (Application.isBatchMode && sequence?.Length == 2 &&
                    float.TryParse(sequence[0], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var start) &&
                    float.TryParse(sequence[1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var end) &&
                    start >= 0f && end > start)
                {
                    yield return CaptureLobbySequence(path, animator, lobbyState, start, end);
                    RequestPlayerQuit();
                    yield break;
                }
            }

            var shortcutArg = GetArgumentValue("-pgrShortcut");
            if (!string.IsNullOrEmpty(shortcutArg) && uiController != null && uiController.GetShortcut(shortcutArg) != null)
            {
                uiController.HandleShortcut(shortcutArg);
                Debug.Log("[PGRDesktop] requested shortcut: " + shortcutArg + " message=" + uiController.LastShortcutMessage);
            }

            float delay = 1.5f;
            var delayArg = GetArgumentValue("-pgrScreenshotDelay");
            if (!string.IsNullOrEmpty(delayArg) && float.TryParse(delayArg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsedDelay))
            {
                delay = Mathf.Max(0.05f, parsedDelay);
            }

            yield return new WaitForSeconds(delay);
            yield return new WaitForEndOfFrame();

            // Batch mode has no visible backbuffer. Render to an offscreen target.
            var offscreen = Application.isBatchMode;
            var overlay = offscreen && uiController != null && GetArgumentValue("-pgrScreenshotUi") != null
                ? uiController.Canvas
                : null;
            if (overlay != null && GetArgumentValue("-pgrDockPreview") != null)
            {
                yield return CaptureDockPreview(path, uiController);
                RequestPlayerQuit();
                yield break;
            }
            var texture = offscreen
                ? ScreenshotCapture.CaptureStage(Camera.main, Screen.width, Screen.height, overlay)
                : ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                if (!offscreen)
                {
                    ScreenshotCapture.MakeOpaque(texture);
                }
                File.WriteAllBytes(path, texture.EncodeToPNG());
                var diagnostics = string.Format(
                    "{{\"screenWidth\":{0},\"screenHeight\":{1},\"fullScreenMode\":\"{2}\",\"timeUtc\":\"{3:o}\",\"captureScope\":\"{4}\"{5}}}",
                    Screen.width,
                    Screen.height,
                    Screen.fullScreenMode,
                    DateTime.UtcNow,
                    offscreen && overlay == null ? "stage" : "screen",
                    StageDiagnostics());
                File.WriteAllText(path + ".json", diagnostics);
                Debug.Log("[PGRDesktop] screenshot written to " + path + " (" + Screen.width + "x" + Screen.height + ")");
            }
            finally
            {
                Destroy(texture);
            }

            yield return new WaitForSeconds(0.5f);
            GL.wireframe = false;
            RequestPlayerQuit();
        }

        private static IEnumerator CaptureLobbySequence(string path, Animator animator, string state, float start, float end)
        {
            const int framesPerSecond = 12;
            const int height = 540;
            var width = Mathf.RoundToInt(height * (float)Screen.width / Screen.height);
            var camera = Camera.main;
            var clips = animator.GetCurrentAnimatorClipInfo(0);
            if (camera == null || clips.Length == 0)
            {
                yield break;
            }

            var directory = Path.ChangeExtension(path, null);
            Directory.CreateDirectory(directory);
            var duration = clips[0].clip.length;
            var firstFrame = Mathf.CeilToInt(start * framesPerSecond);
            var lastFrame = Mathf.FloorToInt(Mathf.Min(end, duration - 0.001f) * framesPerSecond);
            var stateHash = Characters.LobbyActions.StateHash(state);
            var previousRate = Time.captureFramerate;
            Time.captureFramerate = framesPerSecond;
            try
            {
                for (var frame = 0; frame <= lastFrame; frame++)
                {
                    animator.Play(stateHash, 0, frame / (framesPerSecond * duration));
                    animator.Update(0f);
                    yield return new WaitForEndOfFrame();
                    if (frame >= firstFrame)
                    {
                        var texture = ScreenshotCapture.CaptureStage(camera, width, height);
                        try
                        {
                            File.WriteAllBytes(Path.Combine(directory, $"{frame:D4}.jpg"), texture.EncodeToJPG(94));
                        }
                        finally
                        {
                            Destroy(texture);
                        }
                    }
                    yield return null;
                }
            }
            finally
            {
                Time.captureFramerate = previousRate;
            }
        }

        private static IEnumerator CaptureDockPreview(string path, Home.HomeUIController ui)
        {
            var directory = Path.ChangeExtension(path, null);
            Directory.CreateDirectory(directory);
            ui.SetHudExpanded(false, persist: false);
            yield return null;

            var dock = (RectTransform)ui.HudTrayExpanded.transform;
            var scale = ui.Canvas.scaleFactor;
            var crop = new RectInt(
                Mathf.Max(0, Screen.width - Mathf.CeilToInt((dock.rect.width + 105f) * scale)),
                0,
                Mathf.Min(Screen.width, Mathf.CeilToInt((dock.rect.width + 105f) * scale)),
                Mathf.Min(Screen.height, Mathf.CeilToInt((dock.rect.height + 154f) * scale)));
            var pointer = new PointerEventData(EventSystem.current);
            var openedAt = 0f;
            var startedAt = Time.unscaledTime;
            var reflecting = false;
            using (var timing = File.CreateText(Path.Combine(directory, "timing.csv")))
            {
                for (var frame = 0; frame < 360; frame++)
                {
                    if (openedAt == 0f && Time.unscaledTime - startedAt >= 0.38f)
                    {
                        ui.SetHudExpanded(true, persist: false);
                        openedAt = Time.unscaledTime;
                    }

                    var elapsed = openedAt > 0f ? Time.unscaledTime - openedAt : 0f;
                    if (elapsed >= 1.0f && elapsed <= 2.75f)
                    {
                        var x = Mathf.Lerp(0.14f, 0.77f, Mathf.InverseLerp(1.0f, 2.75f, elapsed));
                        var local = dock.rect.min + Vector2.Scale(dock.rect.size, new Vector2(x, 0.55f));
                        pointer.position = RectTransformUtility.WorldToScreenPoint(ui.Canvas.worldCamera, dock.TransformPoint(local));
                        if (!reflecting)
                        {
                            reflecting = true;
                            ExecuteEvents.Execute(dock.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                        }
                        ExecuteEvents.Execute(dock.gameObject, pointer, ExecuteEvents.pointerMoveHandler);
                    }
                    else if (reflecting)
                    {
                        reflecting = false;
                        ExecuteEvents.Execute(dock.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                    }

                    yield return new WaitForEndOfFrame();
                    var frameTime = Mathf.RoundToInt((Time.unscaledTime - startedAt) * 1000f);
                    var snapshot = ScreenshotCapture.CaptureStage(Camera.main, Screen.width, Screen.height, ui.Canvas, crop);
                    try
                    {
                        var filename = frame.ToString("D3") + ".png";
                        File.WriteAllBytes(Path.Combine(directory, filename), snapshot.EncodeToPNG());
                        timing.WriteLine(filename + "," + frameTime);
                    }
                    finally
                    {
                        Destroy(snapshot);
                    }
                    if (elapsed > 3.2f)
                    {
                        yield break;
                    }
                    yield return null;
                }
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F11))
            {
                ToggleFullScreen();
            }
        }

        private void OnDestroy()
        {
            Application.wantsToQuit -= CanQuit;

            if (s_instance == this)
            {
                s_instance = null;
            }

            instanceGuard?.Dispose();
            instanceGuard = null;
        }

        public void SetFullScreen(bool value)
        {
            if (!initialized)
            {
                isFullScreen = value;
                return;
            }

            isFullScreen = value;
            WindowController?.SetFullScreen(value);
        }

        public void ToggleFullScreen()
        {
            SetFullScreen(!isFullScreen);
        }

        public void Minimize()
        {
            WindowController?.Minimize();
        }

        public void Quit()
        {
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            RequestPlayerQuit();
#endif
        }

        private bool CanQuit() => quitRequested;

        private void RequestPlayerQuit()
        {
            quitRequested = true;
            Application.Quit();
        }

        private static void ApplyWindowSize(int width, int height)
        {
            if (!Application.isEditor)
            {
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
            }
        }

        private static bool StartedWindowed()
        {
            return GetArgumentValue(WindowedCommandLineFlag) != null;
        }

        /// <summary>Reads "1920x1080" style window sizes; defaults to 1280x720.</summary>
        private static Vector2Int ParseWindowSize(string value)
        {
            var fallback = new Vector2Int(1280, 720);
            if (string.IsNullOrEmpty(value))
            {
                return fallback;
            }

            var parts = value.Split('x', 'X');
            if (parts.Length != 2)
            {
                return fallback;
            }

            return int.TryParse(parts[0], out var width) && int.TryParse(parts[1], out var height) && width > 0 && height > 0
                ? new Vector2Int(width, height)
                : fallback;
        }

        private static string GetArgumentValue(string flag)
        {
            var arguments = Environment.GetCommandLineArgs();
            for (var index = 0; index < arguments.Length; index++)
            {
                if (!string.Equals(arguments[index], flag, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                return index + 1 < arguments.Length ? arguments[index + 1] : string.Empty;
            }

            return null;
        }
    }
}
