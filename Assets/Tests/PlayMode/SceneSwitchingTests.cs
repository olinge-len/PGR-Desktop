using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PGRDesktop.Characters;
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
            Assert.AreEqual(stage.AllScenes.Count(scene => ui.Progress.OwnsScene(scene.Id)), rows.Count,
                "Only purchased and starter scenes are listed.");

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

            var target = stage.Get("homeland");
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

        [TestCase(5, 59, 59, true)]
        [TestCase(6, 0, 0, false)]
        [TestCase(18, 59, 59, false)]
        [TestCase(19, 0, 0, true)]
        [TestCase(0, 0, 0, true)]
        public void DawnWedding_UsesLocalHour(int hour, int minute, int second, bool night)
        {
            Assert.AreEqual(night, WeddingEnvironment.IsNight(new System.DateTime(2026, 12, 12, hour, minute, second)));
        }

        [UnityTest]
        public IEnumerator DawnWedding_RequiresItsSceneAndRestoresBothLenses()
        {
            yield return LoadHome();
            var ui = HomeUIController.Instance;
            var stage = Object.FindObjectOfType<HomeStageController>();
            var location = stage?.Get(LobbyActions.DawnWeddingSceneId);
            if (location == null)
                Assert.Ignore("The private wedding environment is not staged.");
            var local = new System.DateTime(2026, 12, 12, 18, 59, 59);
            stage.LocalClock = () => local;
            Assert.IsTrue(ui.CharacterSelection.SelectForCapture(LobbyActions.PyroathCharacterId, LobbyActions.PyroathDawnSkinId));
            Assert.IsTrue(stage.Show("hangar"));
            Assert.IsTrue(ui.HasLobbyAction(LobbyActions.DawnBoardAction));
            Assert.IsFalse(ui.HasLobbyAction(LobbyActions.DawnWeddingBoardAction));
            Assert.IsFalse(ui.TryPlayLobbyAction(LobbyActions.DawnWeddingBoardAction));
            Assert.IsTrue(stage.Show(location.Id));
            Assert.IsTrue(ui.HasLobbyAction(LobbyActions.DawnWeddingBoardAction));
            var environment = location.Root.GetComponent<WeddingEnvironment>();
            Assert.AreEqual(504, environment.Presets[0].Lightmaps.Renderers.Length);
            Assert.AreEqual(504, environment.Presets[1].Lightmaps.Renderers.Length);
            Assert.AreEqual(HomeStageController.NearPosition, stage.NearCamera.transform.position);
            Assert.AreEqual(1700f, stage.FarCamera.farClipPlane);
            var anchor = ui.CharacterSelection.Current.Root.transform.position;
            var cameraPosition = stage.NearCamera.transform.position;
            var pillar = environment.Atmosphere.First(r => r.name.Contains("Zhuzi") &&
                r.sharedMaterial.name == "UiMain3dLuxiya_14_B");
            Assert.AreEqual(0, pillar.sharedMaterial.GetVector("_Wind").z);
            var bakedVisibility = new MaterialPropertyBlock();
            foreach (var preset in environment.Presets)
            {
                preset.Lightmaps.Apply();
                pillar.GetPropertyBlock(bakedVisibility);
                Assert.AreEqual(1f, bakedVisibility.GetFloat("_UseShadowMask"));
                Assert.AreEqual(1f, bakedVisibility.GetFloat("_BakedShadowsOnly"));
            }
            environment.Presets[0].Lightmaps.Apply();
            Assert.IsTrue(environment.Atmosphere.Any(r => r.sharedMaterial.GetVector("_Wind").z > 0));
            var floor = environment.Atmosphere.Single(r => r.sharedMaterial.name == "UiMain3dLuxiya_10Dimian");
            Assert.AreEqual(floor.bounds.center.y, environment.FloorReflection.transform.position.y, 0.002f);
            Assert.AreEqual(1f, floor.sharedMaterial.GetFloat("_WeddingMirror"));
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                stage.FarCamera.Render();
                var mirror = new MaterialPropertyBlock();
                floor.GetPropertyBlock(mirror);
                Assert.AreEqual(1f, mirror.GetFloat("_FloorReflectionEnabled"));
                Assert.IsInstanceOf<RenderTexture>(mirror.GetTexture("_FloorReflectionTex"));
                Assert.IsFalse(floor.forceRenderingOff, "Rendering the mirror must restore the floor.");
            }
            var stars = environment.NightStars;
            Assert.AreEqual(4000, stars.GetComponent<MeshFilter>().sharedMesh.vertexCount);
            var cloud = environment.EffectTints.First(effect => effect.Renderer.name == "StarCloud02");
            Assert.IsFalse(cloud.Renderer.enabled);
            Assert.IsFalse(stars.activeSelf);
            var character = ui.CharacterSelection.Current.Root;
            var face = character.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.name.EndsWith("Face"));
            var dress = character.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name == "R6LuxiyaMd019371Upper");
            var lace = character.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Single(r => r.name == "R6LuxiyaMd019371Alpha01").sharedMaterials;
            Assert.AreEqual(1f, lace[0].GetFloat("_UseAlpha"));
            Assert.AreEqual(0.5f, lace[0].GetFloat("_Cutoff"), 0.001f);
            Assert.AreSame(lace[0].GetTexture("_MainTex"), lace[1].GetTexture("_MainTex"));
            Assert.AreEqual(lace[0].GetFloat("_Cutoff"), lace[1].GetFloat("_Cutoff"));
            var embroidery = dress.sharedMaterials[1];
            Assert.AreEqual(1f, embroidery.GetFloat("_FabricOutline"));
            Assert.Greater(embroidery.GetColor("_OutlineColor2").r, embroidery.GetColor("_OutlineColor").r);
            Assert.IsTrue(dress.sharedMaterial.HasProperty("_PGRSceneAmbientGain"),
                "The dress shader must consume both lighting presets, not only the skin shader.");
            const string fabricDaylight = "_PGRWeddingFabricDaylight";
            Assert.IsTrue(dress.sharedMaterial.HasProperty(fabricDaylight));
            Assert.IsFalse(face.sharedMaterial.HasProperty(fabricDaylight));
            var block = new MaterialPropertyBlock();
            face.GetPropertyBlock(block);
            var dayTint = block.GetVector("_PGRSceneLitTint");
            Assert.That(block.GetFloat("_PGRSceneAmbientGain"), Is.InRange(1.03f, 1.06f));
            dress.GetPropertyBlock(block);
            var dayDress = block.GetFloat("_PGRSceneAmbientGain");
            Assert.AreEqual(Mathf.Pow(2.0f, 0.22f), dayDress, 0.001f);
            Assert.AreEqual(1f, block.GetFloat(fabricDaylight));
            var key = stage.gameObject.scene.GetRootGameObjects().Select(o => o.GetComponent<Light>())
                .First(l => l != null && l.cullingMask == (1 << HomeStageController.CharacterLayer));
            Assert.AreEqual(1f, key.intensity, 0.001f);
            var changes = 0;
            stage.WeddingPresetChanged += () => changes++;
            local = local.Date.AddHours(19);
            // Run the live poll rather than opening or reloading the stage.
            yield return new WaitForSecondsRealtime(1.1f);
            Assert.AreEqual(1, changes);
            Assert.AreSame(environment.Presets[1].Sky, RenderSettings.skybox);
            Assert.IsTrue(stars.activeSelf && cloud.Renderer.enabled);
            cloud.Renderer.GetPropertyBlock(block);
            Assert.AreEqual(cloud.Night.a, block.GetColor("_TintColor").a, 0.001f);
            Assert.AreEqual(0.9f, key.intensity, 0.001f);
            face.GetPropertyBlock(block);
            Assert.AreNotEqual(dayTint, block.GetVector("_PGRSceneLitTint"));
            Assert.That(block.GetFloat("_PGRSceneAmbientGain"), Is.InRange(0.97f, 1.0f));
            dress.GetPropertyBlock(block);
            var nightDress = block.GetFloat("_PGRSceneAmbientGain");
            Assert.AreEqual(Mathf.Pow(0.76f, 0.22f), nightDress, 0.001f);
            Assert.AreEqual(0f, block.GetFloat(fabricDaylight));
            Assert.AreEqual(anchor, ui.CharacterSelection.Current.Root.transform.position);
            Assert.AreEqual(cameraPosition, stage.NearCamera.transform.position);
            local = local.Date.AddDays(1).AddHours(6);
            Assert.IsTrue(stage.RefreshWeddingClock());
            Assert.AreSame(environment.Presets[0].Sky, RenderSettings.skybox);
            Assert.IsFalse(stars.activeSelf || cloud.Renderer.enabled);
            Assert.IsFalse(stage.RefreshWeddingClock());
            stage.SetWeddingTimeOverride(true);
            Assert.AreEqual(1, environment.CurrentPreset);
            Assert.IsFalse(stage.RefreshWeddingClock());
            dress.GetPropertyBlock(block);
            Assert.AreEqual(nightDress, block.GetFloat("_PGRSceneAmbientGain"), 0.001f);
            Assert.AreEqual(cameraPosition, stage.NearCamera.transform.position);
            stage.SetWeddingTimeOverride(null);
            Assert.AreEqual(0, environment.CurrentPreset);
            dress.GetPropertyBlock(block);
            Assert.AreEqual(dayDress, block.GetFloat("_PGRSceneAmbientGain"), 0.001f);
            Assert.AreEqual(1f, block.GetFloat(fabricDaylight));
            Assert.IsTrue(ui.TryPlayLobbyAction(LobbyActions.DawnWeddingBoardAction));
            Assert.IsFalse(ui.Canvas.gameObject.activeSelf, "Action 5 hides the whole desktop UI immediately.");
            yield return new WaitForSeconds(0.35f);
            Assert.AreEqual(23f, stage.NearCamera.fieldOfView, 0.05f);
            Assert.AreEqual(23f, stage.FarCamera.fieldOfView, 0.05f);
            Assert.AreEqual(0.1f, stage.NearCamera.nearClipPlane, 0.001f, "The original close lens must not clip the hand.");
            var cinematic = Object.FindObjectOfType<WeddingCinematic>();
            local = local.Date.AddHours(19);
            Assert.IsTrue(stage.RefreshWeddingClock());
            Assert.AreSame(cinematic, Object.FindObjectOfType<WeddingCinematic>());
            Assert.AreEqual(23f, stage.NearCamera.fieldOfView, 0.05f);
            var bouquet = cinematic.Layers.Single(layer => layer.ActorMount == "WeaponCaseL");
            var mount = ui.CharacterSelection.Current.Root.GetComponentsInChildren<Transform>(true)
                .Single(bone => bone.name == "WeaponCaseL");
            Assert.AreEqual(3, bouquet.Target.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length);
            Assert.IsTrue(bouquet.Target.activeSelf);
            Assert.Less(Vector3.Distance(mount.position, bouquet.Target.transform.position), 0.001f);
            var hand = cinematic.Layers[0].Target.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(mesh => mesh.name == "R1Zhihuiguan01001Hand02");
            Assert.IsTrue(cinematic.Layers[0].Motion.legacy, "The player bundle must retain curves for direct sampling.");
            Assert.IsTrue(bouquet.Motion.legacy);
            Assert.IsTrue(cinematic.RingMotion.legacy);
            Assert.IsTrue(cinematic.HeldRingMotion.legacy);
            Assert.AreEqual(89.76667f, cinematic.HeldRingEnd, 0.001f);
            var heldBone = cinematic.HeldRing.Find("Root/RingBone");
            var wornBone = cinematic.Ring.Find("Root/RingBone");
            cinematic.Sample(82f);
            Assert.Less(heldBone.localScale.x, 0.01f, "The held ring has not yet been revealed.");
            cinematic.Sample(85f);
            Assert.AreEqual(1f, heldBone.localScale.x, 0.001f, "Lucia holds the ring before the exchange.");
            var ringHand = character.GetComponentsInChildren<Transform>(true).Single(b => b.name == "Bip001LHand");
            Assert.Less(Vector3.Distance(ringHand.position, cinematic.HeldRing.position), 0.001f);
            Assert.AreEqual(3, cinematic.HeldRing.GetComponentsInChildren<SkinnedMeshRenderer>().Length);
            Assert.AreEqual(0f, wornBone.localScale.x, 0.001f, "The later ring is still hidden.");
            var camera = stage.NearCamera;
            camera.transform.SetPositionAndRotation(new Vector3(-4.9615f, 1.3878f, 4.9554f),
                Quaternion.Euler(358.2475f, 206.0025f, 358.8713f));
            camera.fieldOfView = 15f;
            camera.aspect = 16f / 9f;
            cinematic.Sample(19f);
            AssertGloveInFrame(camera, hand);
            var leftHand = cinematic.Layers[0].Target.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(mesh => mesh.name == "R1Zhihuiguan01001Hand01");
            camera.transform.SetPositionAndRotation(new Vector3(-3.5328f, 1.1996f, 2.7203f),
                Quaternion.Euler(23.9482f, 171.8186f, 0.0155f));
            camera.fieldOfView = 18f;
            cinematic.Sample(90f);
            AssertGloveInFrame(camera, leftHand);
            Assert.IsTrue(cinematic.Ring.gameObject.activeInHierarchy);
            Assert.IsFalse(cinematic.HeldRing.gameObject.activeSelf, "Only the player's ring remains after the exchange.");
            Assert.Greater(wornBone.localScale.x, 0.1f);
            var animator = ui.CharacterSelection.Current.Animator;
            animator.Play(LobbyActions.StateHash(LobbyActions.DawnWeddingBoardAction), 0, 59f / 121.96667f);
            animator.Update(0f);
            cinematic.Sample(59f);
            Assert.IsFalse(bouquet.Target.activeSelf, "The original track hides the bouquet after the release.");
            camera.ResetAspect();
            Assert.IsTrue(stage.Show("hangar"));
            yield return null;
            Assert.AreEqual(20f, stage.NearCamera.fieldOfView, 0.01f);
            Assert.AreEqual(0.3f, stage.NearCamera.nearClipPlane, 0.001f);
            Assert.AreEqual(stage.Get("hangar").CameraFieldOfView, stage.FarCamera.fieldOfView, 0.01f);
            Assert.IsNull(Object.FindObjectOfType<WeddingCinematic>());
            Assert.IsTrue(ui.Canvas.gameObject.activeSelf, "Leaving the scene restores the desktop UI.");
            dress.GetPropertyBlock(block);
            Assert.AreEqual(1f, block.GetFloat("_PGRSceneAmbientGain"), 0.001f,
                "Leaving the wedding must remove its cloth lighting, not leave the last preset on the character.");
            Assert.AreEqual(0f, block.GetFloat(fabricDaylight));
            Assert.IsFalse(ui.TryPlayLobbyAction(LobbyActions.DawnWeddingBoardAction));
            Assert.IsTrue(stage.Show(location.Id));
            foreach (var natural in new[] { true, false })
            {
                Assert.IsTrue(ui.TryPlayLobbyAction(LobbyActions.DawnWeddingBoardAction));
                yield return new WaitForSeconds(0.35f);
                Assert.IsFalse(ui.Canvas.gameObject.activeSelf);
                if (natural)
                    animator.Play(LobbyActions.StateHash(LobbyActions.IdleState), 0, 0f);
                else
                    Assert.IsTrue(ui.TryPlayLobbyAction(LobbyActions.IdleState));
                yield return new WaitForSeconds(0.6f);
                Assert.IsTrue(ui.Canvas.gameObject.activeSelf, natural ? "Natural return" : "Cancel");
                Assert.IsNull(Object.FindObjectOfType<WeddingCinematic>());
            }
            Assert.IsTrue(ui.CharacterSelection.SelectForCapture(LobbyActions.PyroathCharacterId, "default"));
            Assert.IsTrue(stage.Show(location.Id));
            Assert.IsFalse(ui.HasLobbyAction(LobbyActions.DawnBoardAction));
            Assert.IsFalse(ui.HasLobbyAction(LobbyActions.DawnWeddingBoardAction));

            // Both objects are still under Stage until end of frame. A clock
            // refresh must not apply the day preset to the retired character.
            stage.SetWeddingTimeOverride(true);
            var retired = ui.CharacterSelection.Current.Root;
            Assert.IsTrue(ui.CharacterSelection.SelectForCapture(LobbyActions.PyroathCharacterId, LobbyActions.PyroathDawnSkinId));
            Assert.IsFalse(retired.activeSelf);
            var replacement = ui.CharacterSelection.Current.Root.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Single(r => r.name == "R6LuxiyaMd019371Upper");
            replacement.GetPropertyBlock(block);
            Assert.AreEqual(nightDress, block.GetFloat("_PGRSceneAmbientGain"), 0.001f);
            Assert.AreEqual(0f, block.GetFloat(fabricDaylight));
            stage.SetWeddingTimeOverride(false);
            replacement.GetPropertyBlock(block);
            Assert.AreEqual(dayDress, block.GetFloat("_PGRSceneAmbientGain"), 0.001f,
                "The new, visible skin must receive the daylight preset even on the same frame as its swap.");
            Assert.AreEqual(1f, block.GetFloat(fabricDaylight));
        }

        private static void AssertGloveInFrame(Camera camera, SkinnedMeshRenderer hand)
        {
            Assert.IsTrue(hand.gameObject.activeInHierarchy && hand.enabled && hand.updateWhenOffscreen);
            var mesh = new Mesh();
            try
            {
                hand.BakeMesh(mesh);
                var visible = mesh.vertices.Count(vertex =>
                {
                    var view = camera.WorldToViewportPoint(hand.transform.TransformPoint(vertex));
                    return view.z > camera.nearClipPlane && view.x > 0f && view.x < 1f && view.y > 0f && view.y < 1f;
                });
                Assert.Greater(visible, 100, "The sampled glove geometry must reach the frame.");
            }
            finally
            {
                Object.Destroy(mesh);
            }
        }
    }
}
