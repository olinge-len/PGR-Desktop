using System;
using System.IO;
using System.Linq;
using PGRDesktop.App;
using PGRDesktop.Settings;
using PGRDesktop.Shortcuts;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    public sealed partial class HomeUIController
    {
        private RectTransform launcherMenuLayer;
        private RectTransform launcherMenu;
        private RectTransform categoryNameLayer;
        private Text categoryNameTitle;
        private Text categoryNameError;
        private InputField categoryNameInput;
        private string editingCategoryId;
        private Selectable launcherPopupReturnFocus;

        internal Func<string> ChooseLauncherFile { get; set; } = () => WindowsFileDialog.OpenFile(
            "选择快捷方式或应用", "快捷方式与应用\0*.lnk;*.exe\0", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            preserveShortcut: true);

        private void CreateLauncherPopups()
        {
            launcherMenuLayer = CreateLauncherPopupLayer("LauncherContextLayer", Color.clear);
            launcherMenu = LauncherRect(launcherMenuLayer, "LauncherContextMenu", 0f, 0f, 218f, 0f);
            AddLauncherEdge(launcherMenu, 12f, new Color32(127, 176, 195, 155), new Color32(15, 31, 42, 255));
            launcherMenuLayer.gameObject.SetActive(false);

            categoryNameLayer = CreateLauncherPopupLayer("LauncherCategoryName", new Color32(5, 9, 15, 130));
            var center = new Vector2(0.5f, 0.5f);
            var dialog = CreateRect("NameDialog", categoryNameLayer, center, center, center, Vector2.zero, new Vector2(440f, 206f));
            AddLauncherEdge(dialog, 14f, new Color32(127, 176, 195, 155), new Color32(15, 31, 42, 255));
            categoryNameTitle = AddText(dialog, string.Empty, 24, TextLight, TextAnchor.MiddleLeft,
                new Vector2(20f, 13f), new Vector2(400f, 40f));
            categoryNameTitle.fontStyle = FontStyle.Bold;
            var field = LauncherRect(dialog, "CategoryNameInput", 20f, 61f, 400f, 43f);
            AddLauncherEdge(field, 8f, new Color32(138, 177, 194, 155), new Color32(7, 21, 32, 244));
            categoryNameInput = field.gameObject.AddComponent<InputField>();
            categoryNameInput.targetGraphic = field.GetComponent<Image>();
            categoryNameInput.characterLimit = 24;
            categoryNameInput.textComponent = AddText(field, string.Empty, 20, TextLight, TextAnchor.MiddleLeft,
                new Vector2(12f, 0f), new Vector2(376f, 43f));
            categoryNameInput.textComponent.resizeTextForBestFit = false;
            categoryNameInput.placeholder = AddText(field, "类别名称", 20, TextMuted, TextAnchor.MiddleLeft,
                new Vector2(12f, 0f), new Vector2(376f, 43f));
            categoryNameInput.onEndEdit.AddListener(_ =>
            {
                if (categoryNameLayer.gameObject.activeSelf && !categoryNameInput.wasCanceled &&
                    (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
                {
                    SaveCategoryName();
                }
            });
            categoryNameError = AddText(dialog, string.Empty, 16, Accent, TextAnchor.MiddleLeft,
                new Vector2(20f, 107f), new Vector2(400f, 31f));
            CreatePopupButton(dialog, "Cancel", "取消", 20f, 146f, 98f, () => CloseLauncherPopup());
            CreatePopupButton(dialog, "Confirm", "保存", 322f, 146f, 98f, SaveCategoryName);
            categoryNameLayer.gameObject.SetActive(false);
        }

        private RectTransform CreateLauncherPopupLayer(string name, Color tint)
        {
            var layer = CreateStretch(name, CanvasRoot, Vector2.zero, Vector2.zero);
            var dismiss = layer.gameObject.AddComponent<Image>();
            dismiss.color = tint;
            var button = layer.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => CloseLauncherPopup());
            layer.gameObject.AddComponent<LauncherContextTarget>().Open = _ => CloseLauncherPopup();
            return layer;
        }

        private void OpenLauncherBlankMenu(Vector2 position)
        {
            if (categoryNameLayer.gameObject.activeSelf)
            {
                return;
            }
            ShowLauncherMenu(position, ("新增类别", () => OpenCategoryNameDialog(null)));
        }

        private void OpenLauncherCategoryMenu(string id, Vector2 position)
        {
            ShowLauncherMenu(position, ("新增软件…", () => AddLauncherShortcut(id)),
                ("重命名类别…", () => OpenCategoryNameDialog(id)));
        }

        private void OpenLauncherAppMenu(string id, Vector2 position)
        {
            ShowLauncherMenu(position, ("打开", () => HandleShortcut(id)),
                ("移除快捷方式", () => RemoveLauncherShortcut(id)));
        }

        private void ShowLauncherMenu(Vector2 position, params (string label, Action run)[] actions)
        {
            if (!HudExpanded)
            {
                return;
            }
            if (!launcherMenuLayer.gameObject.activeSelf)
            {
                RememberLauncherFocus();
            }
            foreach (Transform item in launcherMenu)
            {
                if (item.GetComponent<Button>() != null)
                {
                    item.gameObject.SetActive(false);
                    Destroy(item.gameObject);
                }
            }
            const float row = 40f;
            const float padding = 5f;
            var size = new Vector2(218f, row * actions.Length + padding * 2f);
            launcherMenu.sizeDelta = size;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(CanvasRoot, position, Canvas.worldCamera, out var pointer);
            var bounds = CanvasRoot.rect;
            var x = Mathf.Clamp(pointer.x, bounds.xMin + 6f, bounds.xMax - size.x - 6f);
            var y = Mathf.Clamp(pointer.y, bounds.yMin + size.y + 6f, bounds.yMax - 6f);
            launcherMenu.anchoredPosition = new Vector2(x - bounds.xMin, y - bounds.yMax);
            launcherMenuLayer.SetAsLastSibling();
            launcherMenuLayer.gameObject.SetActive(true);
            for (var index = 0; index < actions.Length; index++)
            {
                var action = actions[index];
                var button = LauncherButton(launcherMenu, "Action" + index, padding, padding + index * row,
                    size.x - padding * 2f, row, Color.clear, () =>
                    {
                        CloseLauncherPopup();
                        action.run();
                    });
                AddText((RectTransform)button.transform, action.label, 18, TextLight, TextAnchor.MiddleLeft,
                    new Vector2(13f, 0f), new Vector2(size.x - 36f, row));
                if (index == 0)
                {
                    button.Select();
                }
            }
        }

        private void RememberLauncherFocus()
        {
            var selected = EventSystem.current?.currentSelectedGameObject;
            launcherPopupReturnFocus = selected != null && selected.transform.IsChildOf(launcherPanel)
                ? selected.GetComponent<Selectable>() : expandLauncher;
        }

        private bool CloseLauncherPopup()
        {
            if (launcherMenuLayer == null || (!launcherMenuLayer.gameObject.activeSelf && !categoryNameLayer.gameObject.activeSelf))
            {
                return false;
            }
            launcherMenuLayer.gameObject.SetActive(false);
            categoryNameLayer.gameObject.SetActive(false);
            if (launcherPopupReturnFocus != null && launcherPopupReturnFocus.isActiveAndEnabled)
            {
                launcherPopupReturnFocus.Select();
            }
            launcherPopupReturnFocus = null;
            return true;
        }

        private void OpenCategoryNameDialog(string id)
        {
            RememberLauncherFocus();
            editingCategoryId = id;
            categoryNameTitle.text = id == null ? "新增类别" : "重命名类别";
            categoryNameError.text = string.Empty;
            categoryNameInput.SetTextWithoutNotify(id == null ? string.Empty : launcherCategories[id].Label.text);
            categoryNameLayer.SetAsLastSibling();
            categoryNameLayer.gameObject.SetActive(true);
            categoryNameInput.Select();
            categoryNameInput.ActivateInputField();
        }

        private void SaveCategoryName()
        {
            var name = categoryNameInput.text.Trim();
            if (name.Length == 0)
            {
                categoryNameError.text = "请输入类别名称";
                return;
            }
            if (launcherCategoryHeadings.Any(category => category.Id != editingCategoryId &&
                string.Equals(category.Label.text, name, StringComparison.CurrentCultureIgnoreCase)))
            {
                categoryNameError.text = "已有同名类别";
                return;
            }

            var creating = editingCategoryId == null;
            var id = editingCategoryId ?? "custom-" + Guid.NewGuid().ToString("N");
            try
            {
                var store = SettingsStore;
                var settings = store.Load();
                var replacement = new LauncherCategoryName { Id = id, Name = name };
                var index = Array.FindIndex(settings.LauncherCategories, category => category?.Id == id);
                if (index < 0)
                {
                    settings.LauncherCategories = settings.LauncherCategories.Append(replacement).ToArray();
                }
                else
                {
                    settings.LauncherCategories[index] = replacement;
                }
                store.Save(settings);
            }
            catch (Exception exception)
            {
                categoryNameError.text = "无法保存类别";
                Debug.LogWarning("[PGRDesktop] could not save launcher category: " + exception.Message);
                return;
            }
            CloseLauncherPopup();
            if (creating)
            {
                ShowLauncherCategory(id, expand: false);
            }
            else
            {
                RefreshShortcutLabels(resetScroll: false);
            }
        }

        private void AddLauncherShortcut(string categoryId)
        {
            var selected = ChooseLauncherFile();
            if (string.IsNullOrWhiteSpace(selected))
            {
                return;
            }
            try
            {
                if (!WindowsShortcutExecutor.TryGetLocalPath(selected, out var path) || !File.Exists(path) ||
                    !(string.Equals(Path.GetExtension(path), ".lnk", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(Path.GetExtension(path), ".exe", StringComparison.OrdinalIgnoreCase)))
                {
                    ShowMessage("请选择可用的 .lnk 快捷方式或 .exe 应用");
                    return;
                }

                var store = SettingsStore;
                var settings = store.Load();
                var configured = settings.Shortcuts.FirstOrDefault(shortcut => shortcut.ActionType == ShortcutActionType.Application &&
                    string.Equals(GetLauncherIconPath(shortcut), path, StringComparison.OrdinalIgnoreCase) &&
                    string.IsNullOrWhiteSpace(shortcut.Arguments));
                var discovered = discoveredApps.Values.FirstOrDefault(app =>
                    string.Equals(app.Shortcut.Target, path, StringComparison.OrdinalIgnoreCase) ||
                    (string.Equals(app.Executable, path, StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(app.Arguments)));
                var shortcut = configured ?? discovered?.Shortcut.Clone() ?? new ShortcutDefinition(
                    "custom-" + Guid.NewGuid().ToString("N"), Path.GetFileNameWithoutExtension(path),
                    ShortcutActionType.Application, path);
                shortcut.LauncherCategoryId = categoryId;
                shortcut.Enabled = true;
                if (configured == null)
                {
                    settings.Shortcuts = settings.Shortcuts.Where(item => item.Id != shortcut.Id).Append(shortcut).ToArray();
                }
                store.Save(settings);
                ShowMessage(string.Empty);
                ShowLauncherCategory(categoryId, expand: true);
            }
            catch (Exception exception)
            {
                ShowMessage("无法添加快捷方式");
                Debug.LogWarning("[PGRDesktop] could not add launcher shortcut: " + exception.Message);
            }
        }

        private void RemoveLauncherShortcut(string id)
        {
            if (!launcherEntries.TryGetValue(id, out var entry))
            {
                return;
            }
            try
            {
                var store = SettingsStore;
                var settings = store.Load();
                var configured = settings.Shortcuts.FirstOrDefault(shortcut => shortcut.Id == id);
                if (id == ShopId || id == WarehouseId || id == TasksId || discoveredApps.ContainsKey(id) ||
                    id.StartsWith("start:", StringComparison.Ordinal))
                {
                    if (configured == null)
                    {
                        configured = entry.Definition.Clone();
                        settings.Shortcuts = settings.Shortcuts.Append(configured).ToArray();
                    }
                    configured.Enabled = false;
                }
                else
                {
                    settings.Shortcuts = settings.Shortcuts.Where(shortcut => shortcut.Id != id).ToArray();
                }
                settings.LauncherPinnedIds = settings.LauncherPinnedIds.Where(pin => pin != id).ToArray();
                store.Save(settings);
                RefreshShortcutLabels(resetScroll: false);
            }
            catch (Exception exception)
            {
                ShowMessage("无法移除快捷方式");
                Debug.LogWarning("[PGRDesktop] could not remove launcher shortcut: " + exception.Message);
            }
        }

        private void ShowLauncherCategory(string categoryId, bool expand)
        {
            launcherTab = 1;
            launcherSearch.SetTextWithoutNotify(string.Empty);
            expandedLauncherCategory = null;
            RefreshShortcutLabels(resetScroll: false);
            if (expand)
            {
                ToggleLauncherCategory(categoryId);
                return;
            }
            var heading = launcherCategories[categoryId];
            heading.Rect.GetComponent<Button>().Select();
        }

        private static void CreatePopupButton(RectTransform parent, string name, string label, float x, float y, float width, Action action)
        {
            var button = LauncherButton(parent, name, x, y, width, 40f, SelectedSurface, action);
            AddText((RectTransform)button.transform, label, 18, TextLight, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(width, 40f));
        }
    }
}

