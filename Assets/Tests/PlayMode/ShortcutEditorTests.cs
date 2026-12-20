using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PGRDesktop.App;
using PGRDesktop.Characters;
using PGRDesktop.Home;
using PGRDesktop.Settings;
using PGRDesktop.Shortcuts;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PGRDesktop.Tests
{
    public class ShortcutEditorTests
    {
        private sealed class FakeExecutor : IShortcutExecutor
        {
            public readonly List<ShortcutDefinition> Executed = new List<ShortcutDefinition>();
            public ShortcutResult Next = ShortcutResult.Ok();

            public ShortcutResult Execute(ShortcutDefinition value)
            {
                Executed.Add(value);
                return Next;
            }
        }

        private string directory;
        private FakeExecutor executor;

        private static IEnumerator LoadHome()
        {
            var operation = SceneManager.LoadSceneAsync("Home");
            Assert.IsNotNull(operation, "Home scene must be registered in the build settings.");
            yield return operation;
            yield return null;
        }

        private void PrepareStore()
        {
            directory = Path.Combine(Path.GetTempPath(), "pgr-editor-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            var ui = HomeUIController.Instance;
            ui.SettingsStoreFactory = () => new SettingsStore(Path.Combine(directory, "settings.json"));
            ui.SetMiniDockLayout(false);
            executor = new FakeExecutor();
            ui.Executor = executor;
        }

        [UnityTest]
        public IEnumerator IdleWallpaperSettings_SaveAndPreviewUsesSeparateFullScreenCanvas()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            ui.OpenInternalPage(InternalPage.Settings);
            var settings = ui.CanvasRoot.Find("DesktopSettings");
            settings.Find("SettingsSheet/OpenIdleWallpaper").GetComponent<Button>().onClick.Invoke();
            var page = settings.Find("IdleWallpaperSettings");
            Assert.IsTrue(page.gameObject.activeInHierarchy);
            var minutes = page.Find("WallpaperMinutes").GetComponent<InputField>();
            Assert.AreEqual("30", minutes.text);
            minutes.text = "17";
            page.Find("WallpaperFit").GetComponent<Button>().onClick.Invoke();
            page.Find("WallpaperSave").GetComponent<Button>().onClick.Invoke();
            var saved = ui.SettingsStoreFactory().Load().IdleWallpaper;
            Assert.AreEqual(17, saved.IdleMinutes);
            Assert.AreEqual(IdleWallpaperFit.Fit, saved.Fit);
            if (Resources.Load<Texture2D>("IdleWallpapers/chaos") == null)
                Assert.Ignore("Private idle wallpaper assets are not imported in this checkout.");
            var camera = Camera.main;
            Assert.IsTrue(camera.enabled);
            var capture = Environment.GetEnvironmentVariable("PGR_IDLE_WALLPAPER_CAPTURE_DIR");
            CaptureWallpaperTestImage(capture, "settings.png", camera, ui.Canvas);
            page.Find("WallpaperPreview").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(ui.Canvas.enabled);
            Assert.IsFalse(camera.enabled);
            var view = ui.transform.Find("IdleWallpaper");
            Assert.IsNotNull(view);
            var picture = view.Find("ReturnSurface/WallpaperImage").GetComponent<RawImage>();
            Assert.IsNotNull(picture.texture);
            CaptureWallpaperTestImage(capture, "wallpaper.png", camera, view.GetComponent<Canvas>());
            view.Find("ReturnSurface").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(ui.Canvas.enabled);
            Assert.IsTrue(camera.enabled);
            Assert.IsTrue(page.gameObject.activeInHierarchy);
            Assert.IsNull(ui.transform.Find("IdleWallpaper"));
        }

        private static void CaptureWallpaperTestImage(string directory, string name, Camera camera, Canvas overlay)
        {
            if (string.IsNullOrWhiteSpace(directory)) return;
            var image = ScreenshotCapture.CaptureStage(camera, 1600, 900, overlay);
            try { File.WriteAllBytes(Path.Combine(directory, name), image.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(image); }
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (directory != null && Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Launcher_ClickingVisibleTilesExecutesEachShortcut()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            ui.SetHudExpanded(true, persist: false);
            yield return new WaitForSecondsRealtime(0.36f);
            Canvas.ForceUpdateCanvases();

            var hits = new List<RaycastResult>();
            var events = EventSystem.current;
            foreach (var id in new[] { DefaultShortcuts.Shop, DefaultShortcuts.Warehouse, DefaultShortcuts.Tasks })
            {
                var tile = ui.GetShortcut(id);
                var icon = (RectTransform)tile.transform.Find("Icon");
                var pointer = new PointerEventData(events)
                {
                    button = PointerEventData.InputButton.Left,
                    position = RectTransformUtility.WorldToScreenPoint(ui.Canvas.worldCamera, icon.TransformPoint(icon.rect.center))
                };
                events.RaycastAll(pointer, hits);
                Assert.IsNotEmpty(hits, id);
                var hit = hits[0].gameObject;
                var clickTarget = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
                Assert.AreSame(tile.gameObject, clickTarget, $"The visible {id} icon is covered by {hit.name}.");
                ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.ExecuteHierarchy(hit, pointer, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(clickTarget, pointer, ExecuteEvents.pointerClickHandler);
            }
            CollectionAssert.AreEqual(new[] { DefaultShortcuts.Shop, DefaultShortcuts.Warehouse, DefaultShortcuts.Tasks },
                executor.Executed.Select(entry => entry.Id));
        }

        [UnityTest]
        public IEnumerator Launcher_ContextMenuCreatesRenamesAndManagesShortcuts()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            ui.SetHudExpanded(false, persist: false);
            ui.SetHudExpanded(true, persist: false);
            yield return new WaitForSecondsRealtime(0.35f);
            var panel = (RectTransform)ui.HudTrayExpanded.transform.Find("LauncherApplications");
            var scroll = panel.GetComponentInChildren<ScrollRect>();
            var menu = ui.CanvasRoot.Find("LauncherContextLayer/LauncherContextMenu");
            var dialog = ui.CanvasRoot.Find("LauncherCategoryName/NameDialog");
            var store = ui.SettingsStoreFactory();

            ClickAt(RectTransformUtility.WorldToScreenPoint(ui.Canvas.worldCamera,
                panel.TransformPoint(new Vector2(panel.rect.xMin + 10f, panel.rect.yMax - 615f))), PointerEventData.InputButton.Right);
            Assert.AreEqual("新增类别", menu.GetComponentInChildren<Text>().text);
            yield return null;
            Click(menu.Find("Action0"));
            Assert.IsTrue(dialog.gameObject.activeInHierarchy, "类别名输入框应打开");
            yield return null;
            var input = dialog.GetComponentInChildren<InputField>();
            input.text = "我的工具";
            Click(dialog.Find("Confirm"));

            var groups = store.Load().LauncherCategories;
            Assert.AreEqual(1, groups.Length, string.Join(" / ", dialog.GetComponentsInChildren<Text>(true).Select(text => text.text)));
            var group = groups.Single();
            var header = scroll.content.Find("LauncherCategory_" + group.Id);
            Assert.IsTrue(header.gameObject.activeInHierarchy);
            yield return null;
            Click(header, PointerEventData.InputButton.Right);
            yield return null;
            Click(menu.GetComponentsInChildren<Button>().Last().transform);
            Assert.AreEqual("我的工具", input.text);
            yield return null;
            input.text = "常用工具";
            Click(dialog.Find("Confirm"));
            Assert.AreEqual(group.Id, store.Load().LauncherCategories.Single().Id);
            Assert.AreEqual("常用工具", header.GetComponentInChildren<Text>().text);

            var selectedFile = Path.Combine(directory, "测试快捷方式.lnk");
            File.WriteAllText(selectedFile, string.Empty);
            ui.ChooseLauncherFile = () => selectedFile;
            Click(header, PointerEventData.InputButton.Right);
            yield return null;
            Click(menu.GetComponentsInChildren<Button>().First().transform);
            var saved = store.Load().Shortcuts.Single(entry => entry.Target == selectedFile);
            Assert.AreEqual(group.Id, saved.LauncherCategoryId);
            var shortcut = ui.GetShortcut(saved.Id);
            Assert.IsTrue(shortcut.gameObject.activeInHierarchy);
            Assert.IsEmpty(executor.Executed);
            yield return null;
            Click(shortcut.transform, PointerEventData.InputButton.Right);
            yield return null;
            Click(menu.GetComponentsInChildren<Button>().First().transform);
            Assert.AreEqual(selectedFile, executor.Executed.Single().Target);
            Click(shortcut.transform, PointerEventData.InputButton.Right);
            yield return null;
            Click(menu.GetComponentsInChildren<Button>().Last().transform);
            Assert.IsNull(ui.GetShortcut(saved.Id));
            Assert.IsTrue(File.Exists(selectedFile));
            Assert.IsFalse(store.Load().Shortcuts.Any(entry => entry.Id == saved.Id));
            Assert.IsTrue(header.gameObject.activeInHierarchy);

            ui.OpenInternalPage(InternalPage.Settings);
            var settings = ui.CanvasRoot.Find("DesktopSettings");
            Assert.IsNotNull(settings);
            Assert.IsEmpty(settings.GetComponentsInChildren<InputField>());
            Assert.IsEmpty(settings.GetComponentsInChildren<ScrollRect>());
        }

        private static void Click(Transform target, PointerEventData.InputButton button = PointerEventData.InputButton.Left)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)target;
            var camera = target.GetComponentInParent<Canvas>().worldCamera;
            ClickAt(RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center)), button, target.gameObject);
        }

        private static void ClickAt(Vector2 position, PointerEventData.InputButton button, GameObject expected = null)
        {
            Canvas.ForceUpdateCanvases();
            var events = EventSystem.current;
            var pointer = new PointerEventData(events) { button = button, position = position };
            var hits = new List<RaycastResult>();
            events.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits);
            var handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);
            Assert.IsNotNull(handler, hits[0].gameObject.name);
            if (expected != null)
            {
                Assert.AreSame(expected, handler, "Click on " + expected.name + " hit " + handler.name);
            }
            ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerClickHandler);
        }

        [UnityTest]
        public IEnumerator Launcher_SwitchesTiltedPagesAndKeepsTheRunningWindowsRail()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            ui.SetLauncherAppearance(default);
            ui.SetHudExpanded(false, persist: false);
            var trigger = ui.HudToggleButton;
            var disc = trigger.transform.Find("LauncherDisc");
            var ring = disc.Find("Segments");
            var initialRotation = ring.localRotation;
            Assert.AreEqual(disc.localScale.x, disc.localScale.y, 0.001f);
            ExecuteEvents.Execute(trigger.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(0.20f);
            var hoverRotation = ring.localRotation;
            Assert.Greater(Quaternion.Angle(initialRotation, hoverRotation), 4f);
            Assert.Greater(disc.localScale.x, 1.03f);
            Click(trigger.transform);
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.Greater(Quaternion.Angle(hoverRotation, ring.localRotation), 20f);

            var frame = (RectTransform)ui.HudTrayExpanded.transform;
            var applications = frame.Find("LauncherApplications");
            var system = frame.Find("LauncherSystem");
            var rail = frame.Find("RunningAppsViewport").GetComponent<ScrollRect>();
            var toggle = frame.Find("LauncherPageToggle");
            var search = applications.GetComponentInChildren<InputField>();
            search.text = "工具";
            var corners = new Vector3[4];
            frame.GetWorldCorners(corners);
            var camera = ui.Canvas.worldCamera;
            var bottomLeft = (Vector2)camera.WorldToScreenPoint(corners[0]);
            var topLeft = (Vector2)camera.WorldToScreenPoint(corners[1]);
            var topRight = (Vector2)camera.WorldToScreenPoint(corners[2]);
            var bottomRight = (Vector2)camera.WorldToScreenPoint(corners[3]);
            var widthEdge = topRight - topLeft;
            var heightEdge = topLeft - bottomLeft;
            Assert.Less(Vector2.Distance(topRight - topLeft, bottomRight - bottomLeft), 0.05f);
            Assert.Less(Vector2.Distance(topLeft - bottomLeft, topRight - bottomRight), 0.05f);
            Assert.AreEqual(0f, widthEdge.y, 0.05f);
            Assert.That(heightEdge.x / heightEdge.y, Is.InRange(0.04f, 0.045f));
            Assert.AreEqual(frame.rect.width * ui.Canvas.scaleFactor, widthEdge.magnitude, 0.05f);
            Assert.AreEqual(frame.rect.height * ui.Canvas.scaleFactor, heightEdge.magnitude, 0.05f);
            Assert.Less(camera.WorldToScreenPoint(corners[3]).z, camera.WorldToScreenPoint(corners[1]).z);
            var railCorners = new Vector3[4];
            rail.viewport.GetWorldCorners(railCorners);
            var railTop = camera.WorldToScreenPoint(railCorners[1]);
            var railBottom = camera.WorldToScreenPoint(railCorners[0]);
            Assert.AreEqual(Vector2.SignedAngle(heightEdge, Vector2.up),
                Vector2.SignedAngle(railTop - railBottom, Vector2.up), 0.05f,
                "The running windows rail should share the frame's side angle.");
            Assert.IsTrue(rail.vertical);

            Click(toggle);
            yield return null;
            Assert.IsFalse(applications.gameObject.activeInHierarchy);
            Assert.IsTrue(system.gameObject.activeInHierarchy);
            Assert.IsTrue(rail.gameObject.activeInHierarchy);
            Assert.AreEqual(2, system.GetComponentsInChildren<Slider>().Length);
            var settingsScroll = system.Find("SystemTiles").GetComponent<ScrollRect>();
            Assert.AreEqual(8, settingsScroll.content.childCount);
            Assert.IsNotNull(settingsScroll.content.Find("WiFi/Toggle").GetComponent<Button>());
            Assert.IsNotNull(settingsScroll.content.Find("Bluetooth/Toggle").GetComponent<Button>());
            Assert.IsNull(settingsScroll.content.Find("Microphone"));
            Assert.IsNull(settingsScroll.content.Find("Keyboard"));
            Assert.IsNotNull(settingsScroll.content.Find("NightLight").GetComponent<Button>());
            Assert.IsNotNull(system.Find("Volume/OutputMute").GetComponent<Button>());
            Assert.Greater(settingsScroll.content.rect.height, settingsScroll.viewport.rect.height);
            var volumePosition = ((RectTransform)system.Find("Volume")).anchoredPosition;
            Canvas.ForceUpdateCanvases();
            ExecuteEvents.Execute(settingsScroll.gameObject,
                new PointerEventData(EventSystem.current) { scrollDelta = Vector2.down }, ExecuteEvents.scrollHandler);
            Assert.Greater(settingsScroll.content.anchoredPosition.y, 50f);
            Assert.AreEqual(volumePosition, ((RectTransform)system.Find("Volume")).anchoredPosition);
            settingsScroll.verticalNormalizedPosition = 1f;
            yield return null;

            var wireless = frame.Find("LauncherWireless");
            Click(settingsScroll.content.Find("WiFi/Details"));
            yield return null;
            Assert.IsTrue(wireless.gameObject.activeInHierarchy);
            Assert.IsFalse(system.gameObject.activeInHierarchy);
            Assert.IsTrue(rail.gameObject.activeInHierarchy);
            Assert.IsTrue(wireless.GetComponentsInChildren<Text>().Any(label => label.text == "Wi-Fi 网络"));
            Click(wireless.Find("WirelessBack"));
            yield return null;
            Assert.IsTrue(system.gameObject.activeInHierarchy);
            Click(settingsScroll.content.Find("Bluetooth/Details"));
            yield return null;
            Assert.IsTrue(wireless.GetComponentsInChildren<Text>().Any(label => label.text == "蓝牙设备"));
            Assert.IsTrue(ui.HandleEscape());
            Assert.IsFalse(wireless.gameObject.activeInHierarchy);
            Assert.IsTrue(system.gameObject.activeInHierarchy);
            Click(toggle);
            Assert.IsTrue(applications.gameObject.activeInHierarchy);
            Assert.IsFalse(system.gameObject.activeInHierarchy);
            Assert.IsTrue(rail.gameObject.activeInHierarchy);
            Assert.AreEqual("工具", search.text);
        }

        [UnityTest]
        public IEnumerator RunningWindows_RightClickOffersCloseAndHandlesAStaleWindow()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor && Application.platform != RuntimePlatform.WindowsPlayer)
                Assert.Ignore("The running windows rail uses Win32 window handles.");
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            ui.SetLauncherAppearance(default);
            ui.ReadRunningWindows = () => new[] { new WindowsRunningApps.Window(IntPtr.Zero, 0, null, "测试窗口") };
            ui.SetHudExpanded(false, persist: false);
            ui.SetHudExpanded(true, persist: false);
            yield return new WaitForSecondsRealtime(0.4f);
            var content = ui.HudTrayExpanded.transform.Find("RunningAppsViewport/RunningAppsContent");
            var row = content.Find("RunningApp_0");
            var deadline = Time.realtimeSinceStartup + 4f;
            while (row == null && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                row = content.Find("RunningApp_0");
            }
            Assert.IsNotNull(row);
            yield return null;
            var menu = ui.CanvasRoot.Find("LauncherContextLayer/LauncherContextMenu");
            Click(row, PointerEventData.InputButton.Right);
            yield return null;
            Assert.IsTrue(menu.gameObject.activeInHierarchy);
            var close = menu.GetComponentsInChildren<Button>().Single();
            Assert.AreEqual("关闭窗口", close.GetComponentInChildren<Text>().text);
            Click(close.transform);
            Assert.IsFalse(menu.gameObject.activeInHierarchy);
            Assert.AreEqual("无法关闭该窗口", ui.LastShortcutMessage);
        }

        [UnityTest]
        public IEnumerator Launcher_ScrollsFiltersAndPersistsPins()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            var store = ui.SettingsStoreFactory();
            var settings = store.Load();
            settings.Shortcuts = settings.Shortcuts.Concat(Enumerable.Range(0, 10).Select(index =>
                new ShortcutDefinition("project-" + index, "QA 项目资料 " + index, ShortcutActionType.Folder, directory))).ToArray();
            store.Save(settings);
            ui.SetHudExpanded(false, persist: false);
            ui.SetHudExpanded(true, persist: false);
            yield return new WaitForSecondsRealtime(0.4f);

            var panel = (RectTransform)ui.HudTrayExpanded.transform.Find("LauncherApplications");
            var scroll = panel.GetComponentInChildren<ScrollRect>();
            var search = panel.GetComponentInChildren<InputField>();
            var last = ui.GetShortcut("project-9");
            var other = scroll.content.Find("LauncherCategory7").GetComponent<Button>();
            Assert.IsTrue(other.gameObject.activeInHierarchy);
            Assert.IsFalse(last.gameObject.activeSelf);
            Assert.IsFalse(scroll.verticalScrollbar.gameObject.activeSelf);
            other.onClick.Invoke();
            Assert.IsTrue(last.gameObject.activeSelf);
            other.onClick.Invoke();
            Assert.IsFalse(last.gameObject.activeSelf);

            var folderTab = panel.Find("LauncherTab2").GetComponent<Button>();
            folderTab.onClick.Invoke();

            Assert.IsFalse(scroll.horizontal);
            Assert.IsTrue(scroll.verticalScrollbar.gameObject.activeSelf);
            EventSystem.current.SetSelectedGameObject(last.gameObject);
            Assert.Greater(scroll.content.anchoredPosition.y, 0f);
            Assert.LessOrEqual(-last.RectTransform.anchoredPosition.y + last.RectTransform.rect.height -
                scroll.content.anchoredPosition.y, scroll.viewport.rect.height + 0.01f);

            search.text = "QA 项目资料 9";
            Assert.IsTrue(last.gameObject.activeSelf);
            Assert.IsFalse(ui.GetShortcut("project-0").gameObject.activeSelf);
            Assert.IsFalse(scroll.verticalScrollbar.gameObject.activeSelf);
            panel.Find("LauncherTab1").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(other.gameObject.activeSelf);
            Assert.IsTrue(last.gameObject.activeSelf);
            search.text = string.Empty;
            Assert.IsTrue(other.gameObject.activeSelf);
            Assert.IsFalse(last.gameObject.activeSelf);
            panel.Find("LauncherTab0").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(other.gameObject.activeSelf);
            search.text = "QA 项目资料 9";
            var defaultPin = ui.GetShortcut(DefaultShortcuts.Shop);
            defaultPin.transform.Find("Unpin").GetComponent<Button>().onClick.Invoke();
            last.transform.Find("TogglePin").GetComponent<Button>().onClick.Invoke();
            CollectionAssert.Contains(store.Load().LauncherPinnedIds, "project-9");
            CollectionAssert.DoesNotContain(store.Load().LauncherPinnedIds, DefaultShortcuts.Shop);

            Assert.IsTrue(ui.HandleEscape());
            Assert.IsFalse(ui.HudTrayExpanded.activeSelf);
            Assert.IsTrue(ui.HudTrayCollapsed.activeSelf);
        }

        [UnityTest]
        public IEnumerator Launcher_GlassReflectsPointerAfterEntrance()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            var dock = (RectTransform)ui.HudTrayExpanded.transform;
            var glass = dock.GetComponent<Image>().material;
            Assert.AreEqual("PGRDesktop/UI/LauncherGlass", glass.shader.name);

            ui.SetHudExpanded(false, persist: false);
            ui.SetHudExpanded(true, persist: false);
            var opening = dock.GetComponent<CanvasGroup>();
            Assert.Less(opening.alpha, 1f);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(1f, opening.alpha);

            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(ui.Canvas.worldCamera, dock.TransformPoint(dock.rect.center))
            };
            ExecuteEvents.Execute(dock.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(0.18f);
            var first = glass.GetVector("_Pointer");
            Assert.Greater(first.z, 0.8f);

            pointer.position = RectTransformUtility.WorldToScreenPoint(ui.Canvas.worldCamera,
                dock.TransformPoint(dock.rect.center + Vector2.right * 36f));
            ExecuteEvents.Execute(dock.gameObject, pointer, ExecuteEvents.pointerMoveHandler);
            yield return null;
            yield return null;
            Assert.AreEqual(first.x + 36f, glass.GetVector("_Pointer").x, 0.1f);
            ExecuteEvents.Execute(dock.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            yield return new WaitForSecondsRealtime(0.18f);
            Assert.AreEqual(0f, glass.GetVector("_Pointer").z, 0.01f);

            ui.SetHudExpanded(false, persist: false);
            Assert.IsFalse(dock.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Launcher_OverlayRestoresPreferenceWithoutOverwritingIt()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            var store = ui.SettingsStoreFactory();
            Assert.IsFalse(store.Load().HudExpanded);
            ui.SetHudExpanded(true, persist: true);

            ui.OpenInternalPage(InternalPage.Characters);
            Assert.IsFalse(ui.HudExpanded);
            Assert.IsTrue(store.Load().HudExpanded);
            ui.OpenInternalPage(InternalPage.Settings);
            Assert.IsFalse(ui.HudExpanded);
            ui.DesktopSettings.CloseButton.onClick.Invoke();
            Assert.IsTrue(ui.HudExpanded);
            Assert.IsTrue(store.Load().HudExpanded);

            ui.SetHudExpanded(false, persist: true);
            ui.OpenInternalPage(InternalPage.Characters);
            Assert.IsTrue(ui.HandleEscape());
            Assert.IsFalse(ui.HudExpanded);
            Assert.IsFalse(store.Load().HudExpanded);
        }

        [UnityTest]
        public IEnumerator DesktopLayout_SavesMiniDockAndSwitchesBackToClassic()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            ui.SetHudExpanded(true, persist: true);
            var clock = ui.CanvasRoot.Find("DesktopClock").gameObject;
            Assert.IsTrue(clock.activeSelf);
            Assert.IsTrue(ui.HudTrayCollapsed.activeSelf);

            ui.OpenInternalPage(InternalPage.Settings);
            var nativeSettings = ui.CanvasRoot.Find("DesktopSettings/SettingsSheet/OpenMiniDockSettings").GetComponent<Button>();
            var requests = 0;
            ui.DesktopSettings.NativeDockSettingsRequested += () => requests++;
            Assert.IsFalse(nativeSettings.gameObject.activeSelf);
            ui.DesktopSettings.LayoutButton.onClick.Invoke();
            Assert.IsTrue(nativeSettings.gameObject.activeSelf);
            Assert.IsFalse(nativeSettings.interactable);
            ui.DesktopSettings.SaveButton.onClick.Invoke();
            Assert.IsTrue(ui.SettingsStoreFactory().Load().MiniDockEnabled);
            Assert.IsTrue(nativeSettings.interactable);
            nativeSettings.onClick.Invoke();
            Assert.AreEqual(1, requests);
            ui.DesktopSettings.CloseButton.onClick.Invoke();
            Assert.IsFalse(ui.HudTrayCollapsed.activeSelf);
            Assert.IsFalse(clock.activeSelf);
            Assert.IsFalse(ui.HudExpanded);

            ui.OpenInternalPage(InternalPage.Settings);
            Assert.IsTrue(nativeSettings.interactable);
            ui.DesktopSettings.LayoutButton.onClick.Invoke();
            ui.DesktopSettings.SaveButton.onClick.Invoke();
            ui.DesktopSettings.CloseButton.onClick.Invoke();
            Assert.IsFalse(ui.SettingsStoreFactory().Load().MiniDockEnabled);
            Assert.IsTrue(ui.HudTrayCollapsed.activeSelf);
            Assert.IsTrue(clock.activeSelf);
            Assert.IsTrue(ui.HudExpanded);
        }

        [UnityTest]
        public IEnumerator DisplayAndAudioSettings_PersistWithoutChangingLauncherEntries()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            var store = ui.SettingsStoreFactory();
            var original = store.Load();
            original.Shortcuts = original.Shortcuts.Append(new ShortcutDefinition("existing", "工作目录",
                ShortcutActionType.Folder, directory) { Category = LauncherCategory.Productivity }).ToArray();
            store.Save(original);

            ui.OpenInternalPage(InternalPage.Settings);
            yield return null;
            var settings = ui.DesktopSettings;
            settings.VolumeSlider.value = 70f;
            settings.MuteButton.onClick.Invoke();
            settings.ModeButton.onClick.Invoke();
            settings.ResolutionButton.onClick.Invoke();
            var expectedResolution = settings.Resolution;
            settings.SaveButton.onClick.Invoke();

            var stored = store.Load();
            Assert.IsTrue(stored.Muted);
            Assert.AreEqual(0.7f, stored.AudioVolume, 0.01f);
            Assert.IsFalse(stored.FullScreen);
            Assert.AreEqual(expectedResolution.x, stored.Width);
            Assert.AreEqual(expectedResolution.y, stored.Height);
            Assert.AreEqual(0f, AudioListener.volume);
            Assert.AreEqual(LauncherCategory.Productivity, stored.Shortcuts.Single(entry => entry.Id == "existing").Category);

            settings.MuteButton.onClick.Invoke();
            Assert.AreEqual(0.7f, AudioListener.volume, 0.01f);
            settings.CloseButton.onClick.Invoke();
            Assert.AreEqual(0f, AudioListener.volume);
            AudioListener.volume = 1f;
        }

        [UnityTest]
        public IEnumerator LobbyVoiceSettings_SaveAndApplyToBothCharacters()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            var catalog = ui.CharacterSelection?.Catalog;
            const string selena = "selena-pianissimo";
            const string action = "BoardAct0201";
            if (catalog?.Get(LobbyActions.PyroathCharacterId) == null || catalog.Get(selena) == null)
                Assert.Ignore("Both private characters are required.");
            if (Resources.Load<TextAsset>("PyroathLobby/Subtitles/" + action) == null)
                Assert.Ignore("Local lobby localization resources are required.");

            var store = ui.SettingsStoreFactory();
            File.WriteAllText(Path.Combine(directory, "settings.json"), "{\"Version\":3}");
            Assert.AreEqual(LobbyVoiceLanguage.Mandarin, store.Load().VoiceLanguage);
            Assert.IsFalse(store.Load().ShowLobbySubtitles);
            ui.OpenInternalPage(InternalPage.Settings);
            var sheet = ui.CanvasRoot.Find("DesktopSettings/SettingsSheet");
            var language = sheet.Find("LobbyVoiceLanguage").GetComponent<Button>();
            var subtitles = sheet.Find("LobbySubtitles").GetComponent<Button>();
            var label = ui.CanvasRoot.Find("LobbySubtitle/Label").GetComponent<Text>();
            language.onClick.Invoke();
            subtitles.onClick.Invoke();
            ui.DesktopSettings.SaveButton.onClick.Invoke();
            ui.DesktopSettings.Close();
            Assert.AreEqual(LobbyVoiceLanguage.Japanese, store.Load().VoiceLanguage);
            Assert.IsTrue(store.Load().ShowLobbySubtitles);

            var characterId = LobbyActions.PyroathCharacterId;
            Assert.IsTrue(ui.CharacterSelection.SelectForCapture(characterId, catalog.Get(characterId).DefaultSkinId));
            Assert.IsTrue(ui.TryPlayLobbyAction(action));
            var character = ui.CharacterSelection.Current;
            character.Animator.Play(LobbyActions.StateHash(action), 0, 0f);
            character.Animator.Update(0f);
            yield return null;
            yield return null;
            var voice = character.Root.transform.Find("Lobby Preview Voice").GetComponent<AudioSource>();
            Assert.AreSame(Resources.Load<AudioClip>("PyroathLobby/Voice/ja/" + action), voice.clip);
            Assert.IsTrue(voice.isPlaying);
            Assert.IsFalse(label.gameObject.activeInHierarchy, "The intro silence must not display subtitles.");
            voice.timeSamples = 5 * voice.clip.frequency;
            yield return null;
            yield return null;
            Assert.IsTrue(label.gameObject.activeInHierarchy);
            StringAssert.Contains("指挥官", label.text);
            Assert.IsTrue(ui.TryPlayLobbyAction(LobbyActions.IdleState));
            yield return null;
            yield return null;
            Assert.IsFalse(label.gameObject.activeInHierarchy);

            ui.OpenInternalPage(InternalPage.Settings);
            Assert.AreEqual("日语", language.GetComponentInChildren<Text>().text);
            Assert.AreEqual("已开启", subtitles.GetComponentInChildren<Text>().text);
            language.onClick.Invoke();
            ui.DesktopSettings.SaveButton.onClick.Invoke();
            ui.DesktopSettings.Close();
            Assert.AreEqual(LobbyVoiceLanguage.Cantonese, store.Load().VoiceLanguage);
            Assert.IsTrue(ui.CharacterSelection.SelectForCapture(selena, catalog.Get(selena).DefaultSkinId));
            Assert.IsTrue(ui.TryPlayLobbyAction(action));
            character = ui.CharacterSelection.Current;
            character.Animator.Play(LobbyActions.StateHash(action), 0, 0f);
            character.Animator.Update(0f);
            yield return null;
            yield return null;
            voice = character.Root.transform.Find("Lobby Preview Voice").GetComponent<AudioSource>();
            Assert.AreSame(Resources.Load<AudioClip>("Lobby/selena-pianissimo/Voice/ca/" + action), voice.clip);
            Assert.IsTrue(voice.isPlaying);
            voice.timeSamples = 3 * voice.clip.frequency;
            yield return null;
            yield return null;
            StringAssert.Contains("共感", label.text);

            ui.OpenInternalPage(InternalPage.Settings);
            subtitles.onClick.Invoke();
            ui.DesktopSettings.SaveButton.onClick.Invoke();
            Assert.IsFalse(store.Load().ShowLobbySubtitles);
            Assert.IsFalse(label.gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator LauncherAppearance_PreviewsSavesAndDiscardsChanges()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            var store = ui.SettingsStoreFactory();
            var defaults = store.Load().LauncherAppearance;
            Assert.AreEqual(100f, defaults.SizePercent);
            Assert.AreEqual(2.5f, defaults.Tilt);
            ui.SetHudExpanded(false, persist: false);
            ui.OpenInternalPage(InternalPage.Settings);
            yield return null;
            var settings = ui.CanvasRoot.Find("DesktopSettings");
            Click(settings.Find("SettingsSheet/OpenLauncherAppearance"));
            yield return new WaitForSecondsRealtime(0.3f);

            var sheet = settings.Find("LauncherAppearanceSheet");
            var frame = (RectTransform)ui.HudTrayExpanded.transform;
            Assert.IsTrue(frame.gameObject.activeInHierarchy);
            Assert.IsFalse(frame.GetComponent<CanvasGroup>().blocksRaycasts);
            Assert.IsTrue(frame.Find("LauncherSystem").gameObject.activeInHierarchy);
            var pageToggle = frame.Find("LauncherPageToggle").GetComponent<Button>();
            Assert.AreEqual(Navigation.Mode.None, pageToggle.navigation.mode);
            var originalPosition = frame.anchoredPosition;
            var strip = frame.Find("HeaderStrip").GetComponent<Image>();
            var originalTint = strip.color;
            var size = sheet.Find("SizeRow/SizeSlider").GetComponent<Slider>();
            var x = sheet.Find("HorizontalRow/HorizontalSlider").GetComponent<Slider>();
            var y = sheet.Find("VerticalRow/VerticalSlider").GetComponent<Slider>();
            var tilt = sheet.Find("TiltRow/TiltSlider").GetComponent<Slider>();
            var sliderRect = (RectTransform)size.transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(ui.Canvas.worldCamera, sliderRect.TransformPoint(sliderRect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.AreSame(size.gameObject, ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject));

            size.value = 82f;
            x.value = -35f;
            y.value = 20f;
            tilt.value = -6f;
            var color = sheet.Find("LauncherColor").GetComponent<InputField>();
            color.text = "#4CAFC5";
            Assert.Less(frame.anchoredPosition.x, originalPosition.x);
            Assert.Greater(frame.anchoredPosition.y, originalPosition.y);
            Assert.AreNotEqual(originalTint, strip.color);
            Assert.AreEqual(100f, store.Load().LauncherAppearance.SizePercent);

            var corners = new Vector3[4];
            frame.GetWorldCorners(corners);
            var camera = ui.Canvas.worldCamera;
            var widthEdge = (Vector2)(camera.WorldToScreenPoint(corners[2]) - camera.WorldToScreenPoint(corners[1]));
            var heightEdge = (Vector2)(camera.WorldToScreenPoint(corners[1]) - camera.WorldToScreenPoint(corners[0]));
            Assert.AreEqual(frame.rect.width * ui.Canvas.scaleFactor * 0.82f, widthEdge.magnitude, 0.05f);
            Assert.AreEqual(frame.rect.height * ui.Canvas.scaleFactor * 0.82f, heightEdge.magnitude, 0.05f);
            Assert.AreEqual(-6f, Vector2.SignedAngle(heightEdge, Vector2.up), 0.05f);

            Click(sheet.Find("SaveLauncherAppearance"));
            var saved = store.Load().LauncherAppearance;
            Assert.AreEqual(82f, saved.SizePercent);
            Assert.AreEqual(-35f, saved.Horizontal);
            Assert.AreEqual(20f, saved.Vertical);
            Assert.AreEqual(-6f, saved.Tilt);
            Assert.AreEqual("4CAFC5", saved.TintHex);
            Click(sheet.Find("ResetLauncherAppearance"));
            Assert.AreEqual(originalTint, strip.color);
            Assert.AreEqual(100f, size.value);
            Assert.AreEqual(2.5f, tilt.value);
            Click(sheet.Find("BackFromLauncherAppearance"));
            Assert.IsFalse(frame.gameObject.activeInHierarchy);
            yield return null;
            Click(settings.Find("SettingsSheet/OpenLauncherAppearance"));
            Assert.AreEqual(82f, size.value);
            Assert.AreEqual("#4CAFC5", color.text);
            ui.HandleEscape();
            Assert.IsFalse(frame.gameObject.activeInHierarchy);
            Assert.IsTrue(frame.GetComponent<CanvasGroup>().blocksRaycasts);
            Assert.AreEqual(Navigation.Mode.Automatic, pageToggle.navigation.mode);
            Assert.IsFalse(store.Load().HudExpanded);
        }

        [UnityTest]
        public IEnumerator DesktopFilter_PreviewsOnStageAndRestoresTheLastSavedValues()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            var camera = Camera.main;
            var postFx = camera?.GetComponent<StagePostFx>();
            if (postFx == null)
                Assert.Ignore("Local stage content is required for live filter verification.");

            var store = ui.SettingsStoreFactory();
            var original = store.Load();
            original.AudioVolume = 0.61f;
            store.Save(original);
            ui.OpenInternalPage(InternalPage.Settings);
            var settings = ui.CanvasRoot.Find("DesktopSettings");
            settings.Find("SettingsSheet/OpenFilters").GetComponent<Button>().onClick.Invoke();
            var sheet = settings.Find("FilterSheet");
            Assert.IsTrue(sheet.gameObject.activeInHierarchy);
            Assert.IsFalse(settings.Find("SettingsSheet").gameObject.activeSelf);
            Assert.AreEqual(10, sheet.GetComponentsInChildren<Slider>().Length);
            Assert.AreEqual(0f, settings.GetComponent<Image>().color.a);

            var exposure = sheet.Find("ExposureRow/ExposureSlider").GetComponent<Slider>();
            var gamma = sheet.Find("GammaRow/GammaSlider").GetComponent<Slider>();
            Assert.AreEqual(1f, gamma.value);
            var baseline = ScreenshotCapture.CaptureStage(camera, 320, 180, ui.Canvas);
            exposure.value = -2f;
            var darker = ScreenshotCapture.CaptureStage(camera, 320, 180, ui.Canvas);
            try
            {
                Assert.Less(darker.GetPixel(85, 111).grayscale, baseline.GetPixel(85, 111).grayscale - 0.05f);
                // The opaque panel is rendered over both the original and the filtered camera image.
                Assert.That(Mathf.Abs(darker.GetPixel(276, 118).grayscale - baseline.GetPixel(276, 118).grayscale), Is.LessThan(0.03f));
            }
            finally
            {
                UnityEngine.Object.Destroy(baseline);
                UnityEngine.Object.Destroy(darker);
            }

            sheet.Find("ResetFilters").GetComponent<Button>().onClick.Invoke();
            var originalStage = ScreenshotCapture.CaptureStage(camera, 320, 180);
            var originalPixels = originalStage.GetPixels32();
            UnityEngine.Object.Destroy(originalStage);
            foreach (var slider in sheet.GetComponentsInChildren<Slider>())
            {
                var neutral = slider.value;
                slider.value = slider.maxValue;
                var preview = ScreenshotCapture.CaptureStage(camera, 320, 180);
                var pixels = preview.GetPixels32();
                UnityEngine.Object.Destroy(preview);
                var changed = 0;
                for (var index = 0; index < pixels.Length; index++)
                {
                    var a = originalPixels[index];
                    var b = pixels[index];
                    if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 5)
                        changed++;
                }
                Assert.Greater(changed, 50, slider.name + " should visibly change the camera image.");
                slider.value = neutral;
            }
            Assert.IsTrue(store.Load().DesktopFilter.IsNeutral);
            exposure.value = 0.55f;
            gamma.value = 0.85f;
            sheet.Find("ExposureRow/ResetExposure").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(0f, postFx.UserFilter.Exposure);
            Assert.AreEqual(-0.15f, postFx.UserFilter.Gamma, 0.001f);
            sheet.Find("SaveFilters").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(-0.15f, store.Load().DesktopFilter.Gamma, 0.001f);
            Assert.AreEqual(0.61f, store.Load().AudioVolume, 0.001f);

            sheet.Find("ResetFilters").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(postFx.UserFilter.IsNeutral);
            Assert.IsTrue(ui.HandleEscape());
            Assert.AreEqual(-0.15f, postFx.UserFilter.Gamma, 0.001f);
            ui.OpenInternalPage(InternalPage.Settings);
            settings.Find("SettingsSheet/OpenFilters").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(0.85f, gamma.value, 0.001f);
            sheet.Find("ResetFilters").GetComponent<Button>().onClick.Invoke();
            sheet.Find("SaveFilters").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(store.Load().DesktopFilter.IsNeutral);
            ui.CloseInternalPage();
        }

        [UnityTest]
        public IEnumerator HandleShortcut_UnconfiguredCustomEntry_ShowsMessageWithoutLaunch()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;

            var store = ui.SettingsStoreFactory();
            var settings = store.Load();
            settings.Shortcuts = settings.Shortcuts.Append(new ShortcutDefinition("blank", "空白", ShortcutActionType.Application)).ToArray();
            store.Save(settings);
            ui.SetHudExpanded(false, persist: false);
            ui.SetHudExpanded(true, persist: false);
            ui.HandleShortcut("blank");
            yield return null;

            Assert.AreEqual(0, executor.Executed.Count);
            Assert.IsNotEmpty(ui.LastShortcutMessage);
        }

        [UnityTest]
        public IEnumerator HandleShortcut_Shop_LaunchesConfiguredEntry()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;
            var store = new SettingsStore(Path.Combine(directory, "settings.json"));
            var settings = store.Load();
            var shop = Array.Find(settings.Shortcuts, entry => entry.Id == DefaultShortcuts.Shop);
            shop.Target = directory;
            shop.ActionType = ShortcutActionType.Folder;
            store.Save(settings);

            ui.HandleShortcut(HomeUIController.ShopId);
            yield return null;

            Assert.AreEqual(1, executor.Executed.Count);
            Assert.AreEqual(DefaultShortcuts.Shop, executor.Executed[0].Id);
        }

        [UnityTest]
        public IEnumerator Members_OpensCharactersPage()
        {
            yield return LoadHome();
            PrepareStore();
            var ui = HomeUIController.Instance;

            ui.HandleShortcut(HomeUIController.MembersId);
            yield return null;

            Assert.AreEqual(InternalPage.Characters, ui.CurrentInternalPage);
        }

    }
}
