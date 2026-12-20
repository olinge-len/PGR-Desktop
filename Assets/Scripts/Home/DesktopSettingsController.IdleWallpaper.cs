using System;
using System.Globalization;
using System.IO;
using System.Linq;
using PGRDesktop.App;
using PGRDesktop.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    public sealed partial class DesktopSettingsController
    {
        internal event Action<IdleWallpaperSettings> IdleWallpaperSaved;
        internal event Action<IdleWallpaperSettings, IdleWallpaperLibrary, IdleWallpaperItem> IdleWallpaperPreview;

        private RectTransform wallpaperSheet;
        private RectTransform wallpaperItems;
        private ScrollRect wallpaperScroll;
        private IdleWallpaperSettings wallpaperDraft;
        private IdleWallpaperLibrary wallpaperLibrary;
        private Text wallpaperHint, wallpaperStatus;
        private Text wallpaperEnabled, wallpaperFit, wallpaperOrder, wallpaperFps, wallpaperAudio, wallpaperEngine;
        private InputField wallpaperMinutes, wallpaperInterval;
        private Button[] wallpaperTabs;
        private int wallpaperTab;

        private void BuildIdleWallpaperPage()
        {
            var center = new Vector2(.5f, .5f);
            wallpaperSheet = HomeUIController.CreateRect("IdleWallpaperSettings", root, center, center, center,
                Vector2.zero, new Vector2(782, 700));
            HomeUIController.AddFrame(wallpaperSheet, mirror: true);
            var title = Label(wallpaperSheet, "待机壁纸", 30, 27, 15, 285, 42);
            title.fontStyle = FontStyle.Bold;
            Label(wallpaperSheet, "空闲时从大厅切到壁纸 · 点击返回", 16, 28, 57, 465, 25).color = HomeUIController.TextMuted;
            CreateButton(wallpaperSheet, "WallpaperBack", "返回设置", 622, 24, 130, CloseIdleWallpaperPage);
            HomeUIController.AddDivider(wallpaperSheet, 28, 92, 724, 1);

            wallpaperEnabled = WallpaperOption("WallpaperEnabled", 28, 110, 138, () =>
            {
                wallpaperDraft.Disabled = !wallpaperDraft.Disabled;
                RefreshWallpaperLabels();
            });
            Label(wallpaperSheet, "空闲", 18, 185, 110, 48, 42);
            wallpaperMinutes = WallpaperNumber("WallpaperMinutes", 232, 110, 67);
            Label(wallpaperSheet, "分钟后", 18, 310, 110, 70, 42);
            wallpaperFit = WallpaperOption("WallpaperFit", 397, 110, 165, () =>
            {
                wallpaperDraft.Fit = (IdleWallpaperFit)(((int)wallpaperDraft.Fit + 1) % 3);
                RefreshWallpaperLabels();
            });
            wallpaperOrder = WallpaperOption("WallpaperOrder", 580, 110, 172, () =>
            {
                wallpaperDraft.Order = (IdleWallpaperOrder)(((int)wallpaperDraft.Order + 1) % 3);
                RefreshWallpaperLabels();
            });

            Label(wallpaperSheet, "每", 18, 28, 165, 39, 42);
            wallpaperInterval = WallpaperNumber("WallpaperInterval", 65, 165, 75);
            Label(wallpaperSheet, "秒切换", 18, 151, 165, 75, 42);
            wallpaperFps = WallpaperOption("WallpaperFps", 241, 165, 148, () =>
            {
                var options = new[] { 10, 15, 30, 60 };
                wallpaperDraft.FrameRate = options[(Array.IndexOf(options, wallpaperDraft.FrameRate) + 1) % options.Length];
                RefreshWallpaperLabels();
            });
            wallpaperAudio = WallpaperOption("WallpaperAudio", 405, 165, 158, () =>
            {
                wallpaperDraft.PlayVideoAudio = !wallpaperDraft.PlayVideoAudio;
                RefreshWallpaperLabels();
            });
            wallpaperEngine = WallpaperOption("WallpaperEngineScenes", 580, 165, 172, () =>
            {
                wallpaperDraft.AllowEngineScenes = !wallpaperDraft.AllowEngineScenes;
                RefreshWallpaperLabels();
            });
            wallpaperHint = Label(wallpaperSheet, "", 15, 29, 213, 720, 32);
            wallpaperHint.color = HomeUIController.TextMuted;
            wallpaperTabs = new Button[3];
            for (var i = 0; i < wallpaperTabs.Length; i++)
            {
                var tab = i;
                wallpaperTabs[i] = CreateButton(wallpaperSheet, "WallpaperTab" + i,
                    new[] { "内置图库", "本地文件", "Wallpaper Engine" }[i],
                    new[] { 28f, 163f, 298f }[i], 255, i == 2 ? 190 : 122, () =>
                    {
                        wallpaperTab = tab;
                        RenderWallpaperItems();
                    });
            }
            CreateButton(wallpaperSheet, "WallpaperAdd", "选择文件…", 501, 255, 126, AddWallpaperFile);
            CreateButton(wallpaperSheet, "WallpaperRescan", "刷新图库", 640, 255, 112, () =>
            {
                wallpaperLibrary = HomeUIController.SafeWallpaperLibrary();
                RenderWallpaperItems();
            });

            var viewport = HomeUIController.LauncherRect(wallpaperSheet, "WallpaperList", 28, 310, 724, 285);
            var fill = viewport.gameObject.AddComponent<Image>();
            fill.color = new Color32(7, 16, 24, 195);
            viewport.gameObject.AddComponent<RectMask2D>();
            wallpaperItems = HomeUIController.CreateRect("Entries", viewport, Vector2.up, Vector2.one,
                new Vector2(0, 1), Vector2.zero, Vector2.zero);
            wallpaperScroll = viewport.gameObject.AddComponent<ScrollRect>();
            wallpaperScroll.viewport = viewport;
            wallpaperScroll.content = wallpaperItems;
            wallpaperScroll.horizontal = false;
            wallpaperScroll.movementType = ScrollRect.MovementType.Clamped;
            wallpaperScroll.scrollSensitivity = 32;

            wallpaperStatus = Label(wallpaperSheet, "", 16, 28, 603, 725, 29);
            wallpaperStatus.color = HomeUIController.Accent;
            CreateButton(wallpaperSheet, "WallpaperPreview", "预览已选壁纸", 28, 638, 155, () =>
                IdleWallpaperPreview?.Invoke(ReadWallpaperDraft().Copy(), wallpaperLibrary, null));
            CreateButton(wallpaperSheet, "WallpaperSelectPage", "勾选本页", 203, 638, 125, () => SetWallpaperPage(true));
            CreateButton(wallpaperSheet, "WallpaperClearPage", "取消本页", 339, 638, 125, () => SetWallpaperPage(false));
            CreateButton(wallpaperSheet, "WallpaperSave", "保存设置", 612, 638, 140, SaveWallpaper, primary: true);
            wallpaperSheet.gameObject.SetActive(false);
        }

        private Text WallpaperOption(string id, float x, float y, float width, Action change) =>
            CreateButton(wallpaperSheet, id, "", x, y, width, change).GetComponentInChildren<Text>();

        private InputField WallpaperNumber(string id, float x, float y, float width)
        {
            var field = HomeUIController.LauncherRect(wallpaperSheet, id, x, y, width, 42);
            var background = field.gameObject.AddComponent<Image>();
            background.color = HomeUIController.SelectedSurface;
            var input = field.gameObject.AddComponent<InputField>();
            input.targetGraphic = background;
            var value = Label(field, "", 20, 5, 0, width - 10, 42);
            value.alignment = TextAnchor.MiddleCenter;
            input.textComponent = value;
            input.contentType = InputField.ContentType.IntegerNumber;
            input.characterLimit = 4;
            return input;
        }

        private void OpenIdleWallpaperPage()
        {
            wallpaperDraft = StoreFactory().Load().IdleWallpaper.Copy();
            wallpaperLibrary = HomeUIController.SafeWallpaperLibrary();
            wallpaperTab = 0;
            wallpaperMinutes.SetTextWithoutNotify(wallpaperDraft.IdleMinutes.ToString(CultureInfo.InvariantCulture));
            wallpaperInterval.SetTextWithoutNotify(wallpaperDraft.RotateSeconds.ToString(CultureInfo.InvariantCulture));
            wallpaperStatus.text = "";
            settingsSheet.gameObject.SetActive(false);
            wallpaperSheet.gameObject.SetActive(true);
            RenderWallpaperItems();
        }

        private void CloseIdleWallpaperPage()
        {
            wallpaperSheet.gameObject.SetActive(false);
            settingsSheet.gameObject.SetActive(true);
        }

        private void RefreshWallpaperLabels()
        {
            wallpaperEnabled.text = wallpaperDraft.Disabled ? "壁纸：关闭" : "壁纸：开启";
            wallpaperFit.text = new[] { "填充画面", "适应画面", "拉伸画面" }[(int)wallpaperDraft.Fit];
            wallpaperOrder.text = new[] { "顺序轮播", "随机轮播", "固定首张" }[(int)wallpaperDraft.Order];
            wallpaperFps.text = "大厅 " + wallpaperDraft.FrameRate + " FPS";
            wallpaperAudio.text = wallpaperDraft.PlayVideoAudio ? "视频有声" : "视频静音";
            wallpaperEngine.text = wallpaperDraft.AllowEngineScenes ? "允许动态场景" : "仅用场景预览";
            wallpaperInterval.interactable = wallpaperDraft.Order != IdleWallpaperOrder.Fixed;
            wallpaperHint.text = wallpaperTab == 2
                ? "场景壁纸需要打开 Wallpaper Engine，帧率和播放效果沿用该软件设置"
                : "填充会等比放大偏小的图片；休眠、锁屏和 Windows 壁纸设置不受影响";
        }

        private void RenderWallpaperItems()
        {
            for (var i = wallpaperItems.childCount - 1; i >= 0; i--)
            {
                var child = wallpaperItems.GetChild(i);
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            for (var i = 0; i < wallpaperTabs.Length; i++)
                wallpaperTabs[i].interactable = i != wallpaperTab;
            var items = WallpaperPage();
            wallpaperItems.sizeDelta = new Vector2(0, Mathf.Max(285, 12 + items.Length * 52));
            if (items.Length == 0)
            {
                var empty = wallpaperTab == 1 ? "还没有本地文件，点击上方「选择文件…」添加" :
                    "没有找到支持的 Wallpaper Engine 壁纸；下载后可点「刷新图库」";
                Label(wallpaperItems, empty, 18, 18, 12, 684, 48).color = HomeUIController.TextMuted;
            }
            for (var index = 0; index < items.Length; index++)
            {
                var item = items[index];
                var y = 6 + index * 52;
                var selected = item.Selected(wallpaperDraft);
                CreateButton(wallpaperItems, "WallpaperSelect" + index, selected ? "已勾选" : "未勾选", 12, y, 105, () =>
                {
                    SetWallpaperSelected(item, !item.Selected(wallpaperDraft));
                    var position = wallpaperScroll.verticalNormalizedPosition;
                    RenderWallpaperItems();
                    wallpaperScroll.verticalNormalizedPosition = position;
                });
                var start = 134f;
                if (item.Kind == IdleWallpaperKind.BuiltIn)
                {
                    var thumbnail = HomeUIController.LauncherRect(wallpaperItems, "Art" + index, start, y + 3, 64, 36)
                        .gameObject.AddComponent<RawImage>();
                    thumbnail.texture = Resources.Load<Texture2D>(item.Path);
                    thumbnail.raycastTarget = false;
                    start += 78;
                }
                var name = Label(wallpaperItems, item.Title, 18, start, y, 484 - start, 42);
                name.supportRichText = false;
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                var kind = item.Kind == IdleWallpaperKind.Scene ? "场景" : item.Kind == IdleWallpaperKind.Video ? "视频" : "图片";
                Label(wallpaperItems, kind, 15, 491, y, 54, 42).color = HomeUIController.TextMuted;
                CreateButton(wallpaperItems, "WallpaperPreview" + index, "预览", 549, y, 70, () =>
                    IdleWallpaperPreview?.Invoke(ReadWallpaperDraft().Copy(), wallpaperLibrary, item));
                if (!item.Workshop && item.Kind != IdleWallpaperKind.BuiltIn)
                    CreateButton(wallpaperItems, "WallpaperRemove" + index, "移除", 630, y, 73, () =>
                    {
                        wallpaperDraft.LocalFiles = wallpaperDraft.LocalFiles.Where(path => path != item.Path).ToArray();
                        wallpaperDraft.DisabledImages = wallpaperDraft.DisabledImages.Where(key => key != item.Id).ToArray();
                        RenderWallpaperItems();
                    });
            }
            wallpaperScroll.verticalNormalizedPosition = 1f;
            RefreshWallpaperLabels();
            var count = wallpaperLibrary.Entries(wallpaperDraft).Count(item => item.Selected(wallpaperDraft));
            wallpaperStatus.text = $"已勾选 {count} 张 · Wallpaper Engine 图库 {wallpaperLibrary.Workshop.Count} 项";
        }

        private IdleWallpaperItem[] WallpaperPage() => wallpaperLibrary.Entries(wallpaperDraft)
            .Where(item => wallpaperTab == 0 ? item.Kind == IdleWallpaperKind.BuiltIn :
                           wallpaperTab == 1 ? !item.Workshop && item.Kind != IdleWallpaperKind.BuiltIn : item.Workshop)
            .ToArray();

        private void SetWallpaperPage(bool selected)
        {
            foreach (var item in WallpaperPage()) SetWallpaperSelected(item, selected);
            RenderWallpaperItems();
        }

        private void SetWallpaperSelected(IdleWallpaperItem item, bool selected)
        {
            string[] Toggle(string[] list, bool include) => include
                ? list.Append(item.Id).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
                : list.Where(id => !id.Equals(item.Id, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (item.Workshop) wallpaperDraft.WorkshopSelection = Toggle(wallpaperDraft.WorkshopSelection, selected);
            else wallpaperDraft.DisabledImages = Toggle(wallpaperDraft.DisabledImages, !selected);
        }

        private void AddWallpaperFile()
        {
            var paths = WindowsFileDialog.OpenFiles("选择待机壁纸",
                "壁纸图片或视频 (*.png;*.jpg;*.jpeg;*.mp4;*.webm)\0*.png;*.jpg;*.jpeg;*.mp4;*.webm\0\0")
                .Where(path => IdleWallpaperLibrary.TryLocal(path, out _)).Select(Path.GetFullPath).ToArray();
            if (paths.Length == 0) return;
            wallpaperDraft.LocalFiles = wallpaperDraft.LocalFiles.Concat(paths).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var selected = paths.Select(path => "local:" + path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            wallpaperDraft.DisabledImages = wallpaperDraft.DisabledImages.Where(item =>
                !selected.Contains(item)).ToArray();
            wallpaperTab = 1;
            RenderWallpaperItems();
        }

        private IdleWallpaperSettings ReadWallpaperDraft()
        {
            if (int.TryParse(wallpaperMinutes.text, out var minutes)) wallpaperDraft.IdleMinutes = Mathf.Clamp(minutes, 1, 240);
            if (int.TryParse(wallpaperInterval.text, out var seconds)) wallpaperDraft.RotateSeconds = Mathf.Clamp(seconds, 10, 3600);
            wallpaperDraft.Normalize();
            return wallpaperDraft;
        }

        private void SaveWallpaper()
        {
            try
            {
                var store = StoreFactory();
                var all = store.Load();
                all.IdleWallpaper = ReadWallpaperDraft().Copy();
                store.Save(all);
                wallpaperMinutes.SetTextWithoutNotify(all.IdleWallpaper.IdleMinutes.ToString(CultureInfo.InvariantCulture));
                wallpaperInterval.SetTextWithoutNotify(all.IdleWallpaper.RotateSeconds.ToString(CultureInfo.InvariantCulture));
                IdleWallpaperSaved?.Invoke(all.IdleWallpaper);
                wallpaperStatus.text = "已保存待机壁纸设置";
            }
            catch (Exception ex)
            {
                wallpaperStatus.text = "保存失败，请检查设置目录";
                Debug.LogWarning("[PGRDesktop] Could not save idle wallpaper settings: " + ex.Message);
            }
        }
    }
}
