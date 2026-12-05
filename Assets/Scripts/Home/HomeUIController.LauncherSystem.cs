using System;
using System.ComponentModel;
using System.Threading.Tasks;
using PGRDesktop.Shortcuts;
using UnityEngine;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    public sealed partial class HomeUIController
    {
        private sealed class SystemLevel
        {
            public Slider Slider;
            public Text Value;
            public Func<int?, int?> Access;
            public Task<int?> Work;
            public int? Pending;
            public float ReadAt;
            public float WriteAt;
        }

        private sealed class SystemSwitch
        {
            public Button Button;
            public Text Status;
            public Func<bool?, bool?> Access;
            public Task<bool?> Work;
            public string Active;
            public string Inactive;
            public string Label;
            public bool? State;
            public bool? Requested;
            public bool? Writing;
            public float ReadAt;
        }

        private SystemLevel systemVolume;
        private SystemLevel systemBrightness;
        private SystemSwitch wifi;
        private SystemSwitch bluetooth;
        private SystemSwitch outputMute;
        private RectTransform batteryDisplay;
        private Text batteryPercent;
        private float refreshBatteryAt;

        private bool SystemPageVisible => HudExpanded && launcherShowsSystem;

        private void CreateLauncherSystemPage()
        {
            launcherSystemPage = LauncherRect(launcherFrame, "LauncherSystem", LauncherRailWidth, 43f, LauncherWidth, LauncherHeight);
            var title = AddText(launcherSystemPage, "快速设置", 33, TextLight, TextAnchor.MiddleLeft,
                new Vector2(24f, 18f), new Vector2(260f, 54f));
            title.fontStyle = FontStyle.Bold;
            closeSystemLauncher = CreateLauncherClose(launcherSystemPage, "CloseSystemLauncher");

            var tiles = CreateSystemScroll(launcherSystemPage, "SystemTiles", 99f, 237f, 489f, 126f);
            wifi = CreateSystemRadioTile(tiles, WindowsQuickSettings.RadioKind.WiFi, "Wi-Fi", "wifi", 0f);
            bluetooth = CreateSystemRadioTile(tiles, WindowsQuickSettings.RadioKind.Bluetooth, "蓝牙", "bluetooth", 222f);
            CreateSystemAction(tiles, "ScreenClip", "屏幕截图", "选择截图区域", "screenclip", 0f, 126f, "ms-screenclip:");
            CreateSystemAction(tiles, "Cast", "无线投屏", "查找无线显示器", "display", 222f, 126f,
                "ms-settings-connectabledevices:devicediscovery");
            CreateSystemAction(tiles, "NightLight", "夜间模式", "Windows 暖色护眼", "moon", 0f, 252f, "ms-settings:nightlight");
            CreateSystemAction(tiles, "TaskManager", "任务管理器", "查看进程与性能", "activity", 222f, 252f, "taskmgr.exe");
            CreateSystemAction(tiles, "Calculator", "计算器", "打开 Windows 计算器", "grid", 0f, 378f, "calculator:");
            CreateSystemAction(tiles, "Timer", "时钟", "计时器与闹钟", "clock", 222f, 378f, "ms-clock:");
            AddIcon(launcherSystemPage, "ScrollHint", "down", 438f, 343f, 16f, TextMuted);
            AddText(launcherSystemPage, "滚动查看更多", 14, TextMuted, TextAnchor.MiddleRight,
                new Vector2(283f, 337f), new Vector2(149f, 29f));

            systemBrightness = CreateSystemLevel("Brightness", "屏幕亮度", "sun", 369f, WindowsQuickSettings.Brightness);
            systemVolume = CreateSystemLevel("Volume", "系统音量", "speaker", 482f, WindowsQuickSettings.Volume);
            var volumeRow = (RectTransform)systemVolume.Slider.transform.parent;
            var muteButton = LauncherTileButton(volumeRow, "OutputMute", 314f, 9f, 101f, 34f, null);
            var muteText = AddText((RectTransform)muteButton.transform, "静音", 16, TextLight, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(101f, 34f));
            outputMute = ConfigureSystemSwitch(muteButton, muteText, "系统静音", "已静音", "静音",
                value => WindowsQuickSettings.Mute(value));

            AddDivider(launcherSystemPage, 24f, 623f, 432f, 2f).color = LauncherRim;
            batteryDisplay = LauncherRect(launcherSystemPage, "Battery", 24f, 633f, 160f, 36f);
            AddIcon(batteryDisplay, "Icon", "battery", 1f, 7f, 22f, LauncherSignal);
            batteryPercent = AddText(batteryDisplay, string.Empty, 17, TextMuted, TextAnchor.MiddleLeft,
                new Vector2(30f, 0f), new Vector2(110f, 36f));
            batteryDisplay.gameObject.SetActive(false);
            var settings = LauncherTileButton(launcherSystemPage, "WindowsSettings", 300f, 633f, 156f, 36f,
                () => OpenSystemUri("ms-settings:", "无法打开 Windows 设置"), Color.clear);
            var settingsRect = (RectTransform)settings.transform;
            AddText(settingsRect, "Windows 设置", 16, TextMuted, TextAnchor.MiddleRight,
                Vector2.zero, new Vector2(127f, 36f));
            AddIcon(settingsRect, "Icon", "settings", 134f, 8f, 20f, LauncherSignal);
            launcherSystemPage.gameObject.SetActive(false);
            CreateWirelessPage();
        }

        private static ScrollRect CreateSystemScroll(RectTransform parent, string name, float y, float height,
            float contentHeight, float sensitivity)
        {
            var viewport = CreateLauncherViewport(parent, name, 24f, y, 426f, height);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = LauncherRect(viewport, "Content", 0f, 0f, 426f, contentHeight);
            scroll.horizontal = false;
            scroll.inertia = false;
            scroll.scrollSensitivity = sensitivity;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var track = LauncherRect(parent, name + "Scrollbar", 454f, y + 2f, 6f, height - 4f);
            AddLauncherEdge(track, 2f, new Color32(169, 142, 194, 68), Color.clear);
            var thumb = AddLauncherEdge(CreateStretch("Thumb", track, Vector2.zero, Vector2.zero), 2f,
                new Color32(227, 210, 253, 177), Color.clear);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = thumb.rectTransform;
            bar.targetGraphic = thumb;
            bar.direction = Scrollbar.Direction.BottomToTop;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return scroll;
        }

        private SystemSwitch CreateSystemRadioTile(ScrollRect scroll, WindowsQuickSettings.RadioKind kind,
            string label, string icon, float x)
        {
            var tile = LauncherRect(scroll.content, kind.ToString(), x, 0f, 204f, 111f);
            var button = LauncherTileButton(tile, "Toggle", 0f, 0f, 204f, 111f, null);
            button.gameObject.AddComponent<LauncherRowFocus>().Scroll = scroll;
            var rect = (RectTransform)button.transform;
            AddIcon(rect, "Icon", icon, 14f, 12f, 32f, LauncherSignal);
            AddText(rect, label, 19, TextLight, TextAnchor.MiddleLeft,
                new Vector2(16f, 47f), new Vector2(126f, 31f));
            var status = AddText(rect, "读取中", 15, TextMuted, TextAnchor.MiddleLeft,
                new Vector2(16f, 76f), new Vector2(126f, 22f));
            AddDivider(tile, 150f, 18f, 1f, 75f).color = LauncherRim;
            var details = LauncherTileButton(tile, "Details", 152f, 0f, 52f, 111f, () => OpenWirelessPage(kind),
                new Color32(46, 36, 62, 240));
            details.gameObject.AddComponent<LauncherRowFocus>().Scroll = scroll;
            var detailsRect = (RectTransform)details.transform;
            AddIcon(detailsRect, "Chevron", "right", 13f, 34f, 26f, LauncherSignal);
            AddText(detailsRect, "选择", 13, TextMuted, TextAnchor.MiddleCenter,
                new Vector2(2f, 62f), new Vector2(48f, 24f));
            return ConfigureSystemSwitch(button, status, label, "已开启", "已关闭", value => WindowsQuickSettings.Radio(kind, value));
        }

        private void CreateSystemAction(ScrollRect scroll, string name, string label, string detail, string icon,
            float x, float y, string address)
        {
            var button = LauncherTileButton(scroll.content, name, x, y, 204f, 111f,
                () => OpenSystemUri(address, "无法打开" + label));
            button.gameObject.AddComponent<LauncherRowFocus>().Scroll = scroll;
            var rect = (RectTransform)button.transform;
            AddIcon(rect, "Icon", icon, 14f, 12f, 32f, LauncherSignal);
            AddIcon(rect, "Open", "launch", 164f, 19f, 18f, TextMuted);
            AddText(rect, label, 19, TextLight, TextAnchor.MiddleLeft, new Vector2(16f, 47f), new Vector2(172f, 31f));
            AddText(rect, detail, 15, TextMuted, TextAnchor.MiddleLeft, new Vector2(16f, 76f), new Vector2(172f, 22f));
        }

        private static SystemSwitch ConfigureSystemSwitch(Button button, Text status, string label, string active,
            string inactive, Func<bool?, bool?> access)
        {
            var control = new SystemSwitch
            {
                Button = button, Status = status, Label = label, Active = active, Inactive = inactive, Access = access
            };
            button.interactable = false;
            button.onClick.AddListener(() =>
            {
                if (control.State.HasValue && !control.Requested.HasValue && !control.Writing.HasValue)
                {
                    control.Requested = !control.State.Value;
                    control.Status.text = "切换中";
                    button.interactable = false;
                }
            });
            return control;
        }

        private SystemLevel CreateSystemLevel(string name, string label, string icon, float y, Func<int?, int?> access)
        {
            var row = LauncherRect(launcherSystemPage, name, 24f, y, 432f, 98f);
            var card = LauncherFill(row, "Tile", 0f, 0f, 432f, 98f, LauncherTile);
            card.sprite = LauncherRoundSprite.Get(10f);
            card.type = Image.Type.Sliced;
            AddIcon(row, "Icon", icon, 15f, 12f, 25f, LauncherSignal);
            AddText(row, label, 19, TextLight, TextAnchor.MiddleLeft, new Vector2(49f, 4f), new Vector2(148f, 42f));
            var percent = AddText(row, "读取中", 16, TextMuted, TextAnchor.MiddleRight,
                new Vector2(185f, 4f), new Vector2(name == "Volume" ? 110f : 230f, 42f));
            var bounds = LauncherRect(row, "Slider", 17f, 47f, 398f, 40f);
            var slider = bounds.gameObject.AddComponent<Slider>();
            bounds.gameObject.AddComponent<Image>().color = Color.clear;
            var track = LauncherFill(bounds, "Track", 0f, 18f, 398f, 4f, new Color32(168, 154, 189, 92)).rectTransform;
            var fill = CreateStretch("Fill", track, Vector2.zero, Vector2.zero);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = LauncherSignal;
            fillImage.raycastTarget = false;
            var inset = LauncherRect(bounds, "HandleArea", 8f, 12f, 382f, 16f);
            var center = new Vector2(0.5f, 0.5f);
            var handle = CreateRect("Handle", inset, center, center, center, Vector2.zero, new Vector2(16f, 0f));
            var thumb = handle.gameObject.AddComponent<Image>();
            thumb.sprite = LauncherRoundSprite.Get(8f);
            thumb.color = LauncherSignal;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = thumb;
            slider.maxValue = 100f;
            slider.wholeNumbers = true;
            slider.interactable = false;
            var level = new SystemLevel { Slider = slider, Value = percent, Access = access };
            slider.onValueChanged.AddListener(value =>
            {
                level.Pending = (int)value;
                level.WriteAt = Time.unscaledTime + 0.10f;
                level.Value.text = value + "%";
            });
            return level;
        }

        private void RefreshLauncherSystem()
        {
            systemVolume.ReadAt = systemBrightness.ReadAt = outputMute.ReadAt =
                wifi.ReadAt = bluetooth.ReadAt = refreshBatteryAt = 0f;
        }

        private void UpdateLauncherSystem()
        {
            var time = Time.unscaledTime;
            var scan = SystemPageVisible && (Application.isFocused || Application.isBatchMode);
            UpdateSystemLevel(systemVolume, time, scan && outputMute.Work == null && !outputMute.Requested.HasValue, 0.9f,
                outputMute.Work != null || outputMute.Requested.HasValue);
            UpdateSystemLevel(systemBrightness, time, scan, 12f);
            UpdateSystemSwitch(outputMute, time, scan && !systemVolume.Pending.HasValue, 0.9f, systemVolume.Work != null);
            UpdateSystemSwitch(wifi, time, scan, 10f);
            UpdateSystemSwitch(bluetooth, time, scan, 10f);
            UpdateWirelessPage();
            if (scan && CanReadWindowsApps && time >= refreshBatteryAt)
            {
                var battery = WindowsQuickSettings.BatteryPercent();
                batteryDisplay.gameObject.SetActive(battery.HasValue);
                batteryPercent.text = battery + "%";
                refreshBatteryAt = time + 15f;
            }
        }

        private void UpdateSystemSwitch(SystemSwitch control, float time, bool scan, float interval, bool wait = false)
        {
            if (control.Work != null)
            {
                if (!control.Work.IsCompleted) return;
                var state = SystemResult(control.Work);
                control.Work = null;
                var rejected = control.Writing.HasValue && control.Writing != state;
                if (rejected)
                {
                    if (SystemPageVisible) ShowMessage(control.Label + "切换失败");
                }
                else if (control.Writing.HasValue && SystemPageVisible)
                {
                    ShowMessage(string.Empty);
                }
                control.State = state ?? (rejected ? control.State : null);
                control.Writing = null;
                control.ReadAt = rejected ? time + 1f : time + interval;
                if (!control.Requested.HasValue)
                {
                    control.Status.text = control.State.HasValue ? (control.State.Value ? control.Active : control.Inactive) : "不可用";
                    UpdateSystemSwitchColors(control);
                    control.Button.interactable = control.State.HasValue;
                }
            }
            if (wait || (!control.Requested.HasValue && (!scan || time < control.ReadAt))) return;
            if (!CanReadWindowsApps)
            {
                control.Status.text = "不可用";
                control.ReadAt = float.PositiveInfinity;
                return;
            }
            var target = control.Requested;
            control.Requested = null;
            control.Writing = target;
            control.Work = Task.Run(() => control.Access(target));
        }

        private void UpdateSystemSwitchColors(SystemSwitch control)
        {
            var active = control.State == true;
            var tint = launcherAppearance.Tint - (Color)PGRDesktop.Settings.LauncherAppearance.DefaultTint;
            var colors = control.Button.colors;
            colors.normalColor = TintLauncherColor(active ? new Color32(109, 80, 144, 247) : LauncherTile,
                tint, active ? 0.34f : 0.09f);
            colors.highlightedColor = TintLauncherColor(active ? new Color32(125, 94, 161, 255) : LauncherHover, tint, 0.22f);
            colors.selectedColor = colors.highlightedColor;
            if (!colors.Equals(control.Button.colors)) control.Button.colors = colors;
        }

        private void UpdateSystemLevel(SystemLevel level, float time, bool scan, float interval, bool wait = false)
        {
            if (level.Work != null)
            {
                if (!level.Work.IsCompleted) return;
                var value = SystemResult(level.Work);
                level.Work = null;
                if (!level.Pending.HasValue)
                {
                    level.Slider.interactable = value.HasValue;
                    level.Slider.SetValueWithoutNotify(value.GetValueOrDefault());
                    level.Value.text = value.HasValue ? value + "%" : "此设备不可调";
                }
                level.ReadAt = time + interval;
            }
            if (wait) return;
            if (level.Pending.HasValue && time >= level.WriteAt)
            {
                var target = level.Pending;
                level.Pending = null;
                level.Work = Task.Run(() => level.Access(target));
                if (level == systemVolume) outputMute.ReadAt = 0f;
            }
            else if (!level.Pending.HasValue && scan && time >= level.ReadAt)
            {
                if (CanReadWindowsApps)
                {
                    level.Work = Task.Run(() => level.Access(null));
                }
                else
                {
                    level.Value.text = "此设备不可调";
                    level.ReadAt = float.PositiveInfinity;
                }
            }
        }

        private static T? SystemResult<T>(Task<T?> task) where T : struct
        {
            if (task.IsFaulted)
            {
                Debug.LogWarning("[PGRDesktop] system setting: " + task.Exception.GetBaseException().Message);
            }
            return task.Status == TaskStatus.RanToCompletion ? task.Result : null;
        }

        private void OpenSystemUri(string address, string failureMessage)
        {
            if (!CanReadWindowsApps) return;
            try
            {
                using (System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(address) { UseShellExecute = true })) { }
            }
            catch (Win32Exception)
            {
                ShowMessage(failureMessage);
            }
        }
    }
}
