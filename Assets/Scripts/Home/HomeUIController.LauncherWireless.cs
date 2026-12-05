using System;
using System.Threading.Tasks;
using PGRDesktop.Shortcuts;
using UnityEngine;
using UnityEngine.UI;
using RadioKind = PGRDesktop.Shortcuts.WindowsQuickSettings.RadioKind;

namespace PGRDesktop.Home
{
    public sealed partial class HomeUIController
    {
        private sealed class WirelessList
        {
            public WindowsWifiNetworks.NetworkList Wifi;
            public WindowsQuickSettings.BluetoothDevice[] Devices;
        }

        private RectTransform launcherWirelessPage;
        private RectTransform wirelessPasswordPanel;
        private ScrollRect wirelessScroll;
        private Text wirelessTitle, wirelessStatus, wirelessPasswordTitle, wirelessPasswordHint;
        private Button wirelessRefresh, wirelessLocation, wirelessConnect;
        private InputField wirelessPassword;
        private WindowsWifiNetworks.Network passwordNetwork;
        private RadioKind? wirelessKind;
        private RadioKind wirelessAttemptKind;
        private Task<WirelessList> wirelessScan;
        private Task<string> wirelessAttempt;
        private string wirelessNotice;

        private void CreateWirelessPage()
        {
            launcherWirelessPage = LauncherRect(launcherFrame, "LauncherWireless", LauncherRailWidth, 43f, LauncherWidth, LauncherHeight);
            var back = LauncherTileButton(launcherWirelessPage, "WirelessBack", 24f, 24f, 42f, 43f, () => BackFromWireless());
            AddIcon((RectTransform)back.transform, "Icon", "left", 9f, 9f, 24f, LauncherSignal);
            wirelessTitle = AddText(launcherWirelessPage, string.Empty, 31, TextLight, TextAnchor.MiddleLeft,
                new Vector2(74f, 18f), new Vector2(310f, 54f));
            wirelessTitle.fontStyle = FontStyle.Bold;
            CreateLauncherClose(launcherWirelessPage, "CloseWirelessLauncher");
            wirelessStatus = AddText(launcherWirelessPage, string.Empty, 16, LauncherSignal, TextAnchor.MiddleLeft,
                new Vector2(24f, 78f), new Vector2(337f, 43f));
            wirelessRefresh = WirelessButton(launcherWirelessPage, "WirelessRefresh", "刷新", 366f, 82f, 90f, 34f,
                () => ReadWirelessList(scan: true));
            AddDivider(launcherWirelessPage, 24f, 128f, 432f, 1f).color = LauncherRim;
            wirelessScroll = CreateSystemScroll(launcherWirelessPage, "WirelessEntries", 141f, 455f, 0f, 66f);
            AddDivider(launcherWirelessPage, 24f, 617f, 432f, 1f).color = LauncherRim;
            wirelessLocation = WirelessButton(launcherWirelessPage, "WifiLocationSettings", "位置权限", 24f, 632f, 108f, 37f,
                () => OpenSystemUri("ms-settings:privacy-location", "无法打开位置权限设置"));
            WirelessButton(launcherWirelessPage, "WindowsWirelessSettings", "Windows 中管理", 286f, 632f, 170f, 37f,
                () => OpenSystemUri(wirelessKind == RadioKind.WiFi ? "ms-settings:network-wifi" : "ms-settings:bluetooth",
                    "无法打开 Windows 设置"));
            CreatePasswordPanel();
            launcherWirelessPage.gameObject.SetActive(false);
        }

