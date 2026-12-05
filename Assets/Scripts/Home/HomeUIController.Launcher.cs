using System;
using System.Collections.Generic;
using System.Linq;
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
        private const float LauncherWidth = 480f;
        private const float LauncherHeight = 690f;
        private const float LauncherRowHeight = 49f;
        private const float LauncherCategoryHeight = 36f;
        private const int MaxLauncherPins = 3;
        private const float LauncherTrayBottom = 48f;
        private static readonly Vector2 LauncherRest = new Vector2(-330f, 817f);
        private static readonly string[] LauncherCategoryLabels =
        {
            "自动分类", "高效工作", "实用程序与工具", "创造力", "开发人员工具", "娱乐", "游戏", "辅助功能", "其他"
        };

        private sealed class LauncherCategoryHeading
        {
            public RectTransform Rect;
            public Text Label;
            public Text Count;
            public Image Chevron;
            public string Id;
            public bool Custom;
            public int ItemCount;
        }

        private sealed class LauncherEntry
        {
            public ShortcutDefinition Definition;
            public string NativeIconPath;
            public string CategoryId;
            public ShortcutButton Row;
            public Image PinGlyph;
            public ShortcutButton Card;
        }

        private readonly Dictionary<string, StartMenuApp> discoveredApps =
            new Dictionary<string, StartMenuApp>(StringComparer.Ordinal);
        private readonly Dictionary<string, LauncherEntry> launcherEntries =
            new Dictionary<string, LauncherEntry>(StringComparer.Ordinal);
        private readonly List<LauncherEntry> visibleApps = new List<LauncherEntry>();
        private readonly List<LauncherEntry> renderedPins = new List<LauncherEntry>();
        private readonly Dictionary<string, Sprite> nativeIcons =
            new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        private Button expandLauncher;
        private Button collapseLauncher;
        private RectTransform launcherPanel;
        private CanvasGroup launcherGroup;
        private Material launcherGlass;
        private LauncherBackdrop launcherBackdrop;
        private ScrollRect launcherScroll;
        private RectTransform launcherPins;
        private InputField launcherSearch;
        private Text launcherCount;
        private Text launcherEmpty;
        private Text launcherPinHint;
        private RectTransform launcherTabLine;
        private Text[] launcherTabLabels;
        private readonly List<LauncherCategoryHeading> launcherCategoryHeadings = new List<LauncherCategoryHeading>();
        private readonly Dictionary<string, LauncherCategoryHeading> launcherCategories =
            new Dictionary<string, LauncherCategoryHeading>(StringComparer.Ordinal);
        private string expandedLauncherCategory;
        private string[] launcherPinnedIds = Array.Empty<string>();
        private Task<StartMenuApp[]> discoverAppsTask;
        private Task<Color32[]> iconTask;
        private string loadingIconPath;
        private int launcherTab = 1;
        private float launcherOpenedAt;

        private static bool CanReadWindowsApps => Application.platform == RuntimePlatform.WindowsPlayer ||
            Application.platform == RuntimePlatform.WindowsEditor;

        private void CreateLauncher()
        {
            var corner = new Vector2(1f, 0f);
            var tray = CreateRect("Launcher", CanvasRoot, corner, corner, corner,
                new Vector2(-DockMargin, LauncherTrayBottom), Vector2.zero);
            HudExtension = tray.gameObject;

            CreateLauncherFrame(tray, corner);

            var title = AddText(launcherPanel, "应用", 33, TextLight, TextAnchor.MiddleLeft,
                new Vector2(24f, 18f), new Vector2(220f, 54f));
            title.fontStyle = FontStyle.Bold;
            var management = LauncherTileButton(launcherPanel, "CreateCategory", 342f, 23f, 63f, 42f,
                () => OpenCategoryNameDialog(null), Color.clear);
            AddText((RectTransform)management.transform, "+ 类别", 18, TextMuted, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(63f, 42f));
            collapseLauncher = CreateLauncherClose(launcherPanel, "CloseLauncher");
            CreateLauncherSearch();
            AddText(launcherPanel, "已固定", 18, TextMuted, TextAnchor.MiddleLeft,
                new Vector2(24f, 143f), new Vector2(140f, 31f));
            launcherPins = LauncherRect(launcherPanel, "PinnedApps", 24f, 182f, 432f, 87f);
            launcherPinHint = AddText(launcherPins, "点击应用右侧的图钉即可固定", 17, TextMuted, TextAnchor.MiddleLeft,
                Vector2.zero, new Vector2(432f, 87f));
            CreateLauncherTabs();
            CreateLauncherList();
            AddDivider(launcherPanel, 24f, 631f, 432f, 2f).color = LauncherRim;
            launcherCount = AddText(launcherPanel, string.Empty, 18, TextMuted, TextAnchor.MiddleLeft,
                new Vector2(24f, 637f), new Vector2(432f, 35f));
            CreateLauncherPopups();

            CreateLauncherDisc(tray, corner);
        }

        private void CreateLauncherSearch()
        {
            var search = LauncherRect(launcherPanel, "LauncherSearch", 24f, 82f, 432f, 52f);
            AddLauncherEdge(search, 2f, LauncherRim, LauncherTile);
            launcherSearch = search.gameObject.AddComponent<InputField>();
            launcherSearch.targetGraphic = search.GetComponent<Image>();
            launcherSearch.lineType = InputField.LineType.SingleLine;
            launcherSearch.characterLimit = 96;
            launcherSearch.selectionColor = new Color32(171, 124, 228, 169);
            var colors = launcherSearch.colors;
            colors.normalColor = launcherSearch.targetGraphic.color;
            colors.highlightedColor = new Color32(221, 194, 248, 178);
            colors.selectedColor = LauncherSignal;
            launcherSearch.colors = colors;
            AddIcon(search, "Search", "search", 12f, 16f, 20f, TextMuted);
            var textBounds = new Vector2(40f, 0f);
            var textSize = new Vector2(346f, 52f);
            launcherSearch.textComponent = AddText(search, string.Empty, 20, TextLight, TextAnchor.MiddleLeft, textBounds, textSize);
            launcherSearch.textComponent.resizeTextForBestFit = false;
            launcherSearch.placeholder = AddText(search, "搜索应用", 20, TextMuted, TextAnchor.MiddleLeft, textBounds, textSize);
            var key = LauncherRect(search, "SearchKey", 391f, 12f, 26f, 27f);
            AddLauncherEdge(key, 2f, LauncherRim, Color.clear, false);
            AddText(key, "/", 15, TextMuted, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(26f, 27f));
            launcherSearch.onValueChanged.AddListener(_ => FilterLauncher(resetScroll: true));
            launcherSearch.onEndEdit.AddListener(value =>
            {
                if (HudExpanded && !launcherSearch.wasCanceled && !string.IsNullOrWhiteSpace(value) &&
                    (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) && visibleApps.Count > 0)
                {
                    HandleShortcut(visibleApps[0].Definition.Id);
                }
            });
        }

        private void CreateLauncherTabs()
        {
            var labels = new[] { "全部", "类别", "文件夹" };
            launcherTabLabels = new Text[labels.Length];
            for (var index = 0; index < labels.Length; index++)
            {
                var tab = index;
                var width = index == 2 ? 74f : 56f;
                var button = LauncherTileButton(launcherPanel, "LauncherTab" + index, 20f + index * 63f, 280f,
                    width, 43f, () =>
                    {
                        launcherTab = tab;
                        FilterLauncher(resetScroll: true);
                    }, Color.clear);
                launcherTabLabels[index] = AddText((RectTransform)button.transform, labels[index], 18,
                    TextMuted, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(width, 43f));
            }
            AddDivider(launcherPanel, 24f, 324f, 432f, 2f).color = LauncherRim;
            launcherTabLine = AddDivider(launcherPanel, 36f, 323f, 22f, 2f).rectTransform;
            launcherTabLine.GetComponent<Image>().color = LauncherAmber;
        }

        private void CreateLauncherList()
        {
            var viewport = CreateLauncherViewport(launcherPanel, "LauncherViewport", 24f, 332f, 421f, 294f);
            var content = LauncherRect(viewport, "LauncherEntries", 0f, 0f, 421f, 0f);
            launcherScroll = viewport.gameObject.AddComponent<ScrollRect>();
            launcherScroll.viewport = viewport;
            launcherScroll.content = content;
            launcherScroll.horizontal = false;
            launcherScroll.scrollSensitivity = LauncherRowHeight;
            launcherScroll.movementType = ScrollRect.MovementType.Clamped;
            var track = LauncherRect(launcherPanel, "LauncherScrollbar", 448f, 335f, 8f, 288f);
            AddLauncherEdge(track, 2f, new Color32(169, 142, 194, 68), Color.clear);
            var handle = CreateStretch("Thumb", track, Vector2.zero, Vector2.zero);
            var thumb = AddLauncherEdge(handle, 2f, new Color32(227, 210, 253, 177), Color.clear);
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle;
            bar.targetGraphic = thumb;
            bar.direction = Scrollbar.Direction.BottomToTop;
            launcherScroll.verticalScrollbar = bar;
            launcherScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            launcherEmpty = AddText(launcherPanel, string.Empty, 20, TextMuted, TextAnchor.MiddleCenter,
                new Vector2(24f, 332f), new Vector2(432f, 294f));
        }

        private void RefreshLauncherCategories(UserSettings settings)
        {
            for (var index = 1; index < LauncherCategoryLabels.Length; index++)
            {
                var id = ((LauncherCategory)index).ToString();
                var name = settings.LauncherCategories.FirstOrDefault(category => category?.Id == id)?.Name;
                SetLauncherCategory(id, string.IsNullOrWhiteSpace(name) ? LauncherCategoryLabels[index] : name, false,
                    "LauncherCategory" + (index - 1));
            }
            var customIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var category in settings.LauncherCategories)
            {
                if (category?.Id != null && category.Id.StartsWith("custom-", StringComparison.Ordinal) &&
                    !string.IsNullOrWhiteSpace(category.Name) && customIds.Add(category.Id))
                {
                    SetLauncherCategory(category.Id, category.Name, true, "LauncherCategory_" + category.Id);
                }
            }
            foreach (var heading in launcherCategoryHeadings.Where(heading => heading.Custom && !customIds.Contains(heading.Id)).ToArray())
            {
                launcherCategoryHeadings.Remove(heading);
                launcherCategories.Remove(heading.Id);
                heading.Rect.gameObject.SetActive(false);
                Destroy(heading.Rect.gameObject);
            }
        }

        private void SetLauncherCategory(string id, string name, bool custom, string objectName)
        {
            if (!launcherCategories.TryGetValue(id, out var category))
            {
                var button = LauncherTileButton(launcherScroll.content, objectName, 0f, 0f, 421f, LauncherCategoryHeight,
                    () => ToggleLauncherCategory(id), new Color32(30, 23, 45, 202));
                var heading = (RectTransform)button.transform;
                heading.gameObject.AddComponent<LauncherContextTarget>().Open = position => OpenLauncherCategoryMenu(id, position);
                heading.gameObject.AddComponent<LauncherRowFocus>().Scroll = launcherScroll;
                var label = AddText(heading, name, 18, TextLight, TextAnchor.MiddleLeft,
                    new Vector2(11f, 0f), new Vector2(296f, LauncherCategoryHeight));
                var count = AddText(heading, string.Empty, 16, TextMuted, TextAnchor.MiddleRight,
                    new Vector2(315f, 0f), new Vector2(70f, LauncherCategoryHeight));
                var chevron = AddIcon(heading, "Chevron", "right", 393f, 9f, 18f, TextMuted);
                AddDivider(heading, 10f, LauncherCategoryHeight - 2f, 401f, 2f).color = new Color32(226, 191, 248, 42);
                category = new LauncherCategoryHeading { Id = id, Rect = heading, Label = label, Count = count, Chevron = chevron, Custom = custom };
                launcherCategories.Add(id, category);
                launcherCategoryHeadings.Add(category);
            }
            category.Label.text = name;
        }

        private void ToggleLauncherCategory(string category)
        {
            expandedLauncherCategory = expandedLauncherCategory == category ? null : category;
            FilterLauncher(resetScroll: false);

            if (expandedLauncherCategory != category)
            {
                return;
            }

            var heading = launcherCategories[category];
            var top = -heading.Rect.anchoredPosition.y;
            var viewport = launcherScroll.viewport.rect.height;
            var offset = launcherScroll.content.anchoredPosition.y;
            var firstRows = Mathf.Min(visibleApps.Count, 2) * LauncherRowHeight;
            var next = Mathf.Clamp(offset, top + LauncherCategoryHeight + firstRows - viewport, top);
            var max = Mathf.Max(0f, launcherScroll.content.rect.height - viewport);
            launcherScroll.content.anchoredPosition = new Vector2(0f, Mathf.Clamp(next, 0f, max));
        }

        private void RefreshShortcutLabels(bool resetScroll = true)
        {
            var settings = LoadSettings();
            RefreshLauncherCategories(settings);
            launcherPinnedIds = settings.LauncherPinnedIds;
            var definitions = discoveredApps.ToDictionary(pair => pair.Key, pair => pair.Value.Shortcut, StringComparer.Ordinal);
            var configuredTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var definition in settings.Shortcuts)
            {
                if (definition.Id == MembersId || definition.Id == SettingsId)
                {
                    continue;
                }
                definitions[definition.Id] = definition;
                if (definition.HasTarget() && definition.ActionType == ShortcutActionType.Application &&
                    string.IsNullOrWhiteSpace(definition.Arguments) && !definition.Id.StartsWith("start:", StringComparison.Ordinal))
                {
                    configuredTargets.Add(GetLauncherIconPath(definition));
                }
            }

            foreach (var id in launcherEntries.Keys.Where(id => !definitions.ContainsKey(id)).ToArray())
            {
                var entry = launcherEntries[id];
                entry.Row.gameObject.SetActive(false);
                Destroy(entry.Row.gameObject);
                if (entry.Card != null)
                {
                    entry.Card.gameObject.SetActive(false);
                    Destroy(entry.Card.gameObject);
                }
                shortcuts.Remove(id);
                launcherEntries.Remove(id);
            }

            foreach (var definition in definitions.Values)
            {
                if (!launcherEntries.TryGetValue(definition.Id, out var entry))
                {
                    entry = new LauncherEntry();
                    entry.Row = CreateLauncherEntry(launcherScroll.content, definition, card: false, out var glyph);
                    entry.PinGlyph = glyph;
                    launcherEntries.Add(definition.Id, entry);
                    shortcuts.Add(definition.Id, entry.Row);
                }
                entry.Definition = definition;
                entry.NativeIconPath = GetLauncherIconPath(definition);
                discoveredApps.TryGetValue(definition.Id, out var discovered);
                entry.CategoryId = !string.IsNullOrEmpty(definition.LauncherCategoryId) && launcherCategories.ContainsKey(definition.LauncherCategoryId)
                    ? definition.LauncherCategoryId : WindowsLauncherCatalog.Categorize(definition, discovered).ToString();
                entry.Row.SetLabel(definition.DisplayName);
                ApplyLauncherIcon(entry);
                if (discovered?.Shortcut == definition && (configuredTargets.Contains(entry.NativeIconPath) ||
                    (configuredTargets.Contains(discovered.Executable) && (string.IsNullOrEmpty(discovered.Arguments) ||
                    (discovered.Executable.Equals(DefaultShortcuts.TaskManagerPath(), StringComparison.OrdinalIgnoreCase) &&
                    discovered.Arguments == "/7")))) &&
                    !launcherPinnedIds.Contains(definition.Id))
                {
                    entry.Definition = definition.Clone();
                    entry.Definition.Enabled = false;
                }
            }

            RefreshLauncherPins();
            FilterLauncher(resetScroll);
        }

        private ShortcutButton CreateLauncherEntry(RectTransform parent, ShortcutDefinition definition, bool card, out Image pinGlyph)
        {
            var width = card ? 137f : 421f;
            var height = card ? 87f : LauncherRowHeight;
            var id = definition.Id;
            var button = LauncherTileButton(parent, (card ? "Pinned_" : "Shortcut_") + id, 0f, 0f, width, height,
                null, card ? LauncherTile : new Color32(26, 20, 36, 146));
            var rect = (RectTransform)button.transform;
            if (card)
            {
                var border = CreateStretch("CardRim", rect, Vector2.zero, Vector2.zero);
                AddLauncherEdge(border, 2f, LauncherRim, Color.clear, false);
                LauncherFill(rect, "CaptionBand", 1f, 54f, width - 2f, 32f, new Color32(65, 49, 86, 234));
            }
            else
            {
                rect.gameObject.AddComponent<LauncherRowFocus>().Scroll = launcherScroll;
            }
            var label = AddText(rect, definition.DisplayName, card ? 16 : 20, TextLight,
                card ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft,
                new Vector2(card ? 4f : 52f, card ? 54f : 0f),
                new Vector2(card ? 129f : 319f, card ? 25f : height));
            label.resizeTextMinSize = 13;
            var size = card ? 36f : 29f;
            var type = definition.Id == TasksId ? "activity" : definition.ActionType == ShortcutActionType.Folder ||
                definition.Id == ShopId ? "folder" : definition.ActionType == ShortcutActionType.File ? "document" : "launch";
            AddIcon(rect, "Icon", type, card ? (width - size) * 0.5f : 10f, card ? 12f : (height - size) * 0.5f,
                size, TextMuted);
            var pinButton = LauncherTileButton(rect, card ? "Unpin" : "TogglePin", width - 38f, card ? 3f : 5f,
                35f, 35f, () => ToggleLauncherPin(id), Color.clear);
            rect.gameObject.AddComponent<LauncherContextTarget>().Open = position => OpenLauncherAppMenu(id, position);
            pinButton.gameObject.AddComponent<LauncherContextTarget>().Open = position => OpenLauncherAppMenu(id, position);
            pinGlyph = AddIcon((RectTransform)pinButton.transform, "Pin", "pin", 8f, 8f, 18f, TextMuted);
            var shortcut = rect.gameObject.AddComponent<ShortcutButton>();
            shortcut.Initialize(id, definition.DisplayName, HandleShortcut);
            return shortcut;
        }

        private void RefreshLauncherPins()
        {
            foreach (var entry in renderedPins)
            {
                entry.Card.gameObject.SetActive(false);
            }
            renderedPins.Clear();
            foreach (var id in launcherPinnedIds.Where(id => !string.IsNullOrEmpty(id)).Distinct())
            {
                if (!launcherEntries.TryGetValue(id, out var entry) || !IsVisibleLauncherEntry(entry))
                {
                    continue;
                }
                if (entry.Card == null)
                {
                    entry.Card = CreateLauncherEntry(launcherPins, entry.Definition, card: true, out var pinGlyph);
                    pinGlyph.color = new Color32(166, 202, 214, 140);
                }
                entry.Card.SetLabel(entry.Definition.DisplayName);
                entry.Card.RectTransform.anchoredPosition = new Vector2(renderedPins.Count * 147.5f, 0f);
                entry.Card.gameObject.SetActive(true);
                ApplyLauncherIcon(entry);
                renderedPins.Add(entry);
                if (renderedPins.Count == MaxLauncherPins)
                {
                    break;
                }
            }
            launcherPinHint.gameObject.SetActive(renderedPins.Count == 0);
        }

        private static bool IsVisibleLauncherEntry(LauncherEntry entry)
        {
            return entry.Definition.Enabled && entry.Definition.HasTarget() && entry.Definition.ActionType != ShortcutActionType.Internal;
        }

        private void ToggleLauncherPin(string id)
        {
            try
            {
                var store = SettingsStore;
                var settings = store.Load();
                var pins = settings.LauncherPinnedIds.Where(pin => !string.IsNullOrEmpty(pin)).Distinct().ToList();
                if (!pins.Remove(id))
                {
                    if (renderedPins.Count >= MaxLauncherPins)
                    {
                        launcherCount.text = "最多固定 3 项，请先取消一个";
                        return;
                    }
                    // Keep room for discoverable pins if a previously pinned application is missing.
                    pins.RemoveAll(pin => !launcherEntries.TryGetValue(pin, out var entry) || !IsVisibleLauncherEntry(entry));
                    pins.Add(id);
                }
                settings.LauncherPinnedIds = pins.ToArray();
                store.Save(settings);
                launcherPinnedIds = settings.LauncherPinnedIds;
                RefreshLauncherPins();
                FilterLauncher(resetScroll: false);
            }
            catch (Exception exception)
            {
                launcherCount.text = "无法保存固定应用";
                Debug.LogWarning("[PGRDesktop] could not save launcher pins: " + exception.Message);
            }
        }

        private void FilterLauncher(bool resetScroll)
        {
            var query = launcherSearch.text.Trim();
            var pins = new HashSet<string>(renderedPins.Select(entry => entry.Definition.Id), StringComparer.Ordinal);
            var groupByCategory = launcherTab == 1 && query.Length == 0;
            foreach (var heading in launcherCategoryHeadings)
            {
                heading.ItemCount = 0;
            }
            visibleApps.Clear();
            var count = 0;
            foreach (var entry in launcherEntries.Values)
            {
                var definition = entry.Definition;
                var isPinned = pins.Contains(definition.Id);
                entry.PinGlyph.color = isPinned ? Accent : new Color32(161, 193, 205, 162);
                var matches = IsVisibleLauncherEntry(entry) &&
                    (launcherTab != 2 || definition.ActionType == ShortcutActionType.Folder) &&
                    (query.Length == 0 || (definition.DisplayName ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0);
                if (matches)
                {
                    count++;
                }
                var listed = matches && (groupByCategory || !isPinned || query.Length > 0 || launcherTab == 2);
                if (groupByCategory && listed)
                {
                    launcherCategories[entry.CategoryId].ItemCount++;
                }
                var show = listed && (!groupByCategory || entry.CategoryId == expandedLauncherCategory);
                entry.Row.gameObject.SetActive(show);
                if (show)
                {
                    visibleApps.Add(entry);
                }
            }
            visibleApps.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Definition.DisplayName, b.Definition.DisplayName));

            var height = 0f;
            foreach (var heading in launcherCategoryHeadings)
            {
                var show = groupByCategory;
                heading.Rect.gameObject.SetActive(show);
                if (!show)
                {
                    continue;
                }
                var expanded = expandedLauncherCategory == heading.Id;
                heading.Rect.anchoredPosition = new Vector2(0f, -height);
                heading.Count.text = heading.ItemCount.ToString();
                heading.Chevron.sprite = DesktopIcons.Get(expanded ? "down" : "right");
                height += LauncherCategoryHeight;
                if (expanded)
                {
                    height = PositionLauncherRows(height);
                }
            }
            if (!groupByCategory)
            {
                height = PositionLauncherRows(height);
            }
            launcherScroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            launcherScroll.StopMovement();
            var max = Mathf.Max(0f, launcherScroll.content.rect.height - launcherScroll.viewport.rect.height);
            var offset = resetScroll ? 0f : Mathf.Clamp(launcherScroll.content.anchoredPosition.y, 0f, max);
            launcherScroll.content.anchoredPosition = new Vector2(0f, offset);
            launcherScroll.verticalScrollbar.gameObject.SetActive(max > 0f);
            for (var index = 0; index < launcherTabLabels.Length; index++)
            {
                launcherTabLabels[index].color = index == launcherTab ? TextLight : TextMuted;
            }
            launcherTabLine.anchoredPosition = new Vector2(36f + launcherTab * 63f + (launcherTab == 2 ? 9f : 0f), -323f);
            launcherCount.text = discoverAppsTask != null ? "正在读取应用…" : launcherTab == 2 ? count + " 个文件夹" : count + " 项";
            launcherEmpty.text = height > 0f || (count > 0 && launcherTab != 2 && query.Length == 0)
                ? string.Empty : discoverAppsTask != null ? string.Empty : "没有匹配的应用或快捷方式";
        }

        private float PositionLauncherRows(float height)
        {
            foreach (var entry in visibleApps)
            {
                entry.Row.RectTransform.anchoredPosition = new Vector2(0f, -height);
                height += LauncherRowHeight;
            }
            return height;
        }

        private void ApplyHudVisibility(bool expanded)
        {
            var wasExpanded = HudExpanded;
            HudExpanded = expanded;
            HudTrayExpanded.SetActive(expanded);
            if (wasExpanded == expanded)
            {
                return;
            }

            launcherDiscMotion.SetExpanded(expanded);
            if (expanded)
            {
                launcherOpenedAt = Time.unscaledTime;
                readRunningWindowsAt = 0f;
                UpdateLauncherEntrance();
                if (launcherGlass != null && UsingRealStage && Camera.main != null && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    if (launcherBackdrop == null)
                    {
                        launcherBackdrop = Camera.main.gameObject.AddComponent<LauncherBackdrop>();
                    }
                    launcherBackdrop.SetSurface(launcherGlass);
                }
                if (discoverAppsTask == null && CanReadWindowsApps)
                {
                    DiscoverLauncherApps(LoadSettings().LauncherPinnedIds);
                }
                RefreshShortcutLabels();
            }
            else
            {
                CloseLauncherPopup();
                CloseWirelessPage();
                if (!preferredHudExpanded)
                {
                    expandedLauncherCategory = null;
                    launcherSearch.SetTextWithoutNotify(string.Empty);
                    SetLauncherSystemPage(false);
                }
                if (launcherBackdrop != null)
                {
                    launcherBackdrop.SetSurface(null);
                }
                var events = EventSystem.current;
                var selected = events != null ? events.currentSelectedGameObject : null;
                if (selected != null && selected.transform.IsChildOf(launcherFrame))
                {
                    launcherSearch.DeactivateInputField();
                    events.SetSelectedGameObject(miniDockEnabled ? null : expandLauncher.gameObject);
                }
            }
        }

        private void UpdateLauncher()
        {
            if (discoverAppsTask != null && discoverAppsTask.IsCompleted)
            {
                var task = discoverAppsTask;
                discoverAppsTask = null;
                if (task.Status == TaskStatus.RanToCompletion)
                {
                    discoveredApps.Clear();
                    foreach (var app in task.Result)
                    {
                        discoveredApps[app.Shortcut.Id] = app;
                    }
                    RefreshShortcutLabels(resetScroll: false);
                }
                else if (task.Exception != null)
                {
                    Debug.LogWarning("[PGRDesktop] could not read the Start menu: " + task.Exception.GetBaseException().Message);
                    FilterLauncher(resetScroll: false);
                }
            }

            FinishLauncherIcon();
            UpdateLauncherSystem();
            if (!HudExpanded)
            {
                return;
            }
            UpdateLauncherEntrance();
            UpdateLauncherFrame();
            if (!launcherShowsSystem && !launcherSearch.isFocused && Input.GetKeyDown(KeyCode.Slash))
            {
                launcherSearch.Select();
                launcherSearch.ActivateInputField();
            }

            if (iconTask == null && CanReadWindowsApps)
            {
                var railTop = runningWindowsScroll.content.anchoredPosition.y;
                var railBottom = railTop + runningWindowsScroll.viewport.rect.height;
                foreach (var row in runningWindowRows)
                {
                    var topOfRow = -row.Rect.anchoredPosition.y;
                    if (topOfRow + RunningWindowStride >= railTop && topOfRow <= railBottom &&
                        QueueLauncherIcon(row.Window.Path))
                    {
                        return;
                    }
                }
                if (launcherShowsSystem)
                {
                    return;
                }
                var top = launcherScroll.content.anchoredPosition.y - LauncherRowHeight;
                var bottom = launcherScroll.content.anchoredPosition.y + launcherScroll.viewport.rect.height + LauncherRowHeight;
                var inViewport = visibleApps.SkipWhile(entry => -entry.Row.RectTransform.anchoredPosition.y < top)
                    .TakeWhile(entry => -entry.Row.RectTransform.anchoredPosition.y < bottom);
                foreach (var entry in renderedPins.Concat(inViewport))
                {
                    var definition = entry.Definition;
                    var path = entry.NativeIconPath;
                    if (IconLoader.Load(definition.IconPath) == null && QueueLauncherIcon(path))
                    {
                        break;
                    }
                }
            }
        }

        private bool QueueLauncherIcon(string path)
        {
            if (string.IsNullOrEmpty(path) || nativeIcons.ContainsKey(path))
            {
                return false;
            }
            loadingIconPath = path;
            iconTask = Task.Run(() => WindowsLauncherApps.ReadIcon(path));
            return true;
        }

        private void DiscoverLauncherApps(string[] pinned)
        {
            if (discoverAppsTask == null && CanReadWindowsApps)
            {
                discoverAppsTask = Task.Run(() => WindowsLauncherApps.Discover(pinned));
            }
        }

        private void UpdateLauncherEntrance()
        {
            var elapsed = Mathf.Clamp01((Time.unscaledTime - launcherOpenedAt) / 0.22f);
            var progress = 1f - Mathf.Pow(1f - elapsed, 3f);
            launcherGroup.alpha = Mathf.Lerp(0.48f, 1f, progress);
            launcherFrame.anchoredPosition = LauncherPosition(13f * (1f - progress));
        }

        private void FinishLauncherIcon()
        {
            if (iconTask == null || !iconTask.IsCompleted)
            {
                return;
            }
            Sprite sprite = null;
            if (iconTask.Status == TaskStatus.RanToCompletion && iconTask.Result != null)
            {
                var size = WindowsLauncherApps.IconSize;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                texture.SetPixels32(iconTask.Result);
                texture.Apply(false, true);
                sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            }
            else if (iconTask.Exception != null)
            {
                Debug.LogWarning("[PGRDesktop] could not read a shortcut icon: " + iconTask.Exception.GetBaseException().Message);
            }
            var path = loadingIconPath;
            nativeIcons[path] = sprite;
            iconTask = null;
            foreach (var entry in launcherEntries.Values)
            {
                if (string.Equals(path, entry.NativeIconPath, StringComparison.OrdinalIgnoreCase))
                {
                    ApplyLauncherIcon(entry);
                }
            }
            foreach (var row in runningWindowRows)
            {
                if (string.Equals(path, row.Window.Path, StringComparison.OrdinalIgnoreCase))
                {
                    UpdateRunningWindowIcon(row);
                }
            }
        }

        private static string GetLauncherIconPath(ShortcutDefinition definition)
        {
            return definition.ActionType != ShortcutActionType.Web && definition.ActionType != ShortcutActionType.Internal &&
                definition.HasTarget() && WindowsShortcutExecutor.TryGetLocalPath(definition.Target, out var path) ? path : null;
        }

        private void ApplyLauncherIcon(LauncherEntry entry)
        {
            var icon = IconLoader.Load(entry.Definition.IconPath);
            var path = entry.NativeIconPath;
            if (icon == null && !string.IsNullOrEmpty(path))
            {
                nativeIcons.TryGetValue(path, out icon);
            }
            entry.Row.SetIcon(icon);
            if (entry.Card != null)
            {
                entry.Card.SetIcon(icon);
            }
        }

        private void ReleaseLauncher()
        {
            foreach (var sprite in launcherDiscSprites)
            {
                Destroy(sprite);
            }
            if (launcherBackdrop != null)
            {
                launcherBackdrop.SetSurface(null);
                Destroy(launcherBackdrop);
            }
            foreach (var icon in nativeIcons.Values)
            {
                if (icon != null)
                {
                    Destroy(icon.texture);
                    Destroy(icon);
                }
            }
        }

        internal static RectTransform LauncherRect(RectTransform parent, string name, float x, float y, float width, float height)
        {
            return CreateRect(name, parent, TopLeftAnchor, TopLeftAnchor, TopLeftAnchor,
                new Vector2(x, -y), new Vector2(width, height));
        }

        internal static Button LauncherButton(RectTransform parent, string name, float x, float y, float width, float height,
            Color background, Action action = null)
        {
            var rect = LauncherRect(parent, name, x, y, width, height);
            var button = AddDesktopButton(rect, background);
            button.targetGraphic.GetComponent<Image>().sprite = LauncherRoundSprite.Get(10f);
            var colors = button.colors;
            colors.highlightedColor = new Color32(79, 119, 138, 102);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color32(107, 155, 171, 144);
            colors.fadeDuration = 0.11f;
            button.colors = colors;
            if (action != null)
            {
                button.onClick.AddListener(() => action());
            }
            return button;
        }

        internal static Image AddLauncherEdge(RectTransform rect, float radius, Color line, Color fill, bool raycast = true)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = LauncherRoundSprite.Get(radius, outline: true);
            image.type = Image.Type.Sliced;
            image.color = line;
            image.raycastTarget = raycast;
            if (fill.a > 0f)
            {
                var inside = CreateStretch("Fill", rect, new Vector2(1f, 1f), new Vector2(-1f, -1f));
                var inner = inside.gameObject.AddComponent<Image>();
                inner.sprite = LauncherRoundSprite.Get(radius);
                inner.type = Image.Type.Sliced;
                inner.color = fill;
                inner.raycastTarget = false;
            }
            return image;
        }
    }
}

