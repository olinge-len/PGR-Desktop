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
        private readonly List<FilterControl> filterControls = new List<FilterControl>(10);
        private RectTransform filterSheet;
        private Text filterMessage;
        private DesktopFilterSettings savedFilter;
        private DesktopFilterSettings filterDraft;

        internal void OpenFilterPage() => ShowFilterPage(true);

        private void BuildFilterPage()
        {
            var right = new Vector2(1f, 0.5f);
            filterSheet = HomeUIController.CreateRect("FilterSheet", root, right, right, right,
                new Vector2(-48f, 0f), new Vector2(514f, 702f));
            HomeUIController.AddLauncherEdge(filterSheet, 21f, new Color32(143, 185, 203, 116), new Color32(13, 21, 31, 248));
            var title = Label(filterSheet, "画面滤镜", 29, 27f, 19f, 220f, 45f);
            title.fontStyle = FontStyle.Bold;
            var subtitle = Label(filterSheet, "实时预览 · 角色与场景", 16, 29f, 63f, 330f, 25f);
            subtitle.color = HomeUIController.TextMuted;
            CreateButton(filterSheet, "BackToSettings", "桌面设置", 316f, 22f, 115f, () => ShowFilterPage(false));
            var close = HomeUIController.LauncherButton(filterSheet, "CloseFilters", 439f, 22f, 48f, 42f, Color.clear, Close);
            HomeUIController.AddIcon((RectTransform)close.transform, "Close", "close", 13f, 10f, 22f, HomeUIController.TextMuted);
            HomeUIController.AddDivider(filterSheet, 28f, 96f, 458f, 1f);

            AddFilterControl("Exposure", "曝光", -2f, 2f, () => filterDraft.Exposure, value => filterDraft.Exposure = value);
            AddFilterControl("BlackPoint", "黑点", 0f, 0.15f, () => filterDraft.BlackPoint, value => filterDraft.BlackPoint = value, decimals: 3);
            AddFilterControl("Gamma", "伽马", 0.5f, 1.6f, () => 1f + filterDraft.Gamma, value => filterDraft.Gamma = value - 1f, neutral: 1f);
            AddFilterControl("Contrast", "对比度", 0.65f, 1.55f, () => 1f + filterDraft.Contrast, value => filterDraft.Contrast = value - 1f, neutral: 1f);
            AddFilterControl("Saturation", "饱和度", 0f, 2f, () => 1f + filterDraft.Saturation, value => filterDraft.Saturation = value - 1f, neutral: 1f);
            AddFilterControl("Vibrance", "自然饱和度", -1f, 1f, () => filterDraft.Vibrance, value => filterDraft.Vibrance = value);
            AddFilterControl("Temperature", "色温", -1f, 1f, () => filterDraft.Temperature, value => filterDraft.Temperature = value);
            AddFilterControl("Tint", "色调", -1f, 1f, () => filterDraft.Tint, value => filterDraft.Tint = value);
            AddFilterControl("Sharpen", "锐化", 0f, 1f, () => filterDraft.Sharpen, value => filterDraft.Sharpen = value);
            AddFilterControl("Vignette", "暗角", 0f, 1f, () => filterDraft.Vignette, value => filterDraft.Vignette = value);

            HomeUIController.AddDivider(filterSheet, 28f, 627f, 458f, 1f);
            CreateButton(filterSheet, "ResetFilters", "恢复默认", 28f, 641f, 120f, () =>
            {
                SetFilterDraft(default);
                filterMessage.text = string.Empty;
            });
            filterMessage = Label(filterSheet, string.Empty, 16, 162f, 641f, 192f, 42f);
            filterMessage.color = HomeUIController.Accent;
            CreateButton(filterSheet, "SaveFilters", "保存", 371f, 641f, 115f, SaveFilter, primary: true);
        }

        private void ShowFilterPage(bool show)
        {
            filterSheet.gameObject.SetActive(show);
            settingsSheet.gameObject.SetActive(!show);
            settingsBackdrop.color = show ? Color.clear : new Color32(5, 9, 15, 135);
        }

        private void AddFilterControl(string name, string label, float min, float max, Func<float> read,
            Action<float> edit, float neutral = 0f, int decimals = 2)
        {
            var row = HomeUIController.LauncherRect(filterSheet, name + "Row", 28f, 105f + filterControls.Count * 51f, 458f, 50f);
            Label(row, label, 19, 1f, 0f, 250f, 26f);
            var valueLabel = Label(row, string.Empty, 18, 280f, 0f, 109f, 26f);
            valueLabel.alignment = TextAnchor.MiddleRight;
            valueLabel.color = HomeUIController.Accent;
            var reset = HomeUIController.LauncherButton(row, "Reset" + name, 398f, 0f, 60f, 27f, Color.clear);
            var resetColors = reset.colors;
            resetColors.disabledColor = Color.clear;
            reset.colors = resetColors;
            var resetLabel = Label((RectTransform)reset.transform, "重置", 15, 0f, 0f, 60f, 27f);
            resetLabel.alignment = TextAnchor.MiddleCenter;

            var slider = CreateFilterSlider(row, name, min, max);
            var control = new FilterControl(slider, valueLabel, reset, resetLabel, read, neutral, decimals);
            filterControls.Add(control);
            slider.onValueChanged.AddListener(ChangeValue);
            reset.onClick.AddListener(() => ChangeValue(neutral));

            void ChangeValue(float value)
            {
                var precision = decimals == 3 ? 1000f : 100f;
                edit(Mathf.Round(value * precision) / precision);
                control.Refresh();
                ApplyFilterDraft();
                filterMessage.text = string.Empty;
            }
        }

        private static Slider CreateFilterSlider(RectTransform row, string name, float min, float max)
        {
            var rect = HomeUIController.LauncherRect(row, name + "Slider", 0f, 25f, 458f, 25f);
            var target = rect.gameObject.AddComponent<Image>();
            target.color = Color.clear;
            target.canvasRenderer.cullTransparentMesh = false;
            var rail = HomeUIController.LauncherRect(rect, "Track", 7f, 10f, 444f, 4f);
            var track = rail.gameObject.AddComponent<Image>();
            track.color = new Color32(75, 99, 114, 255);
            track.raycastTarget = false;
            var fill = HomeUIController.CreateStretch("Fill", rail, Vector2.zero, Vector2.zero);
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = new Color32(117, 203, 222, 235);
            fillImage.raycastTarget = false;
            var handleArea = HomeUIController.CreateRect("HandleArea", rect, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                Vector2.one * 0.5f, Vector2.zero, new Vector2(-14f, 0f));
            var anchor = new Vector2(0f, 0.5f);
            var handle = HomeUIController.CreateRect("Thumb", handleArea, anchor, anchor, Vector2.one * 0.5f,
                Vector2.zero, new Vector2(14f, 14f));
            var marker = handle.gameObject.AddComponent<Image>();
            marker.sprite = LauncherRoundSprite.Get(7f);
            marker.color = HomeUIController.Accent;
            marker.raycastTarget = false;
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = marker;
            slider.maxValue = max;
            slider.minValue = min;
            return slider;
        }

        private void SetFilterDraft(DesktopFilterSettings value)
        {
            filterDraft = value;
            foreach (var control in filterControls)
                control.Refresh();
            ApplyFilterDraft();
        }

        private void ApplyFilterDraft()
        {
            if (StageGrading != null)
                StageGrading.UserFilter = filterDraft;
        }

        private void SaveFilter()
        {
            try
            {
                var store = StoreFactory();
                var settings = store.Load();
                settings.DesktopFilter = filterDraft;
                store.Save(settings);
                savedFilter = settings.DesktopFilter;
                SetFilterDraft(savedFilter);
                filterMessage.text = "已保存";
            }
            catch (Exception exception)
            {
                filterMessage.text = "保存失败";
                Debug.LogWarning("[PGRDesktop] could not save the desktop filter: " + exception.Message);
            }
        }

        private sealed class FilterControl
        {
            private readonly Slider slider;
            private readonly Text valueLabel;
            private readonly Button reset;
            private readonly Text resetLabel;
            private readonly Func<float> read;
            private readonly float neutral;
            private readonly string numberFormat;

            public FilterControl(Slider slider, Text valueLabel, Button reset, Text resetLabel, Func<float> read, float neutral, int decimals)
            {
                this.slider = slider;
                this.valueLabel = valueLabel;
                this.reset = reset;
                this.resetLabel = resetLabel;
                this.read = read;
                this.neutral = neutral;
                numberFormat = decimals == 3 ? "F3" : "F2";
            }

            public void Refresh()
            {
                var value = read();
                slider.SetValueWithoutNotify(value);
                valueLabel.text = value.ToString(numberFormat, CultureInfo.InvariantCulture);
                reset.interactable = !Mathf.Approximately(value, neutral);
                resetLabel.color = reset.interactable ? HomeUIController.TextMuted : new Color32(116, 143, 157, 255);
            }
        }
    }
}
