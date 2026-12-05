using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PGRDesktop.Home;
using PGRDesktop.Scenes;
using PGRDesktop.Settings;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PGRDesktop.Tests
{
    /// <summary>
    /// Task 10: the scene switcher lists the real scenes, switches the active environment and
    /// remembers the choice across a reload.
    /// </summary>
    public class SceneSwitchingTests
    {
        private static IEnumerator LoadHome()
        {
            var operation = SceneManager.LoadSceneAsync("Home");
            Assert.IsNotNull(operation, "Home scene must be registered in the build settings.");
            yield return operation;
            yield return null;
        }

        private static string SettingsPath => Path.Combine(Application.persistentDataPath, "settings.json");

        [UnityTest]
        public IEnumerator ScenePanel_ListsScenesAndSwitches()
        {
            yield return LoadHome();
            var directory = Path.Combine(Path.GetTempPath(), "pgr-scene-switch-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            HomeUIController.Instance.SettingsStoreFactory = () => new SettingsStore(Path.Combine(directory, "settings.json"));
            try
            {

            var stage = Object.FindObjectOfType<HomeStageController>();
            if (stage == null || stage.AllScenes.Count == 0)
            {
                Assert.Ignore("private scene content is not imported in this checkout.");
            }

            var ui = HomeUIController.Instance;
            Assert.IsNotNull(ui.SceneButton, "A scene button must be available.");
            Assert.IsNotNull(ui.ScenePanel, "The scene panel must exist.");
            var hangar = stage.Get("hangar");
            var target = stage.Get("homeland");
            Assert.IsNotNull(target, "The Homeland environment must be registered with the local stage.");
            Assert.IsTrue(stage.Show(hangar.Id));
            var character = ui.CharacterSelection.Current.Root.transform;
            var hangarScale = character.localScale;
            var key = GameObject.Find("Directional Light-Day").transform;
            var hangarKey = key.rotation;

            ui.SceneButton.onClick.Invoke();
            Assert.IsTrue(ui.ScenePanel.activeSelf, "Clicking the scene button must open the panel.");

            ui.SceneSelection.Select(target.Id);
            Assert.AreEqual(hangar.Id, stage.CurrentSceneId);
            StringAssert.Contains("尚未解锁", ui.SceneSelection.LastError);
            Assert.IsNull(ui.ScenePanel.GetComponentsInChildren<UnityEngine.UI.Button>()
                .FirstOrDefault(button => button.name == "SceneRow_" + target.Id));
            Assert.IsTrue(ui.Progress.TryPurchase("scene:homeland", out var message), message);
            ui.SceneButton.onClick.Invoke();
            ui.SceneButton.onClick.Invoke();

            var rows = ui.ScenePanel.GetComponentsInChildren<UnityEngine.UI.Button>()
                .Where(button => button.gameObject.name.StartsWith("SceneRow_"))
                .ToList();
            Assert.AreEqual(stage.AllScenes.Count, rows.Count, "Every scene must get a card.");

            Assert.IsNull(stage.Get("holiday"));
            Assert.IsNull(stage.Get("flowercreek"));
            var row = rows.First(button => button.gameObject.name == "SceneRow_" + target.Id);
            row.onClick.Invoke();
            var deadline = Time.realtimeSinceStartup + 3f;
            while (stage.CurrentSceneId != target.Id && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.AreEqual(target.Id, stage.CurrentSceneId, "Clicking a card must switch the active scene.");
            Assert.IsTrue(target.Root.activeInHierarchy, "The selected environment must be active.");
            foreach (var other in stage.AllScenes.Where(scene => scene.Id != target.Id))
            {
                Assert.IsFalse(other.Root.activeInHierarchy, "Only one environment may be active.");
            }

            Assert.IsFalse(ui.ScenePanel.activeSelf, "The panel closes after a selection.");

            var fadeDeadline = Time.realtimeSinceStartup + 2f;
            while (ui.SceneFade != null && ui.SceneFade.IsFading && Time.realtimeSinceStartup < fadeDeadline)
            {
                yield return null;
            }

            Assert.IsNotNull(ui.SceneFade, "场景切换应有淡入淡出遮罩");
            Assert.Less(ui.SceneFade.Alpha, 0.05f, "切换结束后遮罩必须回到透明");
            Assert.AreEqual(target.CameraPosition, Camera.main.transform.position);
            Assert.AreEqual(target.SkyboxMaterial, RenderSettings.skybox);
            var lightmaps = target.Root.GetComponent<SceneLightmapSet>();
            Assert.AreEqual(27, lightmaps.Renderers.Length);
            var properties = new MaterialPropertyBlock();
            lightmaps.Renderers[0].GetPropertyBlock(properties);
            Assert.AreSame(lightmaps.LightmapColors[0], properties.GetTexture("_LightMap"));
            Assert.AreEqual(hangarScale, character.localScale);
            Assert.AreEqual(HomeStageController.CharacterPosition, character.position);
            Assert.AreEqual(HomeStageController.NearPosition, stage.NearCamera.transform.position);
            Assert.AreEqual(1 << HomeStageController.CharacterLayer, stage.NearCamera.cullingMask);
            Assert.AreEqual(0, stage.FarCamera.cullingMask & stage.NearCamera.cullingMask);
            var light = key.GetComponent<Light>();
            Assert.AreEqual(target.CharacterLighting.KeyIntensity, light.intensity);
            Assert.AreEqual(target.CharacterLighting.KeyColor, light.color);
            Assert.Less(Quaternion.Angle(Quaternion.Euler(target.CharacterLighting.Pitch,
                stage.NearCamera.transform.eulerAngles.y, 0f), key.rotation), 0.1f);

            Assert.IsTrue(stage.Show(hangar.Id));
            Assert.AreEqual(hangar.CameraPosition, Camera.main.transform.position);
            Assert.IsNull(RenderSettings.skybox);
            Assert.AreEqual(hangarScale, character.localScale);
            Assert.AreEqual(hangar.CharacterLighting.KeyIntensity, light.intensity);
            Assert.AreEqual(hangar.CharacterLighting.KeyColor, light.color);
            Assert.Less(Quaternion.Angle(hangarKey, key.rotation), 0.1f);
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [UnityTest]
        public IEnumerator SavedScene_IsRestoredOnLoad()
        {
            yield return LoadHome();

            var stage = Object.FindObjectOfType<HomeStageController>();
            if (stage == null || stage.AllScenes.Count == 0)
            {
                Assert.Ignore("private scene content is not imported in this checkout.");
            }

            var target = stage.AllScenes.Last();
            var backup = File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath) : null;
            var directory = Path.Combine(Path.GetTempPath(), "pgr-scene-restore-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
            var store = new SettingsStore(SettingsPath);
            var settings = store.Load();
            settings.SelectedSceneId = target.Id;
            store.Save(settings);

            HomeUIController.ProgressPathOverride = Path.Combine(directory, "progress.json");
            yield return LoadHome();
            Assert.AreEqual("hangar", HomeUIController.Instance.SceneSelection.CurrentSceneId);
            Assert.IsTrue(HomeUIController.Instance.Progress.TryPurchase("scene:homeland", out var message), message);
            yield return LoadHome();
            yield return null;

            var reloadedStage = Object.FindObjectOfType<HomeStageController>();
            Assert.AreEqual(target.Id, reloadedStage.CurrentSceneId, "The last selected scene must be restored.");
            Assert.IsTrue(reloadedStage.Get(target.Id).Root.activeInHierarchy);
            }
            finally
            {
                HomeUIController.ProgressPathOverride = null;
                Directory.Delete(directory, true);
                if (backup != null)
                {
                    File.WriteAllText(SettingsPath, backup);
                }
                else if (File.Exists(SettingsPath))
                {
                    File.Delete(SettingsPath);
                }
            }
        }
    }
}
