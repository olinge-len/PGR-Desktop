using System;
using System.Collections.Generic;
using System.Globalization;
using PGRDesktop.Settings;
using UnityEngine;
using UnityEngine.UI;

namespace PGRDesktop.Home
{
    public sealed partial class DesktopSettingsController
    {
        private const float LauncherEditorWidth = 514f;
        private readonly List<Action> launcherSliderRefresh = new List<Action>();
        private RectTransform launcherAppearanceSheet;
        private LauncherAppearance savedLauncherAppearance, launcherDraft;
        private InputField launcherColorInput;
        private Image launcherColorSample;
        private Text launcherAppearanceMessage;

        private void BuildLauncherAppearancePage()
        {
            var anchor = new Vector2(0f, 0.5f);
            launcherAppearanceSheet = HomeUIController.CreateRect("LauncherAppearanceSheet", root, anchor, anchor, anchor,
                new Vector2(48f, 0f), new Vector2(LauncherEditorWidth, 552f));
            var sheet = launcherAppearanceSheet;
            HomeUIController.AddLauncherEdge(sheet, 21f, new Color32(143, 185, 203, 116), new Color32(13, 21, 31, 250));
            Label(sheet, "启动器外观", 29, 28f, 19f, 240f, 45f).fontStyle = FontStyle.Bold;
            CreateButton(sheet, "BackFromLauncherAppearance", "返回设置", 371f, 22f, 115f, CloseLauncherAppearance);
            Label(sheet, "经典布局 · 实时预览", 16, 28f, 64f, 350f, 25f).color = HomeUIController.TextMuted;
            HomeUIController.AddDivider(sheet, 28f, 97f, 458f, 1f);

            Label(sheet, "界面颜色", 19, 28f, 112f, 132f, 32f);
            var field = HomeUIController.LauncherRect(sheet, "LauncherColor", 374f, 112f, 112f, 34f);
            var edge = HomeUIController.AddLauncherEdge(field, 6f, HomeUIController.TextMuted, HomeUIController.SelectedSurface);
            launcherColorSample = HomeUIController.LauncherRect(field, "Swatch", 8f, 8f, 18f, 18f).gameObject.AddComponent<Image>();
            launcherColorSample.sprite = LauncherRoundSprite.Get(4f);
            launcherColorSample.raycastTarget = false;
            launcherColorInput = field.gameObject.AddComponent<InputField>();
            launcherColorInput.targetGraphic = edge;
            launcherColorInput.textComponent = Label(field, string.Empty, 16, 32f, 0f, 76f, 34f);
            launcherColorInput.characterLimit = 7;
            launcherColorInput.lineType = InputField.LineType.SingleLine;
            launcherColorInput.onValueChanged.AddListener(value =>
            {
                if (!LauncherAppearance.TryReadTint(value, out var color)) return;
                ApplyLauncherTint(color);
            });
            launcherColorInput.onEndEdit.AddListener(value =>
            {
                if (!LauncherAppearance.TryReadTint(value, out _))
                    launcherAppearanceMessage.text = "请输入六位十六进制颜色";
                RefreshLauncherColor();
            });

            AddLauncherSwatch("Purple", 28f, new Color32(160, 132, 200, 255));
            AddLauncherSwatch("Blue", 106f, new Color32(102, 156, 229, 255));
            AddLauncherSwatch("Teal", 184f, new Color32(91, 158, 168, 255));
            AddLauncherSwatch("Green", 262f, new Color32(119, 171, 129, 255));
            AddLauncherSwatch("Amber", 340f, new Color32(214, 160, 105, 255));
            AddLauncherSwatch("Slate", 418f, new Color32(143, 150, 166, 255));
            AddLauncherSlider("Size", "面板大小", 217f, LauncherAppearance.MinSize, LauncherAppearance.MaxSize,
                () => launcherDraft.SizePercent, value => launcherDraft.SizeOffset = value - 100f, "%");
            AddLauncherSlider("Horizontal", "左右位置", 283f, -100f, 100f,
                () => launcherDraft.Horizontal, value => launcherDraft.Horizontal = value, "%");
            AddLauncherSlider("Vertical", "上下位置", 349f, -100f, 100f,
                () => launcherDraft.Vertical, value => launcherDraft.Vertical = value, "%");
            AddLauncherSlider("Tilt", "侧边倾角", 415f, -LauncherAppearance.MaxLean, LauncherAppearance.MaxLean,
                () => launcherDraft.Tilt, value => launcherDraft.TiltOffset = value - LauncherAppearance.DefaultTilt, "°");

            HomeUIController.AddDivider(sheet, 28f, 483f, 458f, 1f);
            CreateButton(sheet, "ResetLauncherAppearance", "恢复默认", 28f, 495f, 120f, () => SetLauncherDraft(default));
            launcherAppearanceMessage = Label(sheet, string.Empty, 16, 162f, 495f, 200f, 42f);
            launcherAppearanceMessage.color = HomeUIController.Accent;
            CreateButton(sheet, "SaveLauncherAppearance", "保存", 371f, 495f, 115f, SaveLauncherAppearance, primary: true);
            sheet.gameObject.SetActive(false);
        }

