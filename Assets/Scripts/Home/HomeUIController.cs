using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using PGRDesktop.App;
using PGRDesktop.Characters;
using UnityEngine;
using UnityEngine.EventSystems;
using PGRDesktop.Settings;
using PGRDesktop.Shortcuts;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    /// <summary>
    /// Builds the desktop home and connects its controls to the stage and shortcut settings.
    /// </summary>
    public sealed partial class HomeUIController : MonoBehaviour
    {
        public const string MembersId = DefaultShortcuts.Members;
        public const string TasksId = DefaultShortcuts.Tasks;
        public const string ShopId = DefaultShortcuts.Shop;
        public const string WarehouseId = DefaultShortcuts.Warehouse;
        public const string SettingsId = DefaultShortcuts.Settings;

        internal static readonly Color TextLight = new Color32(234, 245, 246, 255);
        internal static readonly Color TextMuted = new Color32(175, 197, 205, 255);
        internal static readonly Color Accent = new Color32(159, 231, 239, 255);
        internal static readonly Color SelectedSurface = new Color32(29, 53, 63, 225);
        private static readonly CultureInfo CalendarCulture = CultureInfo.GetCultureInfo("zh-CN");
        private const float DockMargin = 48f;
        private const float CharacterSheetWidth = 620f;
        private const float CharacterOptionsWidth = 572f;
        private const float CharacterOptionHeight = 80f;

        private readonly Dictionary<string, ShortcutButton> shortcuts = new Dictionary<string, ShortcutButton>();

        public static HomeUIController Instance { get; private set; }

        public Canvas Canvas { get; private set; }

        public CanvasScaler CanvasScaler { get; private set; }

        public CharacterHitArea CharacterArea { get; private set; }

        public GameObject ScenePanel { get; private set; }

        public Button SceneButton { get; private set; }

        public RectTransform CanvasRoot { get; private set; }

        public IEnumerable<ShortcutButton> Shortcuts => shortcuts.Values;

        public int ShortcutsCount => shortcuts.Count;

        /// <summary>True when a real 3D stage (hangar + character) is present in the scene.</summary>
        public bool UsingRealStage { get; private set; }

        /// <summary>Raised when a shortcut is activated.</summary>
        public event Action<string> ShortcutRequested;

        public DesktopSettingsController DesktopSettings { get; private set; }

        /// <summary>Executor used for Windows actions; tests inject a fake implementation.</summary>
        public IShortcutExecutor Executor { get; set; } = WindowsShortcutExecutor.CreateDefault();

        public string LastShortcutMessage { get; private set; } = string.Empty;

        public InternalPage? CurrentInternalPage { get; private set; }

        public CharacterSelectionController CharacterSelection { get; private set; }

        public SceneSelectionController SceneSelection { get; private set; }

        public SceneFadeOverlay SceneFade { get; private set; }

        public Button HudToggleButton => !HudExpanded ? expandLauncher : launcherShowsSystem ? closeSystemLauncher : collapseLauncher;

        public GameObject HudExtension { get; private set; }

        public GameObject HudTrayExpanded { get; private set; }

        public GameObject HudTrayCollapsed { get; private set; }

        private Image clockShade;
        private Image navigationShade;
        private Image brandShade;
        private bool preferredHudExpanded;
        private bool openingPage;
        private RectTransform clockArea;
        private Text clock;
        private Text date;
        private RectTransform characterSheet;
        private RectTransform characterViewport;
        private RectTransform characterOptions;
        private Text characterStatus;
        private Button lobbyPreviewToggle;
        private Text lobbyPreviewToggleLabel;
        private bool rotateAssistants;
        private bool assistantReturnPending;
        private bool lobbySeen;
        private readonly LobbyPresentation lobbyPresentation = new LobbyPresentation();
        private LobbyActionTriggers lobbyTriggers;
        private WindowsDesktopActivity desktopActivity;
        private Animator lobbyAnimator;
        private CanvasGroup lobbyPreviewFade;
        private Text lobbySubtitle;
        private LobbyVoiceLanguage lobbyVoiceLanguage;
        private bool showLobbySubtitles;
        private bool showingLobbyPreview;
        private int displayedLobbyState;
        private DateTime displayedMinute = DateTime.MinValue;
        private Scenes.HomeStageController stage;
        private App.StagePostFx stageGrading;
        private readonly Dictionary<string, Button> sceneRows = new Dictionary<string, Button>();

        public bool HudExpanded { get; private set; }

        public GameObject CharactersPanel { get; private set; }

        public List<Button> CharacterButtons { get; } = new List<Button>();

        public List<Button> SkinButtons { get; } = new List<Button>();

        private Text toast;

        private void Awake()
        {
            Instance = this;
            InitializeShop();
            lobbyTriggers = new LobbyActionTriggers(state => HasLobbyAction(ResolveLobbyEvent(state)),
                PlayAutomaticLobbyAction, () => UnityEngine.Random.value);
            if (!Application.isBatchMode)
            {
                desktopActivity = new WindowsDesktopActivity();
            }
            Build();
        }

        private void OnDestroy()
        {
            DismissIdleWallpaper(wake: false);
            CloseShopProgress();
            ReleaseNativeDock();
            ReleaseLauncher();
            lobbyPresentation.Stop();
            if (stage != null)
            {
                stage.SceneChanged -= RefreshScenePresentation;
                stage.WeddingPresetChanged -= LayoutOwnedScenes;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        public ShortcutButton GetShortcut(string shortcutId)
        {
            if (shortcutId != null && launcherEntries.TryGetValue(shortcutId, out var entry) &&
                entry.Card != null && entry.Card.gameObject.activeSelf)
            {
                return entry.Card;
            }
            return shortcutId != null && shortcuts.TryGetValue(shortcutId, out var button) ? button : null;
        }

        /// <summary>Handles a stable entry id. Unknown ids are a programming error, not a user error.</summary>
        public void HandleShortcut(string shortcutId)
        {
            if (shortcutId == null || !shortcuts.ContainsKey(shortcutId))
            {
                throw new KeyNotFoundException($"Unknown shortcut id: {shortcutId}");
            }

            if (shortcutId == MembersId || shortcutId == SettingsId)
            {
                OpenInternalPage(shortcutId == MembersId ? InternalPage.Characters : InternalPage.Settings);
                ShortcutRequested?.Invoke(shortcutId);
                return;
            }

            var definition = FindDefinition(shortcutId) ??
                (discoveredApps.TryGetValue(shortcutId, out var app) ? app.Shortcut : null);
            if (definition == null)
            {
                ShowMessage("入口未配置");
                ShortcutRequested?.Invoke(shortcutId);
                return;
            }

            if (definition.ActionType == ShortcutActionType.Internal)
            {
                if (TryParsePage(definition, out var page))
                {
                    OpenInternalPage(page);
                }
                else
                {
                    ShowMessage("内部页面未找到");
                }

                ShortcutRequested?.Invoke(shortcutId);
                return;
            }

            if (!definition.Enabled || !definition.HasTarget())
            {
                ShowMessage(definition.Enabled ? "快捷方式没有目标" : "快捷方式已从启动器移除");
                ShortcutRequested?.Invoke(shortcutId);
                return;
            }

            var result = Executor.Execute(definition);
            ShowMessage(result.Success ? string.Empty : result.Message);

            ShortcutRequested?.Invoke(shortcutId);
        }

        public void OpenInternalPage(InternalPage page)
        {
            lobbyTriggers.CancelPointer();
            openingPage = true;
            try
            {
                CloseInternalPage();
                CloseCharactersPage();
                ToggleScenePanel(false);
                switch (page)
                {
                    case InternalPage.Settings:
                        EnsureDesktopSettings();
                        DesktopSettings.Open();
                        break;

                    case InternalPage.Scenes:
                        ToggleScenePanel(true);
                        break;

                    case InternalPage.Characters:
                        OpenCharactersPage();
                        break;

                    case InternalPage.Shop:
                        OpenShop();
                        break;
                }
                CurrentInternalPage = page;
            }
            finally
            {
                openingPage = false;
                RefreshOverlayState();
            }
        }

        /// <summary>Closes the topmost overlay (settings, characters, scenes). Returns true if something closed.</summary>
        public bool HandleEscape()
        {
            if (idleWallpaper != null)
            {
                DismissIdleWallpaper();
                return true;
            }
            if (lobbyPresentation.HideDesktopUi)
            {
                TryPlayLobbyAction(LobbyActions.IdleState);
                return true;
            }
            if (CloseLauncherPopup())
            {
                return true;
            }

            if ((DesktopSettings != null && DesktopSettings.IsOpen) || CurrentInternalPage == InternalPage.Shop)
            {
                CloseInternalPage();
                return true;
            }

            if (CharactersPanel != null && CharactersPanel.activeSelf)
            {
                CloseCharactersPage();
                return true;
            }

            if (ScenePanel != null && ScenePanel.activeSelf)
            {
                ToggleScenePanel(false);
                return true;
            }

            if (HudExpanded)
            {
                if (BackFromWireless()) return true;
                SetHudExpanded(false, persist: true);
                return true;
            }

            return false;
        }

        private void Update()
        {
            if (idleWallpaper != null)
            {
                UpdateIdleWallpaper();
                UpdateMiniDock();
                return;
            }
            RefreshClock();
            UpdateLauncher();
            UpdateMiniDock();
            if (showingLobbyPreview)
            {
                RefreshLobbyPreviewStatus();
            }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                HandleEscape();
            }
        }

        private void LateUpdate()
        {
            if (idleWallpaper != null) return;
            lobbyPresentation.Update();
            UpdateCinematicUi();
            var subtitle = showLobbySubtitles ? lobbyPresentation.CurrentSubtitle : string.Empty;
            if (lobbySubtitle != null && lobbySubtitle.text != subtitle)
                SetLobbySubtitle(subtitle);
            UpdateShopProgress();
            if (desktopActivity != null)
            {
                var now = Time.unscaledTimeAsDouble;
                UpdateLobbyActivity(now, desktopActivity.Read(now));
            }
        }

        internal void UpdateLobbyActivity(double now, DesktopActivity activity)
        {
            var onDesktop = idleWallpaper == null && !SuppressWallpaperReturnInput && !lobbyPresentation.HideDesktopUi &&
                !(DesktopSettings?.IsOpen ?? false) &&
                !(CharactersPanel?.activeSelf ?? false) &&
                !(ScenePanel?.activeSelf ?? false) &&
                CurrentInternalPage != InternalPage.Shop;
            if (EvaluateIdleWallpaper(now, activity, onDesktop)) return;
            onDesktop &= LobbyPreviewAnimator != null;
            if (activity.ExternalAppFocused && lobbySeen && rotateAssistants)
                assistantReturnPending = true;
            if (activity.LobbyFocused)
            {
                lobbySeen = true;
                if (assistantReturnPending && onDesktop && !lobbyPresentation.IsPlaying)
                {
                    assistantReturnPending = false;
                    CharacterSelection?.RotateAssistant();
                }
            }
            lobbyTriggers.Tick(now, activity, onDesktop);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
            {
                lobbyTriggers?.CancelPointer();
            }
        }

        public void CloseInternalPage()
        {
            if (CurrentInternalPage == InternalPage.Shop)
            {
                shopOverlay.SetActive(false);
                CurrentInternalPage = null;
                RefreshOverlayState();
            }
            else if (DesktopSettings != null && DesktopSettings.IsOpen)
            {
                DesktopSettings.Close();
            }
            else if (CurrentInternalPage == InternalPage.Settings)
            {
                OnSettingsClosed();
            }
        }

        private void EnsureDesktopSettings()
        {
            if (DesktopSettings != null)
            {
                return;
            }

            var go = new GameObject("DesktopSettingsController", typeof(RectTransform));
            go.transform.SetParent(CanvasRoot, false);
            DesktopSettings = go.AddComponent<DesktopSettingsController>();
            DesktopSettings.StoreFactory = () => SettingsStore;
            DesktopSettings.StageGrading = stageGrading;
            DesktopSettings.LauncherAppearanceChanged += SetLauncherAppearance;
            DesktopSettings.LauncherPreviewChanged += PreviewLauncherAppearance;
            DesktopSettings.IdleWallpaperSaved += ConfigureIdleWallpaper;
            DesktopSettings.IdleWallpaperPreview += PreviewIdleWallpaper;
            DesktopSettings.Build(CanvasRoot);
            DesktopSettings.Closed += OnSettingsClosed;
            DesktopSettings.LayoutSaved += SetDesktopUiMode;
            DesktopSettings.VoiceSettingsSaved += ApplyLobbyVoiceSettings;
            DesktopSettings.NativeDockSettingsRequested += OpenNativeDockSettings;
        }

        private void OnSettingsClosed()
        {
            CurrentInternalPage = null;
            RefreshOverlayState();
        }

        private void RefreshOverlayState()
        {
            if (openingPage)
            {
                return;
            }

            var hasOverlay = (DesktopSettings != null && DesktopSettings.IsOpen) ||
                (CharactersPanel != null && CharactersPanel.activeSelf) ||
                (ScenePanel != null && ScenePanel.activeSelf) ||
                CurrentInternalPage == InternalPage.Shop;
            ApplyHudVisibility(desktopUiMode == Settings.DesktopUiMode.Native &&
                (previewingLauncherAppearance || (preferredHudExpanded && !hasOverlay)));
            launcherGroup.blocksRaycasts = !previewingLauncherAppearance;
            HudTrayCollapsed.SetActive(desktopUiMode == Settings.DesktopUiMode.Native);
            clockArea.gameObject.SetActive(desktopUiMode == Settings.DesktopUiMode.Native);
            clockShade.gameObject.SetActive(desktopUiMode == Settings.DesktopUiMode.Native);
            expandLauncher.interactable = !hasOverlay;
            SetNavigationActive(GetShortcut(MembersId).Button, CurrentInternalPage == InternalPage.Characters);
            SetNavigationActive(SceneButton, CurrentInternalPage == InternalPage.Scenes);
            SetNavigationActive(ShopButton, CurrentInternalPage == InternalPage.Shop);
            SetNavigationActive(GetShortcut(SettingsId).Button, CurrentInternalPage == InternalPage.Settings);
        }

        private ShortcutDefinition FindDefinition(string shortcutId)
        {
            try
            {
                var settings = LoadSettings();
                foreach (var definition in settings.Shortcuts)
                {
                    if (definition != null && definition.Id == shortcutId)
                    {
                        return definition;
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] could not load shortcuts: " + exception.Message);
            }

            return null;
        }

        private static bool TryParsePage(ShortcutDefinition definition, out InternalPage page)
        {
            page = InternalPage.Settings;
            if (definition == null || string.IsNullOrWhiteSpace(definition.Target))
            {
                return false;
            }

            return Enum.TryParse(definition.Target.Trim(), true, out page);
        }

        private void ShowMessage(string text)
        {
            LastShortcutMessage = text ?? string.Empty;
            if (toast == null)
            {
                return;
            }

            toast.text = LastShortcutMessage;
            var toastPanel = toast.transform.parent;
            toastPanel.SetAsLastSibling();
            toastPanel.gameObject.SetActive(!string.IsNullOrEmpty(LastShortcutMessage));
        }

        private void Build()
        {
            UsingRealStage = FindObjectOfType<PGRDesktop.Scenes.HomeStageController>() != null ||
                GameObject.Find("Stage/Character") != null;
            EnsureEventSystem();
            CreateCanvas();
            CreateBackground();
            var lobbyFade = CreateStretch("LobbyPreviewFade", CanvasRoot, Vector2.zero, Vector2.zero);
            var lobbyFadeImage = lobbyFade.gameObject.AddComponent<Image>();
            lobbyFadeImage.color = Color.black;
            lobbyFadeImage.raycastTarget = false;
            lobbyPreviewFade = lobbyFade.gameObject.AddComponent<CanvasGroup>();
            lobbyPreviewFade.alpha = 0f;
            lobbyPreviewFade.blocksRaycasts = false;
            lobbyPreviewFade.interactable = false;
            CreateCharacter();
            CreateDesktopShade();
            CreateDesktopHeader();
            CreateDesktopClock();
            CreateLauncher();
            CreateSceneSwitcher();
            CreateLobbySubtitle();
            var preferences = LoadSettings();
            rotateAssistants = !preferences.DisableAssistantRotation;
            ApplyLobbyVoiceSettings(preferences);
            SceneFade = SceneFadeOverlay.Create(CanvasRoot);
            CreateToast();
            InitializeCharacterSelection();
            BindCharacterInteraction();
            EnsureStageGrading();
            ApplySavedScene();
            ApplySavedFilter();
            RefreshShortcutLabels();
            ApplySavedHud();
        }

        private void CreateLobbySubtitle()
        {
            var bottom = new Vector2(0.5f, 0f);
            var panel = CreateRect("LobbySubtitle", CanvasRoot, bottom, bottom, bottom,
                new Vector2(0f, 92f), new Vector2(1320f, 152f));
            var subtitleCanvas = panel.gameObject.AddComponent<Canvas>();
            subtitleCanvas.overridePixelPerfect = true;
            subtitleCanvas.pixelPerfect = true;
            lobbySubtitle = AddText(panel, string.Empty, 30, Color.white, TextAnchor.LowerCenter,
                Vector2.zero, Vector2.zero, stretch: true);
            lobbySubtitle.resizeTextForBestFit = true;
            lobbySubtitle.resizeTextMinSize = 24;
            lobbySubtitle.resizeTextMaxSize = 30;
            lobbySubtitle.lineSpacing = 1.12f;
            var outline = lobbySubtitle.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.025f, 0.035f, 0.055f, 0.86f);
            outline.effectDistance = Vector2.one / Mathf.Max(Canvas.scaleFactor, 0.5f);
            SetLobbySubtitle(string.Empty);
        }

        private void SetLobbySubtitle(string text)
        {
            lobbySubtitle.text = text;
            lobbySubtitle.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        private void ApplyLobbyVoiceSettings(UserSettings settings)
        {
            lobbyVoiceLanguage = settings.VoiceLanguage;
            showLobbySubtitles = settings.ShowLobbySubtitles;
            if (!showLobbySubtitles)
                SetLobbySubtitle(string.Empty);
        }

        private void BindCharacterInteraction()
        {
            if (CharacterArea == null)
            {
                return;
            }

            var stageCharacter = GameObject.Find("Stage/Character");
            CharacterArea.Driver = stageCharacter != null
                ? stageCharacter.GetComponent<Characters.CharacterInteractionDriver>()
                : null;
            var animator = CharacterSelection?.Current?.Animator;
            if (lobbyAnimator != animator)
            {
                lobbyPresentation.Stop();
                lobbyTriggers.CancelPointer();
                lobbyAnimator = LobbyActions.Supports(animator) ? animator : null;
            }
            CharacterArea.LobbyTriggers = lobbyAnimator != null ? lobbyTriggers : null;
        }

        private void InitializeCharacterSelection()
        {
            var manager = FindObjectOfType<Characters.CharacterManager>();
            if (manager == null)
                return;
            if (manager.Catalog == null && !Application.isEditor)
                manager.Catalog = CharacterPacks.LoadCatalog();
            if (manager.Catalog == null)
                return;

            var existing = GameObject.Find("Stage/Character");
            if (existing != null)
            {
                // Deactivate first: Destroy is deferred, and a still active object would be found by
                // HomeStageController.Show before the new instance exists.
                existing.SetActive(false);
                Destroy(existing);
            }

            var selection = manager.GetComponent<CharacterSelectionController>();
            if (selection == null)
            {
                selection = manager.gameObject.AddComponent<CharacterSelectionController>();
            }

            var settingsStore = SettingsStore;
            selection.Initialize(manager.Catalog, manager, () => settingsStore,
                FindObjectOfType<PGRDesktop.Scenes.HomeStageController>(), Progress.OwnsSkin);
            manager.CharacterShown += _ => BindCharacterInteraction();
            selection.Changed += () =>
            {
                assistantReturnPending = false;
                var stageForAnchor = FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
                if (stageForAnchor != null && !string.IsNullOrEmpty(stageForAnchor.CurrentSceneId))
                {
                    stageForAnchor.Show(stageForAnchor.CurrentSceneId);
                }

                RefreshCharactersPage();
                if (CurrentInternalPage == InternalPage.Shop && shopCategory == ShopCategory.Skin)
                    ShowShopCategory(shopCategory);
            };
            CharacterSelection = selection;

            // The freshly instantiated character uses the prefab's baked anchor; re-apply the current
            // scene so its camera/character placement matches the saved environment.
            var stageController = FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            if (stageController != null && !string.IsNullOrEmpty(stageController.CurrentSceneId))
            {
                stageController.Show(stageController.CurrentSceneId);
            }

            RefreshCharactersPage();
        }

        private void OpenCharactersPage()
        {
            EnsureCharactersPanel();
            CharactersPanel.transform.SetAsLastSibling();
            CharactersPanel.SetActive(true);
            RefreshCharactersPage();
        }

        private void CloseCharactersPage()
        {
            showingLobbyPreview = false;
            if (CharactersPanel != null)
            {
                CharactersPanel.SetActive(false);
            }

            if (CurrentInternalPage == InternalPage.Characters)
            {
                CurrentInternalPage = null;
                RefreshOverlayState();
            }
        }

        private void EnsureCharactersPanel()
        {
            if (CharactersPanel != null)
            {
                return;
            }

            var overlay = CreateStretch("CharactersPage", CanvasRoot, Vector2.zero, Vector2.zero);
            var backdropRect = CreateStretch("DismissCharacters", overlay, Vector2.zero, Vector2.zero);
            var backdrop = backdropRect.gameObject.AddComponent<Image>();
            backdrop.color = Color.clear;
            var dismiss = backdropRect.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = backdrop;
            dismiss.transition = Selectable.Transition.None;
            var navigation = dismiss.navigation;
            navigation.mode = Navigation.Mode.None;
            dismiss.navigation = navigation;
            dismiss.onClick.AddListener(CloseCharactersPage);
            CharactersPanel = overlay.gameObject;

            var right = Vector2.one;
            characterSheet = CreateRect("CharacterSheet", overlay, right, right, right,
                new Vector2(-DockMargin, -104f), new Vector2(CharacterSheetWidth, 188f));
            AddFrame(characterSheet, mirror: true);
            AddText(characterSheet, "角色与皮肤", 30, TextLight, TextAnchor.MiddleLeft,
                new Vector2(24f, 18f), new Vector2(260f, 40f));
            var rotationRect = CreateRect("AssistantRotation", characterSheet, TopLeftAnchor, TopLeftAnchor,
                TopLeftAnchor, new Vector2(333f, -20f), new Vector2(210f, 34f));
            var rotationButton = AddDesktopButton(rotationRect, SelectedSurface);
            var rotationLabel = AddText(rotationRect, "", 17, TextLight, TextAnchor.MiddleCenter,
                Vector2.zero, rotationRect.sizeDelta);
            void RefreshRotation()
            {
                rotationLabel.text = rotateAssistants ? "返回时换助理 · 开" : "返回时换助理 · 关";
                rotationLabel.color = rotateAssistants ? Accent : TextMuted;
            }
            RefreshRotation();
            rotationButton.onClick.AddListener(() =>
            {
                try
                {
                    var settings = LoadSettings();
                    settings.DisableAssistantRotation = rotateAssistants;
                    SettingsStore.Save(settings);
                    rotateAssistants = !settings.DisableAssistantRotation;
                    assistantReturnPending = false;
                    RefreshRotation();
                }
                catch (Exception exception)
                {
                    ShowMessage("助理设置保存失败：" + exception.Message);
                }
            });
            CreateWindowControl(characterSheet, "CloseCharacters", "close", CharacterSheetWidth - 65f,
                CloseCharactersPage, y: 16f);
            characterStatus = AddText(characterSheet, string.Empty, 18, Accent, TextAnchor.MiddleLeft,
                new Vector2(24f, 61f), new Vector2(392f, 31f));
            var previewToggleRect = CreateRect("LobbyPreviewToggle", characterSheet, TopLeftAnchor, TopLeftAnchor,
                TopLeftAnchor, new Vector2(448f, -62f), new Vector2(148f, 31f));
            lobbyPreviewToggle = AddDesktopButton(previewToggleRect, SelectedSurface);
            lobbyPreviewToggleLabel = AddText(previewToggleRect, "动作预览", 18, TextLight, TextAnchor.MiddleCenter,
                Vector2.zero, previewToggleRect.sizeDelta);
            lobbyPreviewToggle.onClick.AddListener(() =>
            {
                showingLobbyPreview = !showingLobbyPreview;
                RefreshCharactersPage();
            });
            AddDivider(characterSheet, 24f, 101f, CharacterOptionsWidth, 1f);
            characterViewport = CreateRect("CharacterViewport", characterSheet, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                new Vector2(24f, -112f), new Vector2(CharacterOptionsWidth, 1f));
            characterViewport.gameObject.AddComponent<Image>().color = Color.clear;
            characterViewport.gameObject.AddComponent<RectMask2D>();
            characterOptions = CreateRect("CharacterOptions", characterViewport, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                Vector2.zero, new Vector2(CharacterOptionsWidth, 0f));
            var scroll = characterViewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = characterViewport;
            scroll.content = characterOptions;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 48f;
            CharactersPanel.SetActive(false);
        }

        private void RefreshCharactersPage()
        {
            if (CharactersPanel == null || !CharactersPanel.activeSelf)
            {
                return;
            }
            if (CharacterSelection == null)
            {
                lobbyPreviewToggle.gameObject.SetActive(false);
                characterStatus.text = "当前没有可用角色";
                return;
            }

            foreach (Transform child in characterOptions)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }

            CharacterButtons.Clear();
            SkinButtons.Clear();

            var animator = LobbyPreviewAnimator;
            var supportsPreview = animator != null;
            showingLobbyPreview &= supportsPreview;
            lobbyPreviewToggle.gameObject.SetActive(supportsPreview);
            lobbyPreviewToggleLabel.text = showingLobbyPreview ? "返回角色" : "动作预览";
            characterOptions.anchoredPosition = Vector2.zero;
            if (showingLobbyPreview)
            {
                BuildLobbyPreviewList();
                return;
            }

            var currentCharacter = CharacterSelection.CurrentCharacterId;
            var currentSkin = CharacterSelection.CurrentSkinId;
            var selectedCharacter = string.Empty;
            var selectedSkin = string.Empty;
            var index = 0;
            AddCharacterHeading("角色", 0f);
            foreach (var character in CharacterSelection.Characters)
            {
                var id = character.Id;
                var defaultSkin = character.ResolveSkin(character.DefaultSkinId);
                var portrait = CharacterPacks.LoadResource<Texture2D>("CharacterPortraits/" + id);
                var thumbnail = portrait == null && defaultSkin != null ? LoadThumbnail(id, defaultSkin.Id) : null;
                var selected = id == currentCharacter;
                if (selected)
                {
                    selectedCharacter = character.DisplayName;
                }
                var button = CreateCharacterOption(character.DisplayName, CharacterOptionPosition(index, 33f),
                    portrait, thumbnail, selected, () => CharacterSelection.SelectCharacter(id));
                CharacterButtons.Add(button);
                index++;
            }

            var skinsTop = 45f + CharacterRows(CharacterButtons.Count) * (CharacterOptionHeight + 8f);
            AddCharacterHeading("皮肤", skinsTop);
            index = 0;
            foreach (var skin in CharacterSelection.Skins)
            {
                var id = skin.Id;
                var portrait = CharacterPacks.LoadResource<Texture2D>("CharacterPortraits/" + currentCharacter + "_" + id);
                var thumbnail = portrait == null ? LoadThumbnail(currentCharacter, id) : null;
                var selected = id == currentSkin;
                if (selected)
                {
                    selectedSkin = skin.DisplayName;
                }
                var button = CreateCharacterOption(skin.DisplayName, CharacterOptionPosition(index, skinsTop + 33f),
                    portrait, thumbnail, selected, () => CharacterSelection.SelectSkin(id));
                SkinButtons.Add(button);
                index++;
            }

            characterStatus.text = string.IsNullOrEmpty(CharacterSelection.LastError)
                ? selectedCharacter + "  /  " + selectedSkin
                : CharacterSelection.LastError;
            var contentHeight = skinsTop + 33f + CharacterRows(SkinButtons.Count) * (CharacterOptionHeight + 8f);
            SizeCharacterOptions(contentHeight);
        }

        private void SizeCharacterOptions(float contentHeight)
        {
            var viewportHeight = Mathf.Clamp(contentHeight, 72f, 410f);
            characterOptions.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, contentHeight);
            characterViewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, viewportHeight);
            characterSheet.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 128f + viewportHeight);
        }

        private Animator LobbyPreviewAnimator => lobbyAnimator != null && lobbyAnimator.isActiveAndEnabled ? lobbyAnimator : null;

        private LobbyPerformance CurrentLobbyPerformance => CharacterSelection?.Current?.Root?.GetComponent<LobbyPerformance>();

        private string ResolveLobbyEvent(string state) => CurrentLobbyPerformance?.ResolveEvent(state) ?? state;

        private IEnumerable<(string State, string Label)> LobbyPreviewActions() =>
            CurrentLobbyPerformance is LobbyPerformance performance
                ? performance.Actions.Select(action => (action.State, action.Label))
                : LobbyActions.All;

        internal bool HasLobbyAction(string state)
        {
            var animator = LobbyPreviewAnimator;
            return animator != null && animator.HasState(0, LobbyActions.StateHash(state)) &&
                (CurrentLobbyPerformance?.FindState(state)?.AllowsScene(stage?.CurrentSceneId) ?? true);
        }

        private void BuildLobbyPreviewList()
        {
            const float rowHeight = 48f;
            const float rowStep = rowHeight + 8f;
            var actions = LobbyPreviewActions().Where(item => HasLobbyAction(item.State)).ToArray();
            for (var index = 0; index < actions.Length; index++)
            {
                var action = actions[index];
                var rect = CreateRect(action.State, characterOptions, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                    new Vector2(index % 2 * 292f, -index / 2 * rowStep), new Vector2(280f, rowHeight));
                var button = AddDesktopButton(rect, new Color32(21, 35, 43, 168));
                ((Image)button.targetGraphic).sprite = PlaceholderArt.CutTileSprite;
                AddText(rect, action.Label, 21, TextLight, TextAnchor.MiddleLeft,
                    new Vector2(16f, 0f), new Vector2(248f, rowHeight));
                button.onClick.AddListener(() => PlayLobbyPreview(action.State));
            }

            var rows = CharacterRows(actions.Length);
            var idleRect = CreateRect("LobbyPreviewIdle", characterOptions, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                new Vector2(292f, -rows * rowStep), new Vector2(280f, rowHeight));
            var idleButton = AddDesktopButton(idleRect, SelectedSurface);
            AddText(idleRect, "回到待机", 19, Accent, TextAnchor.MiddleCenter, Vector2.zero, idleRect.sizeDelta);
            idleButton.onClick.AddListener(() => PlayLobbyPreview(LobbyActions.IdleState));
            SizeCharacterOptions(rows * rowStep + rowHeight);

            displayedLobbyState = 0;
            RefreshLobbyPreviewStatus();
        }

        private void PlayLobbyPreview(string state)
        {
            if (!TryPlayLobbyAction(state))
            {
                ShowMessage("该动作尚未导入");
            }
        }

        private bool PlayAutomaticLobbyAction(string state, bool canInterrupt)
        {
            state = ResolveLobbyEvent(state);
            var animator = LobbyPreviewAnimator;
            if (animator == null)
            {
                return false;
            }

            var current = animator.GetCurrentAnimatorStateInfo(0);
            var next = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : default;
            if (canInterrupt)
            {
                var requested = LobbyActions.StateHash(state);
                if (current.fullPathHash == requested || next.fullPathHash == requested)
                {
                    return false;
                }
            }
            else if (lobbyPresentation.IsPlaying || next.fullPathHash != 0 ||
                !current.IsName(LobbyActions.IdleState))
            {
                return false;
            }

            return TryPlayLobbyAction(state);
        }

        internal bool TryPlayLobbyAction(string state)
        {
            var animator = LobbyPreviewAnimator;
            var stateHash = LobbyActions.StateHash(state);
            if (animator == null || !HasLobbyAction(state))
            {
                return false;
            }

            if (state == LobbyActions.IdleState)
            {
                lobbyPresentation.End();
            }
            else
            {
                var current = CharacterSelection.Current;
                lobbyPresentation.Play(animator, current.Root.transform, current.CharacterId,
                    stage?.NearCamera, stage?.FarCamera ?? Camera.main, state, lobbyPreviewFade, lobbyVoiceLanguage);
            }
            UpdateCinematicUi();

            if (!animator.IsInTransition(0) && animator.GetCurrentAnimatorStateInfo(0).fullPathHash == stateHash)
            {
                animator.Play(stateHash, 0, 0f);
            }
            else
            {
                animator.CrossFadeInFixedTime(stateHash, 0.16f, 0, 0f);
            }
            return true;
        }

        private void UpdateCinematicUi()
        {
            if (Canvas == null)
                return;
            var visible = !lobbyPresentation.HideDesktopUi;
            if (Canvas.gameObject.activeSelf != visible)
            {
                // Hide the whole desktop tree, not just the header. It includes
                // input hit areas, the launcher, toasts, panels and subtitles.
                Canvas.gameObject.SetActive(visible);
                RefreshNativeDockEnabled();
            }
        }

        private void RefreshLobbyPreviewStatus()
        {
            var animator = LobbyPreviewAnimator;
            if (animator == null)
            {
                return;
            }

            var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (displayedLobbyState == state.fullPathHash)
            {
                return;
            }

            displayedLobbyState = state.fullPathHash;
            var action = LobbyPreviewActions().FirstOrDefault(item => state.IsName(item.State));
            characterStatus.text = action.Label != null ? "正在播放  /  " + action.Label : "基础待机";
        }

        private void AddCharacterHeading(string title, float top)
        {
            AddText(characterOptions, title, 17, TextMuted, TextAnchor.MiddleLeft, new Vector2(0f, top), new Vector2(220f, 30f));
        }

        private static int CharacterRows(int count) => (count + 1) / 2;

        private static Vector2 CharacterOptionPosition(int index, float top) =>
            new Vector2(index % 2 * 292f, -top - index / 2 * (CharacterOptionHeight + 8f));

        private Button CreateCharacterOption(string label, Vector2 position, Texture2D portrait, Sprite thumbnail,
            bool selected, Action onClick)
        {
            var rect = CreateRect("Option_" + label, characterOptions, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                position, new Vector2(280f, CharacterOptionHeight));
            var button = AddDesktopButton(rect, selected ? SelectedSurface : new Color32(21, 35, 43, 168));
            ((Image)button.targetGraphic).sprite = PlaceholderArt.CutTileSprite;
            button.onClick.AddListener(() => onClick());

            var hasPortrait = portrait != null || thumbnail != null;
            if (hasPortrait)
            {
                var frame = CreateRect("Portrait", rect, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                    new Vector2(10f, -8f), new Vector2(64f, 64f));
                AddPanel(frame, Color.white, raycast: false).sprite = PlaceholderArt.CutTileSprite;
                frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                var image = CreateStretch("PortraitImage", frame, Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>();
                image.texture = portrait != null ? portrait : thumbnail.texture;
                image.raycastTarget = false;
                if (portrait == null)
                {
                    var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(thumbnail);
                    var uvWidth = uv.z - uv.x;
                    var uvHeight = uv.w - uv.y;
                    image.uvRect = new Rect(uv.x + uvWidth * 0.20f, uv.y + uvHeight * 0.55f, uvWidth * 0.60f, uvHeight * 0.45f);
                }
            }

            AddText(rect, label, 22, TextLight, TextAnchor.MiddleLeft,
                new Vector2(hasPortrait ? 88f : 16f, 0f), new Vector2(hasPortrait ? 176f : 248f, CharacterOptionHeight));
            if (selected)
            {
                AddDivider(rect, 14f, CharacterOptionHeight - 2f, 250f, 2f).color = new Color32(159, 231, 239, 215);
            }
            return button;
        }

        private static Sprite LoadThumbnail(string characterId, string skinId)
        {
            if (string.IsNullOrEmpty(characterId) || string.IsNullOrEmpty(skinId))
            {
                return null;
            }

            return CharacterPacks.LoadResource<Sprite>("CharacterThumbnails/" + characterId + "_" + skinId);
        }

        private Button CreateSystemButtonOn(RectTransform parent, string name, string label, Vector2 position, Vector2 size, Action onClick)
        {
            var rect = CreateRect(name, parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), position, size);
            var button = AddDesktopButton(rect);
            button.onClick.AddListener(() => onClick());
            var text = AddText(rect, label, 22, TextLight, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, stretch: true);
            text.name = "Label";
            return button;
        }

        private void CreateToast()
        {
            var rect = CreateRect(
                "Toast",
                CanvasRoot,
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 150f),
                new Vector2(720f, 56f));
            AddFrame(rect, raycast: false);
            toast = AddText(rect, string.Empty, 22, TextLight, TextAnchor.MiddleCenter, new Vector2(16f, 4f), new Vector2(-16f, -4f), stretch: true);
            rect.gameObject.SetActive(false);
        }

        private void ToggleScenePanel(bool open)
        {
            if (ScenePanel == null)
            {
                return;
            }

            ScenePanel.SetActive(open);
            if (open)
                LayoutOwnedScenes();
            if (!open && CurrentInternalPage == InternalPage.Scenes)
            {
                CurrentInternalPage = null;
                RefreshOverlayState();
            }
        }

        private Text weddingTimeLabel;
        private Button[] weddingTimeButtons;

        private void CreateSceneSwitcher()
        {
            stage = FindObjectOfType<Scenes.HomeStageController>();
            if (stage == null)
            {
                SceneButton.gameObject.SetActive(false);
                return;
            }

            var sceneManager = stage.GetComponent<Scenes.HomeSceneManager>();
            if (sceneManager == null)
            {
                sceneManager = stage.gameObject.AddComponent<Scenes.HomeSceneManager>();
            }

            sceneManager.Stage = stage;
            var sceneSelection = stage.GetComponent<SceneSelectionController>();
            if (sceneSelection == null)
            {
                sceneSelection = stage.gameObject.AddComponent<SceneSelectionController>();
            }

            sceneSelection.Initialize(sceneManager, () => SettingsStore, Progress.OwnsScene);
            SceneSelection = sceneSelection;

            var topRight = Vector2.one;
            var panel = CreateRect("ScenePanel", CanvasRoot, topRight, topRight, topRight,
                new Vector2(-251f, -104f), new Vector2(290f, 60f + stage.AllScenes.Count * 52f));
            ScenePanel = panel.gameObject;
            AddFrame(panel);
            AddText(panel, "场景", 21, TextMuted, TextAnchor.MiddleLeft, new Vector2(26f, 14f), new Vector2(225f, 35f));

            var index = 0;
            foreach (var scene in stage.AllScenes)
            {
                var row = CreateRect("SceneRow_" + scene.Id, panel, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                    new Vector2(12f, -55f - index * 52f), new Vector2(266f, 46f));
                var button = AddDesktopButton(row, Color.clear);
                var sceneId = scene.Id;
                button.onClick.AddListener(() => SelectScene(sceneId));
                sceneRows.Add(sceneId, button);
                AddText(row, scene.DisplayName, sceneId == LobbyActions.DawnWeddingSceneId ? 19 : 21,
                    TextLight, TextAnchor.MiddleLeft, new Vector2(20f, 0f), new Vector2(230f, 46f));
                AddDivider(row, 4f, 12f, 2f, 22f).gameObject.name = "CurrentScene";
                index++;
            }

            if (stage.Get(LobbyActions.DawnWeddingSceneId) != null)
            {
                var mode = CreateRect("WeddingTimePreset", panel, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                    Vector2.zero, new Vector2(266f, 76f));
                weddingTimeLabel = AddText(mode, "", 15, TextMuted, TextAnchor.MiddleLeft,
                    new Vector2(10f, -6f), new Vector2(246f, 28f));
                weddingTimeLabel.raycastTarget = false;
                weddingTimeButtons = new[]
                {
                    CreateSystemButtonOn(mode, "WeddingAuto", "自动", new Vector2(-184, -52), new Vector2(82, 32),
                        () => stage.SetWeddingTimeOverride(null)),
                    CreateSystemButtonOn(mode, "WeddingDay", "白昼", new Vector2(-92, -52), new Vector2(82, 32),
                        () => stage.SetWeddingTimeOverride(false)),
                    CreateSystemButtonOn(mode, "WeddingNight", "夜晚", new Vector2(0, -52), new Vector2(82, 32),
                        () => stage.SetWeddingTimeOverride(true))
                };
            }
            stage.SceneChanged += RefreshScenePresentation;
            stage.WeddingPresetChanged += LayoutOwnedScenes;
            LayoutOwnedScenes();
            RefreshScenePresentation(stage.CurrentSceneId);
            ScenePanel.SetActive(false);
        }

        private void RefreshScenePresentation(string sceneId)
        {
            lobbyPresentation.CancelForSceneChange();
            UpdateCinematicUi();
            clockShade.color = new Color32(4, 11, 16, 56);
            navigationShade.color = new Color32(4, 11, 16, 62);
            brandShade.color = new Color32(4, 11, 16, 34);
            foreach (var row in sceneRows)
            {
                var colors = row.Value.colors;
                var selected = row.Key == sceneId;
                colors.normalColor = selected ? SelectedSurface : Color.clear;
                row.Value.colors = colors;
                row.Value.transform.Find("CurrentScene").GetComponent<Image>().color = selected ? Accent : Color.clear;
            }
            if (ScenePanel != null)
                LayoutOwnedScenes();
        }

        private void SelectScene(string sceneId)
        {
            if (!Progress.OwnsScene(sceneId))
                return;

            if (SceneSelection != null)
            {
                if (ScenePanel != null)
                {
                    ToggleScenePanel(false);
                }

                if (stage != null && stage.CurrentSceneId == sceneId)
                    return;

                if (SceneFade != null && isActiveAndEnabled)
                {
                    StartCoroutine(SelectSceneWithFade(sceneId));
                }
                else
                {
                    SceneSelection.Select(sceneId);
                }

                return;
            }

            var stageController = FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            if (stageController == null || !stageController.Show(sceneId))
            {
                return;
            }

            try
            {
                var settings = LoadSettings();
                settings.SelectedSceneId = sceneId;
                SettingsStore.Save(settings);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] could not persist the selected scene: " + exception.Message);
            }

            if (ScenePanel != null)
            {
                ToggleScenePanel(false);
            }
        }

        /// <summary>Factory for the settings store; tests redirect it to a temporary file.</summary>
        public Func<SettingsStore> SettingsStoreFactory { get; set; }

        private IEnumerator SelectSceneWithFade(string sceneId)
        {
            yield return SceneFade.FadeOut(0.12f);
            SceneSelection.Select(sceneId);

            var deadline = Time.unscaledTime + 1f;
            while (SceneSelection.CurrentSceneId != sceneId && Time.unscaledTime < deadline)
            {
                yield return null;
            }

            yield return SceneFade.FadeIn(0.18f);
        }

        private SettingsStore SettingsStore => SettingsStoreFactory != null
            ? SettingsStoreFactory()
            : new SettingsStore(System.IO.Path.Combine(Application.persistentDataPath, "settings.json"));

        private UserSettings LoadSettings()
        {
            return SettingsStore.Load();
        }

        private void ApplySavedScene()
        {
            var stageController = FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            if (stageController == null)
            {
                return;
            }

            try
            {
                var settings = LoadSettings();
                if (!string.IsNullOrEmpty(settings.SelectedSceneId))
                {
                    if (stageController.Get(settings.SelectedSceneId) != null && Progress.OwnsScene(settings.SelectedSceneId))
                        stageController.Show(settings.SelectedSceneId);
                    else if (stageController.Show("hangar") && stageController.Get(settings.SelectedSceneId) == null)
                    {
                        settings.SelectedSceneId = "hangar";
                        SettingsStore.Save(settings);
                    }
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] could not restore the selected scene: " + exception.Message);
            }
        }

        private void EnsureStageGrading()
        {
            if (!UsingRealStage)
            {
                return;
            }

            var camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            // The PPv2 layer is present on the camera but disabled; only skip the fallback when the
            // PPv2 layer is actually rendering.
            var postLayer = camera.GetComponent<UnityEngine.Rendering.PostProcessing.PostProcessLayer>();
            var ppv2Active = postLayer != null && postLayer.enabled;
            if (!ppv2Active && camera.GetComponent<App.StagePostFx>() == null)
            {
                camera.gameObject.AddComponent<App.StagePostFx>();
            }
        }

        private void ApplySavedFilter()
        {
            stageGrading = Camera.main?.GetComponent<App.StagePostFx>();
            if (stageGrading == null)
                return;

            try
            {
                stageGrading.UserFilter = LoadSettings().DesktopFilter;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] could not restore the desktop filter: " + exception.Message);
            }
        }

        private void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() != null)
            {
                return;
            }

            var eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.AddComponent<EventSystem>();
            eventSystemObject.AddComponent<StandaloneInputModule>();
        }

        private void CreateCanvas()
        {
            var canvasObject = new GameObject("HomeCanvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.layer = 5;

            var cameraObject = new GameObject("Desktop UI Camera");
            cameraObject.transform.SetParent(transform, false);
            cameraObject.transform.position = new Vector3(0f, -200f, 0f);
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Depth;
            camera.cullingMask = 1 << canvasObject.layer;
            camera.depth = 10f;
            camera.orthographic = true;
            camera.orthographicSize = 1.4f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 10f;
            camera.allowHDR = false;
            camera.useOcclusionCulling = false;

            Canvas = canvasObject.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = camera;
            Canvas.planeDistance = 4f;
            Canvas.sortingOrder = 0;

            CanvasScaler = canvasObject.AddComponent<CanvasScaler>();
            CanvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            CanvasScaler.referenceResolution = new Vector2(HomeLayout.ReferenceWidth, HomeLayout.ReferenceHeight);
            CanvasScaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            canvasObject.AddComponent<GraphicRaycaster>();
            CanvasRoot = (RectTransform)canvasObject.transform;
        }

        private void CreateBackground()
        {
            var background = CreateRect("Background", CanvasRoot, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var image = background.gameObject.AddComponent<Image>();
            image.sprite = PlaceholderArt.BackgroundSprite;
            image.type = Image.Type.Simple;
            image.color = UsingRealStage ? new Color(1f, 1f, 1f, 0f) : Color.white;
            image.raycastTarget = false;

            var grid = CreateRect("BackgroundGrid", background, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var gridImage = grid.gameObject.AddComponent<Image>();
            gridImage.sprite = PlaceholderArt.GridSprite;
            gridImage.type = Image.Type.Tiled;
            gridImage.color = new Color(1f, 1f, 1f, 0.35f);
            gridImage.raycastTarget = false;
            gridImage.enabled = !UsingRealStage;

            var sceneNote = CreateStretch("ScenePlaceholderLabel", background, new Vector2(24f, 18f), new Vector2(-24f, -18f));
            var text = sceneNote.gameObject.AddComponent<Text>();
            text.font = PlaceholderArt.UiFont;
            text.text = UsingRealStage ? string.Empty : "机库场景与角色将在资源管线接入后替换";
            text.fontSize = 20;
            text.color = new Color(0.75f, 0.82f, 0.9f, 0.55f);
            text.alignment = TextAnchor.LowerLeft;
            text.raycastTarget = false;
        }

        private void CreateCharacter()
        {
            var character = CreateRect(
                "CharacterPlaceholder",
                CanvasRoot,
                HomeLayout.CharacterAnchorMin,
                HomeLayout.CharacterAnchorMax,
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);

            var image = character.gameObject.AddComponent<Image>();
            image.sprite = PlaceholderArt.CharacterSprite;
            image.color = UsingRealStage ? new Color(1f, 1f, 1f, 0f) : Color.white;
            image.preserveAspect = true;
            image.raycastTarget = true;

            CharacterArea = character.gameObject.AddComponent<CharacterHitArea>();

            var labelRect = CreateRect(
                "CharacterLabel",
                character,
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0.5f, 0f),
                new Vector2(0f, 12f),
                new Vector2(-24f, 56f));
            var label = labelRect.gameObject.AddComponent<Text>();
            label.font = PlaceholderArt.UiFont;
            label.text = UsingRealStage ? string.Empty : "占位角色 PLACEHOLDER\n点击区域（待接入真实角色）";
            label.fontSize = 20;
            label.color = new Color(0.95f, 0.97f, 1f, 0.8f);
            label.alignment = TextAnchor.LowerCenter;
            label.raycastTarget = false;
        }

        private void CreateDesktopHeader()
        {
            var brand = CreateRect("Brand", CanvasRoot, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                new Vector2(49f, -37f), new Vector2(202f, 44f));
            AddIcon(brand, "BrandMark", "brand", 0f, 11f, 22f, Accent);
            var brandLabel = AddText(brand, "PGR DESKTOP", 19, TextLight, TextAnchor.MiddleLeft,
                new Vector2(35f, 0f), new Vector2(165f, 44f));
            brandLabel.fontStyle = FontStyle.Bold;
            brandLabel.horizontalOverflow = HorizontalWrapMode.Overflow;

            var topRight = Vector2.one;
            var header = CreateRect("DesktopControls", CanvasRoot, topRight, topRight, topRight,
                new Vector2(-44f, -36f), new Vector2(435f, 54f));
            var characters = CreateDesktopShortcut(header, MembersId, "角色", "person", 0f, 5f, 104f, 44f, Color.clear);
            AddNavigationUnderline(characters.Button);
            var scene = CreateRect("SceneButton", header, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                new Vector2(109f, -5f), new Vector2(104f, 44f));
            SceneButton = AddDesktopButton(scene, Color.clear);
            AddIcon(scene, "SceneIcon", "scene", 12f, 11f, 22f, TextMuted);
            AddText(scene, "场景", 19, TextLight, TextAnchor.MiddleLeft, new Vector2(42f, 0f), new Vector2(54f, 44f));
            AddNavigationUnderline(SceneButton);
            SceneButton.onClick.AddListener(() =>
            {
                if (ScenePanel != null && ScenePanel.activeSelf)
                {
                    ToggleScenePanel(false);
                }
                else
                {
                    OpenInternalPage(InternalPage.Scenes);
                }
            });
            CreateShopButton(header);
            var settings = CreateDesktopShortcut(header, SettingsId, "设置", "settings", 327f, 5f, 108f, 44f, Color.clear);
            AddNavigationUnderline(settings.Button);
        }

        private static void AddNavigationUnderline(Button button)
        {
            var rect = (RectTransform)button.transform;
            var line = AddDivider(rect, rect.rect.width * 0.5f, 42f, 0f, 2f);
            line.gameObject.name = "NavigationUnderline";
            line.rectTransform.pivot = new Vector2(0.5f, 1f);
            button.transition = Selectable.Transition.None;
            button.targetGraphic.color = Color.clear;
            button.gameObject.AddComponent<NavigationUnderline>().Configure(button, line);
        }

        private static void SetNavigationActive(Button button, bool active)
        {
            button.GetComponent<NavigationUnderline>().SetPageActive(active);
        }

        private Button CreateWindowControl(RectTransform parent, string name, string icon, float x, Action action,
            float y = 5f, Color? tint = null)
        {
            var rect = CreateRect(name, parent, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                new Vector2(x, -y), new Vector2(44f, 44f));
            var button = AddDesktopButton(rect, Color.clear);
            AddIcon(rect, "Icon", icon, 11f, 11f, 22f, tint ?? TextLight);
            button.onClick.AddListener(() => action());
            return button;
        }

        private void CreateDesktopShade()
        {
            var bottomRight = new Vector2(1f, 0f);
            var bottom = CreateRect("DesktopShade", CanvasRoot, Vector2.zero, bottomRight, Vector2.zero,
                Vector2.zero, new Vector2(0f, 248f));
            var image = bottom.gameObject.AddComponent<Image>();
            image.sprite = PlaceholderArt.EdgeShadeSprite;
            image.color = new Color32(7, 10, 15, 204);
            image.raycastTarget = false;

            var top = CreateRect("HeaderShade", CanvasRoot, TopLeftAnchor, Vector2.one, Vector2.zero,
                Vector2.zero, new Vector2(0f, 136f));
            top.localScale = new Vector3(1f, -1f, 1f);
            var header = top.gameObject.AddComponent<Image>();
            header.sprite = PlaceholderArt.EdgeShadeSprite;
            header.color = new Color32(7, 10, 15, 165);
            header.raycastTarget = false;

            clockShade = CreateCornerShade("ClockShade", Vector2.zero, new Vector2(590f, 284f), Vector2.one);
            navigationShade = CreateCornerShade("ControlsShade", Vector2.one, new Vector2(970f, 185f), -Vector2.one);
            brandShade = CreateCornerShade("BrandShade", TopLeftAnchor, new Vector2(440f, 176f), new Vector2(1f, -1f));
        }

        private Image CreateCornerShade(string name, Vector2 anchor, Vector2 size, Vector2 direction)
        {
            var rect = CreateRect(name, CanvasRoot, anchor, anchor, Vector2.zero, Vector2.zero, size);
            rect.localScale = new Vector3(direction.x, direction.y, 1f);
            var shade = rect.gameObject.AddComponent<Image>();
            shade.sprite = PlaceholderArt.CornerShadeSprite;
            shade.color = Color.clear;
            shade.raycastTarget = false;
            return shade;
        }

        private void CreateDesktopClock()
        {
            var bottomLeft = Vector2.zero;
            clockArea = CreateRect("DesktopClock", CanvasRoot, bottomLeft, bottomLeft, bottomLeft,
                new Vector2(50f, 47f), new Vector2(258f, 140f));
            clock = AddText(clockArea, string.Empty, 100, TextLight, TextAnchor.MiddleLeft,
                Vector2.zero, new Vector2(258f, 106f));
            clock.font = PlaceholderArt.ClockFont;
            AddDivider(clockArea, 5f, 122f, 16f, 2f).color = Accent;
            date = AddText(clockArea, string.Empty, 20, TextMuted, TextAnchor.MiddleLeft,
                new Vector2(31f, 106f), new Vector2(227f, 34f));
            RefreshClock();
        }

        private void RefreshClock()
        {
            var now = DateTime.Now;
            var minute = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMinute));
            if (minute == displayedMinute)
            {
                return;
            }

            displayedMinute = minute;
            clock.text = minute.ToString("HH:mm", CultureInfo.InvariantCulture);
            date.text = minute.ToString("M月d日  dddd", CalendarCulture);
        }

        private ShortcutButton CreateDesktopShortcut(RectTransform parent, string id, string label, string icon,
            float x, float y, float width, float height, Color? background = null)
        {
            var rect = CreateRect("Shortcut_" + id, parent, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                new Vector2(x, -y), new Vector2(width, height));
            AddDesktopButton(rect, background);
            var labelWidth = width - (width >= 300f ? 94f : 50f);
            AddText(rect, label, 21, TextLight, TextAnchor.MiddleLeft, new Vector2(46f, 0f), new Vector2(labelWidth, height));
            AddIcon(rect, "Icon", icon, 12f, (height - 24f) * 0.5f, 24f, TextMuted);
            return RegisterShortcut(rect, id, label);
        }

        private ShortcutButton RegisterShortcut(RectTransform rect, string id, string label)
        {
            var shortcut = rect.gameObject.AddComponent<ShortcutButton>();
            shortcut.Initialize(id, label, HandleShortcut);
            shortcuts.Add(id, shortcut);
            return shortcut;
        }

        private static Image AddPanel(RectTransform rect, Color color, bool raycast = true)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = PlaceholderArt.PanelSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        internal static Image AddFrame(RectTransform rect, bool mirror = false, bool raycast = true)
        {
            var image = AddPanel(rect, Color.white, raycast);
            image.sprite = mirror ? PlaceholderArt.CounterFrameSprite : PlaceholderArt.FrameSprite;
            return image;
        }

        private static Button AddDesktopButton(RectTransform rect, Color? background = null)
        {
            var image = AddPanel(rect, Color.white);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = background ?? new Color32(23, 39, 48, 240);
            colors.highlightedColor = new Color32(42, 72, 83, 210);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color32(53, 86, 96, 235);
            button.colors = colors;
            return button;
        }

        internal static Image AddIcon(RectTransform parent, string name, string icon, float x, float y, float size, Color tint)
        {
            var rect = CreateRect(name, parent, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                new Vector2(x, -y), new Vector2(size, size));
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = DesktopIcons.Get(icon);
            image.preserveAspect = true;
            image.color = tint;
            image.raycastTarget = false;
            return image;
        }

        internal static Image AddDivider(RectTransform parent, float x, float y, float width, float height)
        {
            var rect = CreateRect("Divider", parent, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                new Vector2(x, -y), new Vector2(width, height));
            var line = rect.gameObject.AddComponent<Image>();
            line.color = new Color32(169, 176, 189, 66);
            line.raycastTarget = false;
            return line;
        }

        public void ToggleHud()
        {
            SetHudExpanded(!HudExpanded, persist: true);
        }

        public void SetHudExpanded(bool expanded, bool persist)
        {
            preferredHudExpanded = expanded;
            RefreshOverlayState();

            if (!persist)
            {
                return;
            }

            try
            {
                var store = SettingsStore;
                var settings = store.Load();
                settings.HudExpanded = expanded;
                store.Save(settings);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] could not persist the launcher state: " + exception.Message);
            }
        }

        private void ApplySavedHud()
        {
            var settings = LoadSettings();
            ConfigureIdleWallpaper(settings.IdleWallpaper);
            SetLauncherAppearance(settings.LauncherAppearance);
            preferredHudExpanded = settings.HudExpanded;
            var uiMode = settings.UiMode;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if ((uiMode == Settings.DesktopUiMode.MiniDock && !WindowsMiniDock.IsInstalled) ||
                (uiMode == Settings.DesktopUiMode.PgrPanel && !WindowsPgrPanel.IsInstalled))
            {
                uiMode = Settings.DesktopUiMode.Native;
                settings.UiMode = uiMode;
                settings.MiniDockEnabled = false;
                SettingsStore.Save(settings);
            }
#endif
            SetDesktopUiMode(uiMode);
        }

        private static readonly Vector2 TopLeftAnchor = new Vector2(0f, 1f);

        internal static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.layer = parent.gameObject.layer;
            var rect = (RectTransform)gameObject.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            return rect;
        }

        internal static RectTransform CreateStretch(string name, Transform parent, Vector2 offsetMin, Vector2 offsetMax)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.layer = parent.gameObject.layer;
            var rect = (RectTransform)gameObject.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        internal static Text AddText(RectTransform parent, string content, int fontSize, Color color, TextAnchor alignment, Vector2 offsetMin, Vector2 offsetMax, bool stretch = false)
        {
            RectTransform rect;
            if (stretch)
            {
                var gameObject = new GameObject("Label", typeof(RectTransform));
                gameObject.layer = parent.gameObject.layer;
                rect = (RectTransform)gameObject.transform;
                rect.SetParent(parent, false);
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = offsetMin;
                rect.offsetMax = offsetMax;
            }
            else
            {
                // Non stretch layout: offsetMin is (left, top), offsetMax is (width, height).
                rect = CreateRect("Label", parent, TopLeftAnchor, TopLeftAnchor, new Vector2(0f, 1f), new Vector2(offsetMin.x, -offsetMin.y), new Vector2(offsetMax.x, offsetMax.y));
            }

            var text = rect.gameObject.AddComponent<Text>();
            text.font = PlaceholderArt.UiFont;
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(8, fontSize / 3);
            text.resizeTextMaxSize = fontSize;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }
    }
}