        private void CreatePasswordPanel()
        {
            wirelessPasswordPanel = LauncherRect(launcherWirelessPage, "WifiPasswordPanel", 24f, 418f, 432f, 188f);
            var background = LauncherFill(wirelessPasswordPanel, "Surface", 0f, 0f, 432f, 188f, new Color32(46, 34, 64, 255));
            background.sprite = LauncherRoundSprite.Get(10f);
            background.type = Image.Type.Sliced;
            background.raycastTarget = true;
            wirelessPasswordTitle = AddText(wirelessPasswordPanel, string.Empty, 20, TextLight, TextAnchor.MiddleLeft,
                new Vector2(16f, 8f), new Vector2(400f, 34f));
            wirelessPasswordTitle.supportRichText = false;
            var field = LauncherRect(wirelessPasswordPanel, "WifiPassword", 16f, 54f, 400f, 43f);
            var edge = AddLauncherEdge(field, 2f, LauncherRim, LauncherTile);
            wirelessPassword = field.gameObject.AddComponent<InputField>();
            wirelessPassword.targetGraphic = edge;
            wirelessPassword.textComponent = AddText(field, string.Empty, 18, TextLight, TextAnchor.MiddleLeft,
                new Vector2(11f, 0f), new Vector2(378f, 43f));
            wirelessPassword.placeholder = AddText(field, "输入 Wi-Fi 密码", 18, TextMuted, TextAnchor.MiddleLeft,
                new Vector2(11f, 0f), new Vector2(378f, 43f));
            wirelessPassword.contentType = InputField.ContentType.Password;
            wirelessPassword.characterLimit = 64;
            wirelessPassword.selectionColor = new Color32(171, 124, 228, 169);
            wirelessPasswordHint = AddText(wirelessPasswordPanel, "输入网络密码", 15, TextMuted, TextAnchor.MiddleLeft,
                new Vector2(16f, 100f), new Vector2(398f, 33f));
            WirelessButton(wirelessPasswordPanel, "CancelWifiPassword", "取消", 206f, 135f, 96f, 39f, CloseWirelessPassword);
            wirelessConnect = WirelessButton(wirelessPasswordPanel, "ConnectWifi", "连接", 314f, 135f, 102f, 39f, SubmitWifiPassword);
            wirelessPassword.onValueChanged.AddListener(value =>
            {
                wirelessConnect.interactable = passwordNetwork != null && value.Length != 0;
                wirelessPasswordHint.text = "输入网络密码";
            });
            wirelessPassword.onEndEdit.AddListener(_ =>
            {
                if (!wirelessPassword.wasCanceled && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                    SubmitWifiPassword();
            });
            wirelessPasswordPanel.gameObject.SetActive(false);
        }

        private Button WirelessButton(RectTransform parent, string name, string label,
            float x, float y, float width, float height, Action action)
        {
            var button = LauncherTileButton(parent, name, x, y, width, height, action);
            AddText((RectTransform)button.transform, label, 16, TextLight, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(width, height));
            return button;
        }

        private void OpenWirelessPage(RadioKind kind)
        {
            wirelessKind = kind;
            wirelessNotice = null;
            wirelessTitle.text = kind == RadioKind.WiFi ? "Wi-Fi 网络" : "蓝牙设备";
            launcherSystemPage.gameObject.SetActive(false);
            launcherWirelessPage.gameObject.SetActive(true);
            ReadWirelessList(scan: true);
        }

        private bool BackFromWireless()
        {
            if (!wirelessKind.HasValue) return false;
            if (passwordNetwork != null)
            {
                CloseWirelessPassword();
                return true;
            }
            CloseWirelessPage();
            return true;
        }

        private void CloseWirelessPage()
        {
            if (!wirelessKind.HasValue) return;
            CloseWirelessPassword();
            wirelessKind = null;
            wirelessScan = null;
            launcherWirelessPage.gameObject.SetActive(false);
            launcherSystemPage.gameObject.SetActive(launcherShowsSystem);
        }

        private void ReadWirelessList(bool scan)
        {
            if (!wirelessKind.HasValue || wirelessScan != null) return;
            if (scan) wirelessNotice = null;
            CloseWirelessPassword();
            ClearWirelessRows();
            wirelessLocation.gameObject.SetActive(false);
            if (!CanReadWindowsApps)
            {
                wirelessStatus.text = "此环境无法读取 Windows 设备";
                return;
            }
            var kind = wirelessKind.Value;
            wirelessStatus.text = wirelessAttempt != null && wirelessAttemptKind == kind ? "等待 Windows 响应…" : "正在查找…";
            wirelessRefresh.interactable = false;
            wirelessScroll.verticalNormalizedPosition = 1f;
            wirelessScan = Task.Run(() =>
            {
                try
                {
                    return kind == RadioKind.WiFi
                        ? new WirelessList { Wifi = WindowsWifiNetworks.Read(scan) }
                        : new WirelessList { Devices = WindowsQuickSettings.ReadBluetoothDevices(scan) };
                }
                catch (Exception) { return new WirelessList(); }
            });
        }

        private void UpdateWirelessPage()
        {
            if (wirelessScan != null && wirelessScan.IsCompleted)
            {
                var result = wirelessScan.Result;
                wirelessScan = null;
                PopulateWirelessList(result);
            }
            if (wirelessAttempt != null && wirelessAttempt.IsCompleted)
            {
                var result = wirelessAttempt.Status == TaskStatus.RanToCompletion ? wirelessAttempt.Result : "Windows 操作失败";
                wirelessAttempt = null;
                if (wirelessKind == wirelessAttemptKind)
                {
                    wirelessNotice = result;
                    wirelessStatus.text = wirelessNotice;
                    wirelessScan = null;
                    ReadWirelessList(scan: false);
                }
            }
        }

        private void ClearWirelessRows()
        {
            foreach (Transform child in wirelessScroll.content)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            wirelessScroll.content.anchoredPosition = Vector2.zero;
            wirelessScroll.content.sizeDelta = new Vector2(426f, 0f);
        }

        private void PopulateWirelessList(WirelessList list)
        {
            var index = 0;
            string status;
            if (wirelessKind == RadioKind.WiFi)
            {
                var result = list.Wifi;
                var networks = result?.Items ?? Array.Empty<WindowsWifiNetworks.Network>();
                wirelessLocation.gameObject.SetActive(result?.NeedsLocation == true);
                status = result?.Status ?? (result == null ? "无法读取 Wi-Fi 网络" : "选择要连接的网络");
                foreach (var item in networks)
                {
                    var detail = item.Connected ? "已连接" : item.Signal.HasValue
                        ? (item.Secured ? "加密" : "开放") + " · 信号 " + item.Signal + "%"
                        : "已保存的网络";
                    AddWirelessRow(index++, item.Name, detail, "wifi", item.Connected ? "已连接" : item.CanConnect ? "连接" : "管理",
                        item.Connected ? (Action)null : () => SelectWifi(item));
                }
            }
            else
            {
                var devices = list.Devices ?? Array.Empty<WindowsQuickSettings.BluetoothDevice>();
                status = bluetooth.State == false ? "蓝牙已关闭，请先开启" : list.Devices == null ? "无法读取蓝牙设备" :
                    devices.Length == 0 ? "未找到设备，请让设备进入配对模式" : "选择要连接或配对的设备";
                foreach (var device in devices)
                {
                    var detail = device.Connected ? "已连接" : device.Paired ? "已配对" : "附近设备";
                    var action = device.Connected ? "已连接" : device.Paired
                        ? (device.AudioTarget != null ? "连接" : "管理")
                        : device.CanPair ? "配对" : "管理";
                    AddWirelessRow(index++, device.Name, detail, "bluetooth", action,
                        device.Connected ? (Action)null : () => SelectBluetooth(device));
                }
            }
            wirelessStatus.text = wirelessNotice ?? status;
            wirelessRefresh.interactable = true;
            wirelessScroll.content.sizeDelta = new Vector2(426f, index * 66f);
            wirelessScroll.verticalNormalizedPosition = 1f;
        }

        private void AddWirelessRow(int index, string name, string detail, string icon, string action, Action select)
        {
            var button = LauncherTileButton(wirelessScroll.content, "WirelessEntry" + index, 0f, index * 66f, 426f, 60f, select);
            if (select == null)
            {
                var colors = button.colors;
                colors.disabledColor = LauncherHover;
                button.colors = colors;
                button.interactable = false;
            }
            button.gameObject.AddComponent<LauncherRowFocus>().Scroll = wirelessScroll;
            var row = (RectTransform)button.transform;
            AddIcon(row, "Icon", icon, 15f, 16f, 26f, LauncherSignal);
            var title = AddText(row, name, 19, TextLight, TextAnchor.MiddleLeft, new Vector2(54f, 5f), new Vector2(282f, 27f));
            title.supportRichText = false;
            AddText(row, detail, 14, TextMuted, TextAnchor.MiddleLeft, new Vector2(54f, 32f), new Vector2(280f, 20f));
            AddText(row, action, 15, LauncherSignal, TextAnchor.MiddleRight, new Vector2(345f, 0f), new Vector2(66f, 60f));
        }

        private void SelectWifi(WindowsWifiNetworks.Network item)
        {
            if (wirelessAttempt != null) return;
            if (!item.CanConnect)
            {
                OpenSystemUri("ms-availablenetworks:", "无法打开 Windows 网络列表");
                return;
            }
            if (item.NeedsPassword)
            {
                passwordNetwork = item;
                wirelessScroll.gameObject.SetActive(false);
                wirelessPasswordTitle.text = "连接到 " + item.Name;
                wirelessPasswordHint.text = "输入网络密码";
                wirelessConnect.interactable = false;
                wirelessPasswordPanel.gameObject.SetActive(true);
                wirelessPassword.Select();
                wirelessPassword.ActivateInputField();
                return;
            }
            StartWirelessAttempt(() => WindowsWifiNetworks.Connect(item, string.Empty));
        }

        private void SubmitWifiPassword()
        {
            var item = passwordNetwork;
            if (item == null || wirelessAttempt != null) return;
            var password = wirelessPassword.text;
            if (!WindowsWifiNetworks.IsValidPassword(item, password))
            {
                wirelessPasswordHint.text = "密码格式有误，请检查长度或字符";
                return;
            }
            CloseWirelessPassword();
            StartWirelessAttempt(() => WindowsWifiNetworks.Connect(item, password));
        }

        private void CloseWirelessPassword()
        {
            passwordNetwork = null;
            wirelessPassword.SetTextWithoutNotify(string.Empty);
            wirelessPassword.DeactivateInputField();
            wirelessPasswordPanel.gameObject.SetActive(false);
            wirelessScroll.gameObject.SetActive(true);
        }

        private void SelectBluetooth(WindowsQuickSettings.BluetoothDevice device)
        {
            if (wirelessAttempt != null) return;
            if (device.Paired ? device.AudioTarget == null : !device.CanPair)
            {
                OpenSystemUri("ms-settings:bluetooth", "无法打开 Windows 蓝牙设置");
                return;
            }
            StartWirelessAttempt(() => WindowsQuickSettings.ConnectBluetooth(device));
        }

        private void StartWirelessAttempt(Func<string> action)
        {
            if (!wirelessKind.HasValue || wirelessAttempt != null) return;
            wirelessAttemptKind = wirelessKind.Value;
            wirelessNotice = "等待 Windows 响应…";
            wirelessStatus.text = wirelessNotice;
            wirelessAttempt = Task.Run(action);
        }
    }
}
