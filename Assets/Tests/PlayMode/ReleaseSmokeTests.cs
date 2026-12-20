using System.Collections;
using System.IO;
using NUnit.Framework;
using PGRDesktop.App;
using PGRDesktop.Home;
using PGRDesktop.Settings;
using PGRDesktop.Shortcuts;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PGRDesktop.Tests
{
    public class ReleaseSmokeTests
    {
        private static IEnumerator LoadHome()
        {
            var operation = SceneManager.LoadSceneAsync("Home");
            Assert.IsNotNull(operation);
            yield return operation;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Home_HasDefaultShortcutsAndInteractivePages()
        {
            yield return LoadHome();
            var ui = HomeUIController.Instance;
            Assert.IsNotNull(ui);
            foreach (var entry in DefaultShortcuts.Create())
            {
                Assert.IsNotNull(ui.GetShortcut(entry.Id));
            }
            Assert.IsNotNull(ui.GetShortcut(HomeUIController.MembersId));
            Assert.IsNotNull(ui.GetShortcut(HomeUIController.SettingsId));

            ui.OpenInternalPage(InternalPage.Settings);
            yield return null;
            Assert.IsNotNull(ui.DesktopSettings, "设置页应可用");
            ui.CloseInternalPage();

            ui.OpenInternalPage(InternalPage.Characters);
            yield return null;
            if (ui.CharacterSelection != null)
            {
                Assert.IsNotNull(ui.CharactersPanel);
                Assert.IsTrue(ui.CharactersPanel.activeSelf);
            }

            ui.OpenInternalPage(InternalPage.Scenes);
            yield return null;
            if (ui.ScenePanel != null)
            {
                Assert.IsTrue(ui.ScenePanel.activeSelf);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator RetiredScene_RestoresHangarAndRepairsPreference()
        {
            var settingsPath = Path.Combine(Application.persistentDataPath, "settings.json");
            var backup = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : null;
            try
            {
                var settings = UserSettings.CreateDefault();
                settings.SelectedSceneId = "holiday";
                new SettingsStore(settingsPath).Save(settings);

                yield return LoadHome();
                yield return null;
                yield return null;

                var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
                if (stage == null || stage.Get("hangar") == null)
                {
                    Assert.Ignore("private scene content is not imported in this checkout.");
                }

                Assert.AreEqual("hangar", stage.CurrentSceneId);
                Assert.AreEqual("hangar", new SettingsStore(settingsPath).Load().SelectedSceneId);
                var character = GameObject.Find("Stage/Character");
                Assert.IsNotNull(character);
                Assert.AreEqual(PGRDesktop.Scenes.HomeStageController.CharacterPosition, character.transform.position);
            }
            finally
            {
                if (backup != null)
                {
                    File.WriteAllText(settingsPath, backup);
                }
            }
        }

        [UnityTest]
        public IEnumerator HudToggle_HidesExtensionAndPersists()
        {
            yield return LoadHome();
            var ui = HomeUIController.Instance;
            Assert.IsNotNull(ui.HudExtension, "主界面应包含托盘容器");
            Assert.IsNotNull(ui.HudTrayExpanded, "展开态托盘应存在");
            Assert.IsNotNull(ui.HudTrayCollapsed, "收起态图标条应存在");
            Assert.IsNotNull(ui.HudToggleButton, "主界面应包含展开/收起按钮");

            var directory = Path.Combine(Path.GetTempPath(), "pgr-hud-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                ui.SettingsStoreFactory = () => new SettingsStore(Path.Combine(directory, "settings.json"));
                ui.SetMiniDockLayout(false);
                ui.SetHudExpanded(true, persist: false);
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.IsTrue(ui.HudTrayExpanded.activeSelf);
                Assert.IsTrue(ui.HudTrayCollapsed.activeSelf);

                ui.ToggleHud();
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.IsFalse(ui.HudTrayExpanded.activeSelf, "收起后带文字托盘应隐藏");
                Assert.IsTrue(ui.HudTrayCollapsed.activeSelf, "收起后图标条应显示");
                var stored = new SettingsStore(Path.Combine(directory, "settings.json")).Load();
                Assert.IsFalse(stored.HudExpanded);

                ui.ToggleHud();
                yield return new WaitForSecondsRealtime(0.3f);
                Assert.IsTrue(ui.HudTrayExpanded.activeSelf, "再次点击应重新展开");
                Assert.IsTrue(ui.HudTrayCollapsed.activeSelf);
                stored = new SettingsStore(Path.Combine(directory, "settings.json")).Load();
                Assert.IsTrue(stored.HudExpanded);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [UnityTest]
        public IEnumerator Escape_ClosesTopmostPage()
        {
            yield return LoadHome();
            var ui = HomeUIController.Instance;
            ui.SetHudExpanded(false, persist: false);

            ui.OpenInternalPage(InternalPage.Settings);
            yield return null;
            Assert.IsTrue(ui.HandleEscape(), "Esc 应关闭设置页");
            yield return null;
            Assert.IsFalse(ui.DesktopSettings.IsOpen);

            ui.OpenInternalPage(InternalPage.Characters);
            yield return null;
            if (ui.CharactersPanel != null)
            {
                Assert.IsTrue(ui.HandleEscape(), "Esc 应关闭角色页");
            }

            ui.OpenInternalPage(InternalPage.Scenes);
            yield return null;
            if (ui.ScenePanel != null)
            {
                Assert.IsTrue(ui.HandleEscape(), "Esc 应关闭场景面板");
            }

            Assert.IsFalse(ui.HandleEscape(), "没有打开的面板时应返回 false");
        }

        [UnityTest]
        public IEnumerator DisplaySettings_SaveAppliesVSyncAndFrameRateAcrossFocusChanges()
        {
            yield return LoadHome();
            var ui = HomeUIController.Instance;
            ui.OpenInternalPage(InternalPage.Settings);
            var desktopSettings = ui.DesktopSettings;
            var pacing = Object.FindObjectOfType<FocusPowerController>();
            Assert.IsNotNull(pacing);
            var originalFocus = pacing.IsFocused;
            var originalStore = desktopSettings.StoreFactory;
            var originalSettings = originalStore().Load();
            var path = Path.Combine(Path.GetTempPath(), "pgr-display-" + System.Guid.NewGuid().ToString("N") + ".json");
            var store = new SettingsStore(path);
            desktopSettings.StoreFactory = () => store;
            try
            {
                pacing.SetFocused(true);
                ui.OpenInternalPage(InternalPage.Settings);
                var sheet = ui.CanvasRoot.Find("DesktopSettings/SettingsSheet");
                var vSync = sheet.Find("VerticalSync").GetComponent<Button>();
                var rate = sheet.Find("FrameRate144").GetComponent<Button>();
                Assert.IsFalse(rate.interactable);
                vSync.onClick.Invoke();
                Assert.IsTrue(rate.interactable);
                rate.onClick.Invoke();
                desktopSettings.SaveButton.onClick.Invoke();
                Assert.AreEqual(144, store.Load().FrameRateLimit);
                Assert.IsFalse(store.Load().VerticalSync);
                Assert.AreEqual(0, QualitySettings.vSyncCount);
                Assert.AreEqual(144, Application.targetFrameRate);

                desktopSettings.Close();
                ui.OpenInternalPage(InternalPage.Settings);
                Assert.IsTrue(rate.interactable);
                vSync.onClick.Invoke();
                Assert.IsFalse(rate.interactable);
                desktopSettings.SaveButton.onClick.Invoke();
                Assert.IsTrue(store.Load().VerticalSync);
                Assert.AreEqual(144, store.Load().FrameRateLimit);
                Assert.AreEqual(1, QualitySettings.vSyncCount);

                pacing.SetFocused(false);
                Assert.AreEqual(0, QualitySettings.vSyncCount);
                Assert.AreEqual(pacing.UnfocusedFrameRate, Application.targetFrameRate);
                pacing.SetFocused(true);
                Assert.AreEqual(1, QualitySettings.vSyncCount);
                Assert.AreEqual(144, Application.targetFrameRate);
            }
            finally
            {
                desktopSettings.Close();
                desktopSettings.StoreFactory = originalStore;
                RuntimeSettings.ApplyAudio(originalSettings);
                AppShell.ApplyDisplaySettings(originalSettings);
                pacing.SetFocused(originalFocus);
                File.Delete(path);
                File.Delete(store.BackupPath);
            }
        }

        [UnityTest]
        public IEnumerator FocusController_LowersAndRestoresFrameRate()
        {
            var controllerObject = new GameObject("FocusController");
            var controller = controllerObject.AddComponent<FocusPowerController>();
            try
            {
                controller.Configure(60, 10);
                controller.SetFocused(false);
                yield return null;
                Assert.AreEqual(10, Application.targetFrameRate);

                controller.SetFocused(true);
                yield return null;
                Assert.AreEqual(60, Application.targetFrameRate);
                Assert.IsTrue(controller.IsFocused);
            }
            finally
            {
                Object.Destroy(controllerObject);
            }
        }

        [Test]
        public void RuntimeSettings_MutedSilencesAudio()
        {
            var settings = UserSettings.CreateDefault();
            settings.Muted = true;
            settings.AudioVolume = 0.8f;

            RuntimeSettings.ApplyAudio(settings);

            Assert.AreEqual(0f, AudioListener.volume);
        }

        [Test]
        public void RuntimeSettings_RespectsWindowedOverride()
        {
            var settings = UserSettings.CreateDefault();
            settings.FullScreen = true;
            settings.Width = 2560;
            settings.Height = 1440;

            var request = RuntimeSettings.ResolveScreen(settings, true, 2560, 1600);

            Assert.AreEqual(2560, request.Width);
            Assert.AreEqual(1440, request.Height);
            Assert.IsFalse(request.FullScreen);
            Assert.IsTrue(request.WindowedOverride);
        }

        [Test]
        public void RuntimeSettings_ClampsToDisplaySize()
        {
            var settings = UserSettings.CreateDefault();
            settings.Width = 7680;
            settings.Height = 4320;

            var request = RuntimeSettings.ResolveScreen(settings, false, 1920, 1080);

            Assert.AreEqual(1920, request.Width);
            Assert.AreEqual(1080, request.Height);
            Assert.IsTrue(request.FullScreen);
        }
    }
}
