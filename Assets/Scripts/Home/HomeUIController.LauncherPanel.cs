using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using PGRDesktop.Settings;
using PGRDesktop.Shortcuts;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    public sealed partial class HomeUIController
    {
        private const float LauncherRailWidth = 98f;
        private const float LauncherFrameHeight = LauncherHeight + 56f;
        private const float RunningWindowStride = 64f;
        private static readonly Color32 LauncherSignal = new Color32(227, 210, 253, 255);
        private static readonly Color32 LauncherTile = new Color32(29, 24, 42, 228);
        private static readonly Color32 LauncherRim = new Color32(209, 184, 242, 111);
        private static readonly Color32 LauncherHover = new Color32(82, 64, 107, 248);
        private static readonly Color32 LauncherAmber = new Color32(255, 212, 132, 255);
        private static readonly CultureInfo LauncherCulture = CultureInfo.GetCultureInfo("zh-CN");

        private sealed class RunningWindowRow
        {
            public WindowsRunningApps.Window Window;
            public RectTransform Rect;
            public Image Icon;
            public Text Title;
        }

        private readonly List<RunningWindowRow> runningWindowRows = new List<RunningWindowRow>();
        private readonly List<Sprite> launcherDiscSprites = new List<Sprite>();
        private RectTransform launcherFrame;
        private RectTransform launcherSystemPage;
        private RectTransform launcherDisc;
        private LauncherDiscMotion launcherDiscMotion;
        private Button closeSystemLauncher;
        private Image launcherPageIcon;
        private Text launcherPageCaption;
        private Text launcherHeaderTime;
        private Text launcherHeaderDate;
        private Text runningWindowsEmpty;
        private ScrollRect runningWindowsScroll;
        private Task<WindowsRunningApps.Window[]> runningWindowsTask;
        internal Func<WindowsRunningApps.Window[]> ReadRunningWindows { get; set; } = WindowsRunningApps.Read;
        private float readRunningWindowsAt;
        private int launcherHeaderMinute = -1;
        private bool launcherShowsSystem;
        private LauncherAppearance launcherAppearance;
        private Image launcherSurface, launcherHeaderStrip, launcherRailBacking, launcherRailRule, launcherHeaderRule;
        private bool launcherPreviewPreviousPage;
        private bool previewingLauncherAppearance;
        private readonly Dictionary<Selectable, Navigation> launcherPreviewNavigation = new Dictionary<Selectable, Navigation>();

        private void CreateLauncherFrame(RectTransform tray, Vector2 corner)
        {
            launcherFrame = CreateRect("LauncherExpanded", tray, corner, corner, new Vector2(0.5f, 1f),
                LauncherRest, new Vector2(LauncherWidth + LauncherRailWidth + 12f, LauncherFrameHeight));
            HudTrayExpanded = launcherFrame.gameObject;
            launcherGroup = launcherFrame.gameObject.AddComponent<CanvasGroup>();
            launcherSurface = launcherFrame.gameObject.AddComponent<Image>();
            launcherSurface.color = new Color32(70, 54, 92, 243);
            launcherGlass = launcherFrame.gameObject.AddComponent<DockGlass>()
                .Configure(launcherSurface, sweepWhenIdle: false, shaderName: "PGRLauncherGlass");
            if (launcherGlass != null)
            {
                launcherSurface.color = Color.white;
            }
            launcherRailBacking = LauncherFill(launcherFrame, "RailBacking", 10f, 43f, LauncherRailWidth - 15f, 690f,
                new Color32(30, 22, 44, 142));
            launcherRailRule = LauncherFill(launcherFrame, "RailRule", LauncherRailWidth, 44f, 2f, 682f,
                new Color32(203, 174, 244, 102));
            launcherHeaderStrip = LauncherFill(launcherFrame, "HeaderStrip", 10f, 10f, LauncherWidth + LauncherRailWidth - 8f, 27f,
                new Color32(227, 207, 247, 230));
            launcherHeaderRule = LauncherFill(launcherFrame, "HeaderRule", 10f, 36f, LauncherWidth + LauncherRailWidth - 8f, 2f, LauncherRim);
            LauncherFill(launcherFrame, "HeaderMark", 19f, 19f, 4f, 9f, new Color32(139, 79, 135, 255));
            var headerInk = new Color32(46, 34, 64, 255);
            launcherHeaderTime = AddText(launcherFrame, string.Empty, 17, headerInk, TextAnchor.MiddleLeft,
                new Vector2(31f, 10f), new Vector2(130f, 27f));
            launcherHeaderDate = AddText(launcherFrame, string.Empty, 17, headerInk, TextAnchor.MiddleRight,
                new Vector2(346f, 10f), new Vector2(222f, 27f));
            launcherPanel = LauncherRect(launcherFrame, "LauncherApplications", LauncherRailWidth, 43f, LauncherWidth, LauncherHeight);
            var clickSurface = launcherPanel.gameObject.AddComponent<Image>();
            clickSurface.color = Color.clear;
            launcherPanel.gameObject.AddComponent<LauncherContextTarget>().Open = OpenLauncherBlankMenu;
            CreateRunningWindowsRail();
            CreateLauncherSystemPage();
        }

        internal void SetLauncherAppearance(LauncherAppearance appearance)
        {
            appearance.Normalize();
            launcherAppearance = appearance;
            var lean = appearance.Tilt * Mathf.Deg2Rad;
            var sideShift = Mathf.Sin(lean);
            // The depth components keep the axes orthogonal in 3D with either tilt direction.
            var depth = Mathf.Sqrt(Mathf.Abs(sideShift));
            var right = new Vector3(1f, 0f, -Mathf.Sign(sideShift) * depth);
            var up = new Vector3(sideShift, Mathf.Cos(lean), depth);
            launcherFrame.localRotation = Quaternion.LookRotation(Vector3.Cross(right, up), up);
            // Restore both projected edge lengths with the same scale on the orthographic canvas.
            launcherFrame.localScale = Vector3.one * (right.magnitude * appearance.SizePercent / 100f);
            UpdateLauncherEntrance();

            var tint = appearance.Tint - (Color)LauncherAppearance.DefaultTint;
            if (launcherGlass != null)
                launcherGlass.SetVector("_TintDelta", new Vector4(tint.r, tint.g, tint.b, 0f));
            else
                launcherSurface.color = TintLauncherColor(new Color32(70, 54, 92, 243), tint, 0.4f);
            launcherHeaderStrip.color = TintLauncherColor(new Color32(227, 207, 247, 230), tint, 0.46f);
            launcherRailBacking.color = TintLauncherColor(new Color32(30, 22, 44, 142), tint, 0.12f);
            launcherRailRule.color = TintLauncherColor(new Color32(203, 174, 244, 102), tint, 0.38f);
            launcherHeaderRule.color = TintLauncherColor(LauncherRim, tint, 0.38f);
            UpdateSystemSwitchColors(wifi);
            UpdateSystemSwitchColors(bluetooth);
            UpdateSystemSwitchColors(outputMute);
        }

        private static Color TintLauncherColor(Color source, Color tint, float amount)
        {
            return new Color(Mathf.Clamp01(source.r + tint.r * amount),
                Mathf.Clamp01(source.g + tint.g * amount), Mathf.Clamp01(source.b + tint.b * amount), source.a);
        }

        internal void PreviewLauncherAppearance(bool show)
        {
            if (previewingLauncherAppearance == show) return;
            previewingLauncherAppearance = show;
            if (show) launcherPreviewPreviousPage = launcherShowsSystem;
            SetLauncherSystemPage(show || launcherPreviewPreviousPage);
            RefreshOverlayState();
            if (show)
            {
                var events = EventSystem.current;
                var selected = events?.currentSelectedGameObject;
                if (selected != null && selected.transform.IsChildOf(launcherFrame))
                    events.SetSelectedGameObject(null);
                foreach (var control in launcherFrame.GetComponentsInChildren<Selectable>(true))
                {
                    launcherPreviewNavigation.Add(control, control.navigation);
                    control.navigation = new Navigation { mode = Navigation.Mode.None };
                }
            }
            else
            {
                foreach (var item in launcherPreviewNavigation)
                    if (item.Key != null) item.Key.navigation = item.Value;
                launcherPreviewNavigation.Clear();
            }
        }

        private Vector2 LauncherPosition(float entranceOffset)
        {
            const float padding = 12f;
            var size = launcherAppearance.SizePercent / 100f;
            var halfWidth = launcherFrame.rect.width * size * 0.5f;
            var lean = launcherAppearance.Tilt * Mathf.Deg2Rad;
            var shift = launcherFrame.rect.height * size * Mathf.Sin(lean);
            var height = launcherFrame.rect.height * size * Mathf.Cos(lean);
            var left = DockMargin - CanvasRoot.rect.width + padding + halfWidth + Mathf.Max(0f, shift);
            var right = DockMargin - padding - halfWidth + Mathf.Min(0f, shift);
            var bottom = height - LauncherTrayBottom + padding;
            var top = CanvasRoot.rect.height - LauncherTrayBottom - padding;
            var x = MoveLauncherAxis(LauncherRest.x, left, right, launcherAppearance.Horizontal);
            var y = MoveLauncherAxis(LauncherRest.y, bottom + entranceOffset, top, launcherAppearance.Vertical);
            return new Vector2(x, y - entranceOffset);
        }

        private static float MoveLauncherAxis(float origin, float min, float max, float offset)
        {
            origin = Mathf.Clamp(origin, min, max);
            return Mathf.Lerp(origin, offset < 0f ? min : max, Mathf.Abs(offset) / 100f);
        }

        private void CreateLauncherDisc(RectTransform tray, Vector2 corner)
        {
            var collapsed = CreateRect("LauncherCollapsed", tray, corner, corner, corner,
                Vector2.zero, new Vector2(76f, 76f));
            HudTrayCollapsed = collapsed.gameObject;
            var target = CreateStretch("ExpandLauncher", collapsed, Vector2.zero, Vector2.zero);
            var center = new Vector2(0.5f, 0.5f);
            launcherDisc = CreateRect("LauncherDisc", target, center, center, center,
                Vector2.zero, new Vector2(70f, 70f));
            launcherDisc.localRotation = Quaternion.Euler(0f, 0f, -24f);
            var glow = AddDiscArt("Glow", "04", 80f, Color.white);
            var reticle = AddDiscArt("Reticle", "03", 72f, LauncherSignal);
            var segments = AddDiscArt("Segments", "02", 63f, Color.white);
            AddDiscArt("Center", "01", 33f, Color.white);

            expandLauncher = AddDesktopButton(target, Color.clear);
            expandLauncher.targetGraphic.color = Color.clear;
            expandLauncher.targetGraphic = segments;
            var colors = expandLauncher.colors;
            colors.normalColor = new Color32(222, 211, 239, 238);
            colors.highlightedColor = LauncherSignal;
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color32(189, 162, 235, 255);
            colors.disabledColor = new Color32(171, 159, 191, 144);
            expandLauncher.colors = colors;
            expandLauncher.onClick.AddListener(ToggleHud);
            launcherDiscMotion = target.gameObject.AddComponent<LauncherDiscMotion>();
            launcherDiscMotion.Configure(launcherDisc, segments, reticle, glow);
        }

        private Image AddDiscArt(string name, string suffix, float size, Color color)
        {
            var center = new Vector2(0.5f, 0.5f);
            var rect = CreateRect(name, launcherDisc, center, center, center, Vector2.zero, new Vector2(size, size));
            var texture = Resources.Load<Texture2D>("HomeUI/UMainBtnChangeIcon" + suffix);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            if (texture != null)
            {
                image.sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), center);
                launcherDiscSprites.Add(image.sprite);
            }
            else if (suffix == "01" || suffix == "02")
            {
                image.sprite = LauncherRoundSprite.Get(size / 2f, outline: suffix == "02");
            }
            else
            {
                image.enabled = false;
            }
            return image;
        }

        private void CreateRunningWindowsRail()
        {
            AddText(launcherFrame, "已打开", 17, LauncherSignal, TextAnchor.MiddleCenter,
                new Vector2(10f, 50f), new Vector2(83f, 31f));
            var viewport = CreateLauncherViewport(launcherFrame, "RunningAppsViewport", 16f, 85f, 71f, 571f);
            var content = LauncherRect(viewport, "RunningAppsContent", 0f, 0f, 71f, 0f);
            runningWindowsScroll = viewport.gameObject.AddComponent<ScrollRect>();
            runningWindowsScroll.viewport = viewport;
            runningWindowsScroll.content = content;
            runningWindowsScroll.horizontal = false;
            runningWindowsScroll.movementType = ScrollRect.MovementType.Clamped;
            runningWindowsScroll.scrollSensitivity = RunningWindowStride;
            runningWindowsEmpty = AddText(launcherFrame, "无窗口", 15, LauncherSignal, TextAnchor.MiddleCenter,
                new Vector2(10f, 88f), new Vector2(83f, 35f));
            var page = LauncherTileButton(launcherFrame, "LauncherPageToggle", 16f, 661f, 71f, 65f,
                () => SetLauncherSystemPage(!launcherShowsSystem));
            var rect = (RectTransform)page.transform;
            launcherPageIcon = AddIcon(rect, "PageIcon", "settings", 23f, 8f, 25f, LauncherAmber);
            launcherPageCaption = AddText(rect, "系统", 16, TextLight, TextAnchor.MiddleCenter,
                new Vector2(0f, 34f), new Vector2(71f, 27f));
        }

        internal void SetLauncherSystemPage(bool show)
        {
            if (launcherShowsSystem == show)
            {
                return;
            }
            CloseLauncherPopup();
            CloseWirelessPage();
            launcherSearch.DeactivateInputField();
            launcherShowsSystem = show;
            launcherPanel.gameObject.SetActive(!show);
            launcherSystemPage.gameObject.SetActive(show);
            launcherPageIcon.sprite = DesktopIcons.Get(show ? "grid" : "settings");
            launcherPageCaption.text = show ? "应用" : "系统";
            RefreshLauncherSystem();
        }

        private void UpdateLauncherFrame()
        {
            var now = DateTime.Now;
            var minute = now.Hour * 60 + now.Minute;
            if (launcherHeaderMinute != minute)
            {
                launcherHeaderMinute = minute;
                launcherHeaderTime.text = now.ToString("HH:mm", LauncherCulture);
                launcherHeaderDate.text = now.ToString("MM/dd  dddd", LauncherCulture);
            }
            if (!previewingLauncherAppearance) UpdateRunningWindows();
        }

        private void UpdateRunningWindows()
        {
            if (runningWindowsTask != null && runningWindowsTask.IsCompleted)
            {
                var task = runningWindowsTask;
                runningWindowsTask = null;
                if (task.Status == TaskStatus.RanToCompletion)
                {
                    RefreshRunningWindows(task.Result);
                }
                else if (task.IsFaulted)
                {
                    runningWindowsEmpty.text = "无法读取";
                    Debug.LogWarning("[PGRDesktop] running windows: " + task.Exception.GetBaseException().Message);
                }
            }
            if (runningWindowsTask == null && CanReadWindowsApps && (Application.isFocused || Application.isBatchMode) &&
                Time.unscaledTime >= readRunningWindowsAt)
            {
                readRunningWindowsAt = Time.unscaledTime + 1.4f;
                runningWindowsTask = Task.Run(ReadRunningWindows);
            }
        }

        private void RefreshRunningWindows(WindowsRunningApps.Window[] windows)
        {
            var found = new Dictionary<IntPtr, WindowsRunningApps.Window>();
            foreach (var window in windows)
            {
                found[window.Handle] = window;
            }
            for (var index = runningWindowRows.Count - 1; index >= 0; index--)
            {
                var row = runningWindowRows[index];
                if (found.TryGetValue(row.Window.Handle, out var window) && row.Window.ProcessId == window.ProcessId)
                {
                    SetRunningWindowRow(row, window);
                    found.Remove(window.Handle);
                    continue;
                }
                row.Rect.gameObject.SetActive(false);
                Destroy(row.Rect.gameObject);
                runningWindowRows.RemoveAt(index);
            }
            foreach (var window in windows)
            {
                if (!found.ContainsKey(window.Handle)) continue;
                var row = new RunningWindowRow();
                var button = LauncherTileButton(runningWindowsScroll.content, "RunningApp_" + window.Handle, 0f, 0f, 71f, 59f, () =>
                {
                    if (!WindowsRunningApps.Activate(row.Window))
                    {
                        readRunningWindowsAt = 0f;
                        ShowMessage("无法切换到该窗口");
                    }
                });
                row.Rect = (RectTransform)button.transform;
                row.Rect.gameObject.AddComponent<LauncherRowFocus>().Scroll = runningWindowsScroll;
                row.Rect.gameObject.AddComponent<LauncherContextTarget>().Open = position =>
                {
                    var windowAtClick = row.Window;
                    ShowLauncherMenu(position, ("关闭窗口", () =>
                    {
                        var requested = WindowsRunningApps.RequestClose(windowAtClick);
                        readRunningWindowsAt = 0f;
                        ShowMessage(requested ? string.Empty : "无法关闭该窗口");
                    }));
                };
                row.Icon = AddIcon(row.Rect, "Icon", "activity", 19f, 5f, 33f, Color.white);
                row.Title = AddText(row.Rect, string.Empty, 13, TextLight, TextAnchor.MiddleCenter,
                    new Vector2(3f, 37f), new Vector2(65f, 20f));
                row.Title.resizeTextForBestFit = false;
                row.Title.supportRichText = false;
                row.Title.horizontalOverflow = HorizontalWrapMode.Overflow;
                SetRunningWindowRow(row, window);
                runningWindowRows.Add(row);
            }
            for (var index = 0; index < runningWindowRows.Count; index++)
            {
                runningWindowRows[index].Rect.anchoredPosition = new Vector2(0f, -index * RunningWindowStride);
            }
            var content = runningWindowsScroll.content;
            content.sizeDelta = new Vector2(content.sizeDelta.x, runningWindowRows.Count * RunningWindowStride);
            var max = Mathf.Max(0f, content.sizeDelta.y - runningWindowsScroll.viewport.rect.height);
            content.anchoredPosition = new Vector2(0f, Mathf.Clamp(content.anchoredPosition.y, 0f, max));
            runningWindowsEmpty.text = runningWindowRows.Count == 0 ? "无窗口" : string.Empty;
        }

        private void SetRunningWindowRow(RunningWindowRow row, WindowsRunningApps.Window window)
        {
            if (row.Window.Title != window.Title)
            {
                var title = window.Title;
                const float textWidth = 63f;
                var settings = row.Title.GetGenerationSettings(Vector2.zero);
                var generator = row.Title.cachedTextGeneratorForLayout;
                var threshold = textWidth * row.Title.pixelsPerUnit;
                var length = Math.Min(18, title.Length);
                var display = length < title.Length ? title.Substring(0, length) + "…" : title;
                while (length > 1 && generator.GetPreferredWidth(display, settings) > threshold)
                {
                    display = title.Substring(0, --length) + "…";
                }
                row.Title.text = display;
            }
            row.Window = window;
            UpdateRunningWindowIcon(row);
        }

        private void UpdateRunningWindowIcon(RunningWindowRow row)
        {
            var path = row.Window.Path;
            Sprite icon = null;
            if (!string.IsNullOrEmpty(path))
            {
                nativeIcons.TryGetValue(path, out icon);
            }
            row.Icon.sprite = icon != null ? icon : DesktopIcons.Get("activity");
            row.Icon.color = icon != null ? Color.white : LauncherSignal;
        }

        private Button CreateLauncherClose(RectTransform parent, string name)
        {
            var button = LauncherTileButton(parent, name, 411f, 23f, 44f, 42f, ToggleHud, Color.clear);
            AddIcon((RectTransform)button.transform, "Close", "close", 11f, 10f, 22f, LauncherSignal);
            return button;
        }

        private static RectTransform CreateLauncherViewport(RectTransform parent, string name, float x, float y, float width, float height)
        {
            var viewport = LauncherRect(parent, name, x, y, width, height);
            viewport.gameObject.AddComponent<Image>().color = Color.white;
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            return viewport;
        }

        private static Image LauncherFill(RectTransform parent, string name, float x, float y, float width, float height, Color color)
        {
            var image = LauncherRect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Button LauncherTileButton(RectTransform parent, string name, float x, float y, float width, float height,
            Action action, Color? background = null)
        {
            var button = LauncherButton(parent, name, x, y, width, height, background ?? LauncherTile, action);
            ((Image)button.targetGraphic).type = Image.Type.Sliced;
            var colors = button.colors;
            colors.highlightedColor = LauncherHover;
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color32(106, 82, 137, 251);
            button.colors = colors;
            return button;
        }
    }
}