        private void AddLauncherSwatch(string name, float x, Color color)
        {
            var swatch = HomeUIController.LauncherButton(launcherAppearanceSheet, "LauncherTint" + name,
                x, 159f, 68f, 39f, color, () => { ApplyLauncherTint(color); RefreshLauncherColor(); });
            var colors = swatch.colors;
            colors.highlightedColor = Color.Lerp(color, Color.white, 0.2f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = Color.Lerp(color, Color.black, 0.12f);
            swatch.colors = colors;
        }

        private void AddLauncherSlider(string name, string label, float y, float min, float max,
            Func<float> read, Action<float> edit, string unit)
        {
            var row = HomeUIController.LauncherRect(launcherAppearanceSheet, name + "Row", 28f, y, 458f, 50f);
            Label(row, label, 19, 0f, 0f, 245f, 26f);
            var valueLabel = Label(row, string.Empty, 18, 344f, 0f, 114f, 26f);
            valueLabel.alignment = TextAnchor.MiddleRight;
            valueLabel.color = HomeUIController.Accent;
            var slider = CreateFilterSlider(row, name, min, max);
            slider.wholeNumbers = unit == "%";
            launcherSliderRefresh.Add(Refresh);
            slider.onValueChanged.AddListener(value =>
            {
                edit(Mathf.Round(value * 10f) / 10f);
                Refresh();
                PublishLauncherDraft();
            });

            void Refresh()
            {
                var value = read();
                slider.SetValueWithoutNotify(value);
                valueLabel.text = value.ToString("0.#", CultureInfo.InvariantCulture) + unit;
            }
        }

        internal void OpenLauncherAppearance()
        {
            SetLauncherDraft(savedLauncherAppearance);
            settingsSheet.gameObject.SetActive(false);
            settingsBackdrop.color = Color.clear;
            launcherAppearanceSheet.gameObject.SetActive(true);
            LauncherPreviewChanged?.Invoke(true);
        }

        private void CloseLauncherAppearance()
        {
            launcherAppearanceSheet.gameObject.SetActive(false);
            SetLauncherDraft(savedLauncherAppearance);
            ShowFilterPage(false);
            LauncherPreviewChanged?.Invoke(false);
        }

        private void SetLauncherDraft(LauncherAppearance appearance)
        {
            launcherDraft = appearance;
            foreach (var refresh in launcherSliderRefresh) refresh();
            RefreshLauncherColor();
            PublishLauncherDraft();
        }

        private void ApplyLauncherTint(Color color)
        {
            launcherDraft.TintHex = ColorUtility.ToHtmlStringRGB(color);
            launcherColorSample.color = color;
            PublishLauncherDraft();
        }

        private void RefreshLauncherColor()
        {
            launcherColorSample.color = launcherDraft.Tint;
            launcherColorInput.SetTextWithoutNotify("#" + ColorUtility.ToHtmlStringRGB(launcherDraft.Tint));
        }

        private void PublishLauncherDraft()
        {
            LauncherAppearanceChanged?.Invoke(launcherDraft);
            launcherAppearanceMessage.text = string.Empty;
        }

        private void SaveLauncherAppearance()
        {
            try
            {
                var store = StoreFactory();
                var settings = store.Load();
                settings.LauncherAppearance = launcherDraft;
                store.Save(settings);
                savedLauncherAppearance = settings.LauncherAppearance;
                SetLauncherDraft(savedLauncherAppearance);
                launcherAppearanceMessage.text = "已保存";
            }
            catch (Exception exception)
            {
                launcherAppearanceMessage.text = "保存失败";
                Debug.LogWarning("[PGRDesktop] could not save launcher appearance: " + exception.Message);
            }
        }
    }
}
