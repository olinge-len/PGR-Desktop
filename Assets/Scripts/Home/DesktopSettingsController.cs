using System;
using System.Linq;
using PGRDesktop.App;
using PGRDesktop.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    /// <summary>Edits the desktop's display, audio, picture and startup preferences.</summary>
    public sealed partial class DesktopSettingsController : MonoBehaviour
    {
        private static readonly Vector2Int[] PresetResolutions =
        {
            new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080),
            new Vector2Int(2560, 1440), new Vector2Int(3840, 2160)
        };

        private RectTransform root;
        private RectTransform settingsSheet;
        private Image settingsBackdrop;
        private Text displayMode;
        private Text resolution;
        private Text desktopLayout;
        private Button nativeDockSettings;
        private Text returnHotkey;
        private Text volume;
        private Text mute;
        private Text message;
        private Button startupButton;
        private Text startupState;
        private Slider volumeSlider;
        private Vector2Int[] resolutions;
        private int resolutionIndex;
        private float savedAudio;
        private bool fullScreen;
        private bool muted;
        private bool miniDockEnabled;
        private bool savedMiniDockEnabled;

        public bool IsOpen => root != null && root.gameObject.activeSelf;
        public Button CloseButton { get; private set; }
        internal Button SaveButton { get; private set; }
        internal Button ModeButton { get; private set; }
        internal Button ResolutionButton { get; private set; }
        internal Button LayoutButton { get; private set; }
        internal Button MuteButton { get; private set; }
        internal Slider VolumeSlider => volumeSlider;
        internal Vector2Int Resolution => resolutions[resolutionIndex];
        internal Func<SettingsStore> StoreFactory { get; set; }
        internal StagePostFx StageGrading { get; set; }
        public event Action Closed;
        internal event Action<bool> LayoutSaved;
        internal event Action NativeDockSettingsRequested;
        internal event Action<LauncherAppearance> LauncherAppearanceChanged;
        internal event Action<bool> LauncherPreviewChanged;

        internal void Build(RectTransform canvas)
        {
            root = HomeUIController.CreateStretch("DesktopSettings", canvas, Vector2.zero, Vector2.zero);
            settingsBackdrop = root.gameObject.AddComponent<Image>();
            var center = new Vector2(0.5f, 0.5f);
            var sheet = settingsSheet = HomeUIController.CreateRect("SettingsSheet", root, center, center, center,
                Vector2.zero, new Vector2(632f, 521f));
            HomeUIController.AddFrame(sheet, mirror: true);
            var title = Label(sheet, "桌面设置", 30, 27f, 12f, 215f, 41f);
            title.fontStyle = FontStyle.Bold;
            Label(sheet, $"{Application.version} {ReleaseInfo.ChannelLabel} · {ReleaseInfo.Author}",
                15, 29f, 50f, 218f, 18f).color = HomeUIController.TextMuted;
            CreateButton(sheet, "OpenLauncherAppearance", "启动器外观", 255f, 20f, 136f, OpenLauncherAppearance);
            var filters = CreateButton(sheet, "OpenFilters", "画面滤镜", 403f, 20f, 132f, OpenFilterPage);
            filters.interactable = StageGrading != null;
            CloseButton = HomeUIController.LauncherButton(sheet, "CloseSettings", 555f, 21f, 48f, 38f, Color.clear, Close);
            HomeUIController.AddIcon((RectTransform)CloseButton.transform, "Close", "close", 13f, 8f, 22f, HomeUIController.TextMuted);
            HomeUIController.AddDivider(sheet, 28f, 73f, 576f, 1f);

            Label(sheet, "显示", 19, 28f, 85f, 100f, 32f).color = HomeUIController.Accent;
            Label(sheet, "窗口模式", 21, 28f, 124f, 300f, 42f);
            ModeButton = CreateButton(sheet, "WindowMode", "", 420f, 124f, 184f, ToggleFullScreen);
            displayMode = ModeButton.GetComponentInChildren<Text>();
            Label(sheet, "分辨率", 21, 28f, 175f, 300f, 42f);
            ResolutionButton = CreateButton(sheet, "Resolution", "", 420f, 175f, 184f, CycleResolution);
            resolution = ResolutionButton.GetComponentInChildren<Text>();
            HomeUIController.AddIcon((RectTransform)ResolutionButton.transform, "Next", "right", 156f, 12f, 18f, HomeUIController.TextMuted);
            Label(sheet, "桌面布局", 21, 28f, 222f, 140f, 30f);
            returnHotkey = Label(sheet, "Ctrl + Alt + P 返回桌面", 15, 28f, 251f, 198f, 21f);
            returnHotkey.color = HomeUIController.TextMuted;
            nativeDockSettings = CreateButton(sheet, "OpenMiniDockSettings", "MiniDock 设置", 242f, 226f, 162f,
                () => NativeDockSettingsRequested?.Invoke());
            LayoutButton = CreateButton(sheet, "DesktopLayout", "", 420f, 226f, 184f, ToggleDesktopLayout);
            desktopLayout = LayoutButton.GetComponentInChildren<Text>();
            HomeUIController.AddIcon((RectTransform)LayoutButton.transform, "Next", "right", 156f, 12f, 18f, HomeUIController.TextMuted);
            HomeUIController.AddDivider(sheet, 28f, 284f, 576f, 1f);

            Label(sheet, "声音", 19, 28f, 297f, 100f, 32f).color = HomeUIController.Accent;
            Label(sheet, "音量", 21, 28f, 335f, 110f, 42f);
            volume = Label(sheet, "", 19, 399f, 335f, 70f, 42f);
            volume.alignment = TextAnchor.MiddleRight;
            MuteButton = CreateButton(sheet, "Mute", "", 484f, 335f, 120f, ToggleMute);
            mute = MuteButton.GetComponentInChildren<Text>();
            CreateVolumeSlider(sheet);

            HomeUIController.AddDivider(sheet, 28f, 389f, 576f, 1f);
            Label(sheet, "开机自启动", 21, 28f, 397f, 190f, 27f);
            Label(sheet, "登录 Windows 后自动打开 · 切换即时生效", 15, 28f, 423f, 380f, 23f).color = HomeUIController.TextMuted;
            startupButton = CreateButton(sheet, "StartupToggle", "", 420f, 403f, 184f, ToggleStartup);
            startupState = startupButton.GetComponentInChildren<Text>();

            var quit = CreateButton(sheet, "QuitDesktop", "退出桌面", 28f, 463f, 132f, () => AppShell.Instance?.Quit());
            quit.GetComponentInChildren<Text>().color = new Color32(242, 183, 184, 255);
            message = Label(sheet, "", 17, 174f, 463f, 296f, 42f);
            message.color = HomeUIController.Accent;
            SaveButton = CreateButton(sheet, "SaveSettings", "保存", 484f, 463f, 120f, Save, primary: true);
            BuildFilterPage();
            BuildLauncherAppearancePage();
            ShowFilterPage(false);
            root.gameObject.SetActive(false);
        }

        public void Open()
        {
            var settings = StoreFactory().Load();
            fullScreen = settings.FullScreen;
            miniDockEnabled = savedMiniDockEnabled = settings.MiniDockEnabled;
            muted = settings.Muted;
            savedAudio = settings.Muted ? 0f : settings.AudioVolume;
            volumeSlider.SetValueWithoutNotify(Mathf.RoundToInt(settings.AudioVolume * 100f));
            var selected = new Vector2Int(settings.Width, settings.Height);
            var monitor = new Vector2Int(Display.main.systemWidth, Display.main.systemHeight);
            resolutions = PresetResolutions.Append(monitor)
                .Where(size => size.x >= UserSettings.MinWindowWidth && size.y >= UserSettings.MinWindowHeight &&
                    size.x <= monitor.x && size.y <= monitor.y)
                .Append(selected).Distinct().OrderBy(size => size.x).ThenBy(size => size.y).ToArray();
            resolutionIndex = Array.IndexOf(resolutions, selected);
            message.text = string.Empty;
            savedFilter = settings.DesktopFilter;
            filterMessage.text = string.Empty;
            SetFilterDraft(savedFilter);
            savedLauncherAppearance = settings.LauncherAppearance;
            SetLauncherDraft(savedLauncherAppearance);
            ShowFilterPage(false);
            RefreshLabels();
            RefreshStartupState();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
        }

        public void Close()
        {
            if (IsOpen)
            {
                AudioListener.volume = savedAudio;
                SetFilterDraft(savedFilter);
                if (launcherAppearanceSheet.gameObject.activeSelf)
                    CloseLauncherAppearance();
                root.gameObject.SetActive(false);
                Closed?.Invoke();
            }
        }

        private void Save()
        {
            try
            {
                var store = StoreFactory();
                var settings = store.Load();
                settings.FullScreen = fullScreen;
                settings.Width = Resolution.x;
                settings.Height = Resolution.y;
                settings.AudioVolume = volumeSlider.value / 100f;
                settings.Muted = muted;
                settings.MiniDockEnabled = miniDockEnabled;
                store.Save(settings);
                savedMiniDockEnabled = miniDockEnabled;
                RuntimeSettings.ApplyAudio(settings);
                savedAudio = AudioListener.volume;
                AppShell.ApplyDisplaySettings(settings);
                LayoutSaved?.Invoke(miniDockEnabled);
                RefreshLabels();
                message.text = "已保存";
            }
            catch (Exception exception)
            {
                message.text = "保存失败";
                Debug.LogWarning("[PGRDesktop] could not save desktop settings: " + exception.Message);
            }
        }

        private void ToggleFullScreen()
        {
            fullScreen = !fullScreen;
            RefreshLabels();
        }

        private void CycleResolution()
        {
            resolutionIndex = (resolutionIndex + 1) % resolutions.Length;
            RefreshLabels();
        }

        private void ToggleDesktopLayout()
        {
            miniDockEnabled = !miniDockEnabled;
            RefreshLabels();
        }

        private void ToggleMute()
        {
            muted = !muted;
            PreviewAudio();
        }

        private void RefreshStartupState()
        {
            startupButton.interactable = false;
            startupState.color = HomeUIController.TextMuted;
            startupState.text = "不可用";
            if (!WindowsStartup.IsSupported)
                return;

            try
            {
                ShowStartupState(WindowsStartup.IsEnabled());
            }
            catch (Exception exception)
            {
                startupState.text = "无法读取";
                Debug.LogWarning("[PGRDesktop] could not read startup setting: " + exception.Message);
            }
        }

        private void ToggleStartup()
        {
            if (!startupButton.interactable)
                return;

            try
            {
                var enabled = !WindowsStartup.IsEnabled();
                WindowsStartup.SetEnabled(enabled);
                ShowStartupState(enabled);
                message.text = enabled ? "开机自启动已开启" : "开机自启动已关闭";
            }
            catch (Exception exception)
            {
                message.text = "无法更改开机自启动";
                Debug.LogWarning("[PGRDesktop] could not update startup setting: " + exception.Message);
            }
        }

        private void ShowStartupState(bool enabled)
        {
            startupButton.interactable = true;
            startupState.text = enabled ? "已开启" : "已关闭";
            startupState.color = enabled ? HomeUIController.Accent : HomeUIController.TextLight;
        }

        private void PreviewAudio()
        {
            AudioListener.volume = muted ? 0f : volumeSlider.value / 100f;
            RefreshLabels();
        }

        private void RefreshLabels()
        {
            displayMode.text = fullScreen ? "全屏" : "窗口";
            resolution.text = Resolution.x + " × " + Resolution.y;
            desktopLayout.text = miniDockEnabled ? "MiniDock" : "经典布局";
            returnHotkey.gameObject.SetActive(miniDockEnabled);
            nativeDockSettings.gameObject.SetActive(miniDockEnabled);
            nativeDockSettings.interactable = savedMiniDockEnabled;
            volume.text = Mathf.RoundToInt(volumeSlider.value) + "%";
            mute.text = muted ? "取消静音" : "静音";
            message.text = string.Empty;
        }

        private void CreateVolumeSlider(RectTransform sheet)
        {
            var sliderRect = HomeUIController.LauncherRect(sheet, "VolumeSlider", 124f, 335f, 260f, 42f);
            sliderRect.gameObject.AddComponent<Image>().color = Color.clear;
            var track = HomeUIController.LauncherRect(sliderRect, "Track", 8f, 19f, 244f, 5f);
            HomeUIController.AddLauncherEdge(track, 3f, new Color32(112, 157, 174, 105), Color.clear, false);
            var handleArea = HomeUIController.CreateStretch("HandleArea", sliderRect, new Vector2(8f, 0f), new Vector2(-8f, 0f));
            var anchor = new Vector2(0f, 0.5f);
            var handle = HomeUIController.CreateRect("Thumb", handleArea, anchor, anchor, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(16f, 16f));
            var image = handle.gameObject.AddComponent<Image>();
            image.sprite = LauncherRoundSprite.Get(8f);
            image.color = HomeUIController.Accent;
            volumeSlider = sliderRect.gameObject.AddComponent<Slider>();
            volumeSlider.handleRect = handle;
            volumeSlider.targetGraphic = image;
            volumeSlider.maxValue = 100f;
            volumeSlider.wholeNumbers = true;
            volumeSlider.onValueChanged.AddListener(_ => PreviewAudio());
        }

        private static Button CreateButton(RectTransform parent, string name, string label, float x, float y, float width,
            Action action, bool primary = false)
        {
            var button = HomeUIController.LauncherButton(parent, name, x, y, width, 42f,
                primary ? HomeUIController.Accent : HomeUIController.SelectedSurface, action);
            var text = Label((RectTransform)button.transform, label, 20, 0f, 0f, width, 42f);
            text.alignment = TextAnchor.MiddleCenter;
            if (primary)
            {
                text.color = new Color32(9, 27, 34, 255);
            }
            return button;
        }

        private static Text Label(RectTransform parent, string label, int size, float x, float y, float width, float height)
        {
            return HomeUIController.AddText(parent, label, size, HomeUIController.TextLight, TextAnchor.MiddleLeft,
                new Vector2(x, y), new Vector2(width, height));
        }
    }
}

