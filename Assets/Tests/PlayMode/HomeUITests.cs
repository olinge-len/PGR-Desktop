using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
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
    /// <summary>
    /// Desktop home layout and stable entry ids.
    /// </summary>
    public class HomeUITests
    {
        private static IEnumerator LoadHome()
        {
            var operation = SceneManager.LoadSceneAsync("Home");
            Assert.IsNotNull(operation, "Home scene must be registered in the build settings.");
            yield return operation;
            for (var frame = 0; frame < 120 && HomeUIController.Instance?.CharacterSelection == null; frame++)
                yield return null;
            Assert.IsNotNull(HomeUIController.Instance?.CharacterSelection, "Home must finish initializing before interaction.");
            yield return null;
        }

        private static Rect ScreenRect(RectTransform rectTransform)
        {
            var corners = new Vector3[4];
            rectTransform.GetWorldCorners(corners);
            var camera = rectTransform.GetComponentInParent<Canvas>().worldCamera;
            var points = corners.Select(corner => RectTransformUtility.WorldToScreenPoint(camera, corner)).ToArray();
            return Rect.MinMaxRect(points.Min(point => point.x), points.Min(point => point.y),
                points.Max(point => point.x), points.Max(point => point.y));
        }

        [UnityTest]
        public IEnumerator LobbyTriggers_PlayEntranceAndPointerActionsThroughTheActualAnimator()
        {
            yield return LoadHome();

            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            if (selection?.Catalog.Get(LobbyActions.PyroathCharacterId) == null)
            {
                Assert.Ignore("Pyroath private content is not imported in this checkout.");
            }
            Assert.IsTrue(selection.SelectForCapture(LobbyActions.PyroathCharacterId, "default"), selection.LastError);
            var animator = selection.Current.Animator;
            if (!animator.HasState(0, LobbyActions.StateHash(LobbyActions.Enter)))
            {
                Assert.Ignore("Pyroath lobby actions are not imported in this checkout.");
            }

            animator.Update(0f);
            home.UpdateLobbyActivity(Time.unscaledTimeAsDouble, new DesktopActivity(true, 0));
            animator.Update(0f);
            animator.Update(0.2f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.Enter));

            var pointer = new PointerEventData(EventSystem.current);
            for (var index = 0; index < 3; index++)
            {
                home.CharacterArea.OnPointerDown(pointer);
                home.CharacterArea.OnPointerUp(pointer);
                home.CharacterArea.OnPointerClick(pointer);
            }
            animator.Update(0f);
            animator.Update(0.2f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.RapidClick));
            yield return null;
            var voice = selection.Current.Root.transform.Find("Lobby Preview Voice");
            Assert.AreEqual(LobbyActions.RapidClick, voice.GetComponent<AudioSource>().clip.name);

            var distance = Mathf.Max(1, Mathf.Min(Screen.width, Screen.height)) * 0.05f;
            home.CharacterArea.OnPointerDown(pointer);
            yield return new WaitForSecondsRealtime(0.18f);
            for (var index = 0; index < 3; index++)
            {
                pointer.position = new Vector2(index % 2 == 0 ? distance : 0f, 0f);
                home.CharacterArea.OnDrag(pointer);
            }
            home.CharacterArea.OnPointerUp(pointer);
            animator.Update(0f);
            animator.Update(0.2f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.Shake));
            Assert.IsNotNull(selection.Current.Root.transform.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(node => node.name == "FxR6LuxiyaBoardAct1001HuoL"));
        }

        [UnityTest]
        public IEnumerator LobbyTriggers_PlayLongSessionThroughTheActualAnimator()
        {
            yield return LoadHome();

            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            if (selection?.Catalog.Get(LobbyActions.PyroathCharacterId) == null)
            {
                Assert.Ignore("Pyroath private content is not imported in this checkout.");
            }
            Assert.IsTrue(selection.SelectForCapture(LobbyActions.PyroathCharacterId, "default"), selection.LastError);
            var animator = selection.Current.Animator;
            if (!animator.HasState(0, LobbyActions.StateHash(LobbyActions.ExternalActivity)))
            {
                Assert.Ignore("Pyroath lobby actions are not imported in this checkout.");
            }

            animator.Update(0f);
            var inputOutsideLobby = new DesktopActivity(false, 0);
            for (var second = 0; second <= 1799; second++)
            {
                home.UpdateLobbyActivity(second, inputOutsideLobby);
            }
            animator.Update(0.2f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.IdleState));

            home.UpdateLobbyActivity(1800, inputOutsideLobby);
            animator.Update(0f);
            animator.Update(0.2f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.ExternalActivity));
        }

        [UnityTest]
        public IEnumerator PyroathLobbyPreview_PlaysEachActionAndReturnsToIdle()
        {
            yield return LoadHome();

            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            if (selection?.Catalog.Get(LobbyActions.PyroathCharacterId) == null)
            {
                Assert.Ignore("Pyroath private content is not imported in this checkout.");
            }

            Assert.IsTrue(selection.SelectForCapture(LobbyActions.PyroathCharacterId, "default"), selection.LastError);
            yield return null;

            var animator = selection.Current.Animator;
            if (!animator.HasState(0, LobbyActions.StateHash("BoardAct0201")))
            {
                Assert.Ignore("Pyroath lobby actions are not imported in this checkout.");
            }

            home.OpenInternalPage(InternalPage.Characters);
            var panel = home.CharactersPanel.transform;
            var sheet = panel.Find("CharacterSheet");
            sheet.Find("LobbyPreviewToggle").GetComponent<Button>().onClick.Invoke();

            var options = sheet.Find("CharacterViewport/CharacterOptions");
            var buttons = options.GetComponentsInChildren<Button>().Where(button => button.gameObject.activeInHierarchy).ToArray();
            Assert.AreEqual(11, buttons.Length);
            var anchor = selection.Current.Root.transform;
            var position = anchor.localPosition;
            foreach (var action in LobbyActions.All)
            {
                var button = buttons.Single(item => item.name == action.State);
                Assert.AreEqual(action.Label, button.GetComponentInChildren<Text>().text);
                button.onClick.Invoke();
                animator.Update(0f);
                animator.Update(0.2f);
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(action.State), action.State);

                var clip = animator.GetCurrentAnimatorClipInfo(0).Single().clip;
                Assert.AreEqual(action.State, clip.name);
                Assert.IsFalse(clip.isLooping, action.State);
                for (var sample = 0; sample < 8; sample++)
                {
                    animator.Update(clip.length / 8f);
                    foreach (var renderer in anchor.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        var center = anchor.InverseTransformPoint(renderer.bounds.center);
                        Assert.That(center.sqrMagnitude, Is.InRange(0f, 16f), action.State + " " + renderer.name);
                        Assert.That(renderer.bounds.size.sqrMagnitude, Is.InRange(0.0001f, 100f), action.State + " " + renderer.name);
                    }
                }

                animator.Update(0.25f);
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.IdleState), action.State);
                Assert.AreEqual(position, anchor.localPosition, action.State);
            }

            var first = buttons.Single(item => item.name == "BoardAct0201");
            first.onClick.Invoke();
            animator.Update(0f);
            animator.Update(0.5f);
            first.onClick.Invoke();
            animator.Update(0f);
            Assert.Less(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 0.001f, "Clicking again restarts the action.");
            buttons.Single(item => item.name == "LobbyPreviewIdle").onClick.Invoke();
            animator.Update(0f);
            animator.Update(0.2f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.IdleState));
        }

        [UnityTest]
        public IEnumerator PyroathLobbyPreview_SecondaryMotionSettlesWithSubtleFringeShadows()
        {
            yield return LoadHome();
            var selection = HomeUIController.Instance.CharacterSelection;
            if (selection?.Catalog.Get(LobbyActions.PyroathCharacterId) == null)
                Assert.Ignore("Pyroath private content is not imported in this checkout.");
            Assert.IsTrue(selection.SelectForCapture(LobbyActions.PyroathCharacterId, "default"));
            var root = selection.Current.Animator.transform;
            Assert.IsNotNull(selection.Current.Root.GetComponentInChildren<FringeShadow>(),
                "Pyroath retains a restrained local fringe shadow.");
            var motion = root.GetComponent<PyroathChestMotion>();
            Assert.IsTrue(motion != null && motion.enabled);
            motion.enabled = false;
            var spine = root.Find("Root/Bip001/Bip001Pelvis/Bip001Spine/Bip001Spine1/Bip001Spine2");
            var bones = new[] { spine.Find("OppeinBoneL00"), spine.Find("OppeinBoneR00") };
            var neutral = bones.Select(b => b.localRotation).ToArray();
            motion.Apply(1f / 60f);
            root.position += Vector3.up * 0.025f;
            motion.Apply(1f / 60f);
            for (int i = 0; i < bones.Length; i++)
                Assert.That(Quaternion.Angle(neutral[i], bones[i].localRotation), Is.InRange(4.2f, 8.01f));
            for (int frame = 0; frame < 90; frame++)
            {
                motion.RestoreAnimatedPose();
                motion.Apply(1f / 60f);
            }
            for (int i = 0; i < bones.Length; i++)
                Assert.Less(Quaternion.Angle(neutral[i], bones[i].localRotation), 0.06f);

            var face = root.GetComponentInChildren<FaceLightingBasis>().GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            face.GetPropertyBlock(block);
            var capture = ScreenshotCapture.CaptureStage(Camera.main, 640, 360);
            face.GetPropertyBlock(block);
            Assert.That(block.GetFloat("_PGRFringeStrength"), Is.EqualTo(0.26f).Within(0.001f));
            Assert.IsNotNull(block.GetTexture("_PGRFringeDepth"));
            var projection = block.GetMatrix("_PGRFringeProjection");
            var projectionDepthAxis = ((Vector3)projection.GetRow(2)).normalized;
            var faceRight = ((Vector3)block.GetVector("_PGRFaceRight")).normalized;
            Assert.That(Mathf.Abs(Vector3.Dot(projectionDepthAxis, faceRight)), Is.LessThan(0.001f),
                "Fringe contact shadows must not slide toward either cheek.");
            Object.Destroy(capture);
        }

        [UnityTest]
        public IEnumerator PyroathLobbyPreview_PlaysAuthoredCameraAndRestoresStage()
        {
            yield return LoadHome();

            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            if (selection?.Catalog.Get(LobbyActions.PyroathCharacterId) == null ||
                Resources.Load<TextAsset>("PyroathLobby/Camera/BoardAct1006") == null)
            {
                Assert.Ignore("Pyroath lobby presentation assets are not imported in this checkout.");
            }

            Assert.IsTrue(selection.SelectForCapture(LobbyActions.PyroathCharacterId, "default"), selection.LastError);
            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            Assert.IsTrue(stage.Show("hangar"));
            home.OpenInternalPage(InternalPage.Characters);
            var sheet = home.CharactersPanel.transform.Find("CharacterSheet");
            sheet.Find("LobbyPreviewToggle").GetComponent<Button>().onClick.Invoke();
            var buttons = sheet.Find("CharacterViewport/CharacterOptions").GetComponentsInChildren<Button>();
            var character = selection.Current.Root.transform;
            var head = character.GetComponentsInChildren<Transform>().Single(bone => bone.name == "Bip001Head");
            var hips = character.GetComponentsInChildren<Transform>().Single(bone => bone.name == "Bip001");
            var initialScale = hips.lossyScale;
            var camera = stage.NearCamera;
            var far = stage.FarCamera;
            var originalFarPosition = far.transform.position;
            var originalFarRotation = far.transform.rotation;
            var originalCamera = camera.transform.position;
            var originalRotation = camera.transform.rotation;
            var originalFov = camera.fieldOfView;
            var originalAnchor = character.position;
            var animator = selection.Current.Animator;
            var fade = home.CanvasRoot.Find("LobbyPreviewFade").GetComponent<CanvasGroup>();
            Object.FindObjectOfType<FocusPowerController>()?.Configure(60, 60);

            foreach (var action in LobbyActions.All)
            {
                buttons.Single(button => button.name == action.State).onClick.Invoke();
                animator.Play(LobbyActions.StateHash(action.State), 0, 0f);
                animator.Update(0f);
                yield return null;
                var voice = character.Find("Lobby Preview Voice").GetComponent<AudioSource>();
                Assert.AreEqual(action.State, voice.clip.name);
                Assert.Greater(voice.clip.length, 0f);
                Assert.IsTrue(voice.isPlaying, action.State);

                var darkest = 0f;
                var nearest = float.PositiveInfinity;
                var maxPush = 0f;
                var maxYaw = 0f;
                var maxRoll = 0f;
                for (var sample = 1; sample < 90; sample++)
                {
                    animator.Play(LobbyActions.StateHash(action.State), 0, sample / 90f);
                    animator.Update(0f);
                    yield return null;
                    var displacement = Quaternion.Inverse(originalRotation) * (camera.transform.position - originalCamera);
                    var angles = (Quaternion.Inverse(originalRotation) * camera.transform.rotation).eulerAngles;
                    bool hasTranslation = action.State == LobbyActions.Unattended || action.State == LobbyActions.AfterAppClose;
                    if (hasTranslation)
                    {
                        maxPush = Mathf.Max(maxPush, displacement.z);
                        maxYaw = Mathf.Max(maxYaw, Mathf.Abs(Mathf.DeltaAngle(0f, angles.y)));
                        maxRoll = Mathf.Max(maxRoll, Mathf.Abs(Mathf.DeltaAngle(0f, angles.z)));
                        Assert.That(displacement.x, Is.EqualTo(0f).Within(0.001f));
                    }
                    else Assert.AreEqual(originalCamera, camera.transform.position, $"{action.State} sample {sample}");
                    if (action.State == LobbyActions.Board3)
                    {
                        var tilt = Quaternion.Angle(originalRotation, camera.transform.rotation);
                        Assert.Less(tilt, 4.8f, $"{action.State} sample {sample}");
                        if (sample == 44)
                            Assert.Greater(tilt, 4f, "The close-up includes the authored downward pitch.");
                    }
                    else if (!hasTranslation)
                        Assert.AreEqual(originalRotation, camera.transform.rotation, $"{action.State} sample {sample}");
                    Assert.AreEqual(originalFov, camera.fieldOfView, $"{action.State} sample {sample}");
                    var viewport = camera.WorldToViewportPoint(head.position);
                    var farDisplacement = Quaternion.Inverse(originalFarRotation) * (far.transform.position - originalFarPosition);
                    Assert.That(Vector3.Distance(displacement, farDisplacement), Is.LessThan(0.002f), action.State);
                    Assert.That(Quaternion.Angle(Quaternion.Inverse(originalRotation) * camera.transform.rotation,
                        Quaternion.Inverse(originalFarRotation) * far.transform.rotation), Is.LessThan(0.1f), action.State);
                    Assert.That(Vector3.Distance(hips.lossyScale, initialScale), Is.LessThan(0.001f), action.State);
                    Assert.AreEqual(originalAnchor, character.position, action.State);
                    if (fade.alpha < 0.5f)
                        nearest = Mathf.Min(nearest, viewport.z);
                    darkest = Mathf.Max(darkest, fade.alpha);
                    if (action.State == "BoardAct1001" && sample == 8)
                    {
                        var tablet = character.Find("FxR6LuxiyaBoardAct1001Pingban/G/pingban");
                        Assert.IsNotNull(tablet);
                        Assert.IsTrue(tablet.gameObject.activeInHierarchy);
                        Assert.AreEqual(PGRDesktop.Scenes.HomeStageController.CharacterLayer, tablet.gameObject.layer);
                        Assert.Greater(tablet.GetComponent<MeshFilter>().sharedMesh.vertexCount, 0);
                        Assert.Greater(tablet.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0), 0);
                        var data = character.Find("FxR6LuxiyaBoardAct1001Pingban/G/pingban1").GetComponent<MeshRenderer>();
                        Assert.AreEqual(TextureWrapMode.Repeat, data.sharedMaterial.mainTexture.wrapMode);
                        Assert.Greater(data.sharedMaterial.renderQueue, tablet.GetComponent<MeshRenderer>().sharedMaterial.renderQueue);
                    }
                    if (action.State == "BoardAct1001" && sample == 30)
                    {
                        var gift = character.GetComponentsInChildren<MeshFilter>().Single(filter => filter.name == "Lihe");
                        Assert.AreEqual("Bip001LHand", gift.transform.parent.parent.name);
                        Assert.Greater(gift.sharedMesh.vertexCount, 0);
                        Assert.Greater(gift.sharedMesh.GetIndexCount(0), 0);
                        var material = gift.GetComponent<MeshRenderer>().sharedMaterial;
                        Assert.AreEqual("PGRDesktop/Lobby Effect", material.shader.name);
                        Assert.IsNotNull(material.mainTexture);
                    }
                    if (action.State == "BoardAct1003" && sample == 5)
                    {
                        var sparks = character.GetComponentsInChildren<ParticleSystem>().Where(particle => particle.name == "Jianshe").ToArray();
                        CollectionAssert.AreEquivalent(new[] { "Bip001LCalf", "Bip001RCalf" },
                            sparks.Select(particle => particle.transform.parent.parent.parent.name));
                        foreach (var spark in sparks)
                        {
                            var flakes = spark.GetComponent<ParticleSystemRenderer>();
                            Assert.AreEqual(ParticleSystemRenderMode.Mesh, flakes.renderMode);
                            Assert.Greater(flakes.mesh.vertexCount, 4);
                            Assert.IsTrue(spark.main.startRotation3D);
                        }
                    }
                    if (action.State == "BoardAct1006" && sample == 7)
                    {
                        var glass = character.Find("FxR6LuxiyaBoardAct1001Sping/Boli");
                        Assert.IsNotNull(glass);
                        Assert.IsTrue(glass.gameObject.activeInHierarchy);
                        Assert.AreEqual(4, glass.GetComponentsInChildren<ParticleSystem>().Length);
                    }
                }
                Assert.Greater(nearest, camera.nearClipPlane, action.State);
                TestContext.WriteLine($"{action.State}: closest visible head {nearest:F3} m.");
                if (action.State == "BoardAct1006" || action.State == "BoardAct1007")
                {
                    Assert.Greater(darkest, 0.95f, action.State);
                    bool unattended = action.State == LobbyActions.Unattended;
                    Assert.That(maxPush, Is.EqualTo(unattended ? 0.20f : 0.32f).Within(0.025f), action.State);
                    Assert.That(maxYaw, Is.EqualTo(unattended ? 8.82f : 1.24f).Within(0.4f), action.State);
                    Assert.That(maxRoll, Is.EqualTo(unattended ? 0f : 0.81f).Within(0.15f), action.State);
                }
                buttons.Single(button => button.name == "LobbyPreviewIdle").onClick.Invoke();
                yield return new WaitForSeconds(0.25f);
                Assert.AreEqual(originalAnchor, character.position, action.State);
                Assert.AreEqual(originalCamera, camera.transform.position, action.State);
                Assert.AreEqual(originalFarPosition, far.transform.position, action.State);
                Assert.Less(Quaternion.Angle(originalFarRotation, far.transform.rotation), 0.01f, action.State);
                Assert.Less(Quaternion.Angle(originalRotation, camera.transform.rotation), 0.01f, action.State);
                Assert.AreEqual(0f, fade.alpha, action.State);
                Assert.IsNull(character.Find("Lobby Preview Voice"), action.State);
                Assert.IsFalse(character.GetComponentsInChildren<Transform>(true)
                    .Any(node => node.name.StartsWith("FxR6LuxiyaBoardAct1001")), action.State);
            }

            var approach = buttons.Single(button => button.name == "BoardAct0201");
            var idle = buttons.Single(button => button.name == "LobbyPreviewIdle");
            approach.onClick.Invoke();
            animator.Play(LobbyActions.StateHash("BoardAct0201"), 0, 0.65f);
            animator.Update(0f);
            yield return null;
            var closeUpAnchor = character.position;
            buttons.Single(button => button.name == "BoardAct1001").onClick.Invoke();
            Assert.AreEqual(closeUpAnchor, character.position, "Switching previews must keep the shared character mount.");
            idle.onClick.Invoke();
            animator.Update(0.04f);
            yield return null;
            Assert.IsTrue(animator.IsInTransition(0), "Returning from the close-up blends into idle.");
            Assert.AreEqual(originalCamera, camera.transform.position);
            Assert.AreEqual(originalRotation, camera.transform.rotation);
            yield return new WaitForSeconds(0.25f);
            Assert.AreEqual(originalAnchor, character.position);

            buttons.Single(button => button.name == "BoardAct1001").onClick.Invoke();
            yield return null;
            var otherScene = stage.AllScenes.FirstOrDefault(scene => scene.Id != "hangar") ?? stage.Get("hangar");
            Assert.IsTrue(stage.Show(otherScene.Id));
            yield return null;
            Assert.AreEqual(otherScene.CameraPosition, far.transform.position);
            Assert.AreEqual(originalCamera, camera.transform.position);
            Assert.AreEqual(originalAnchor, character.position);
            Assert.AreEqual(0f, fade.alpha);
            Assert.IsNull(character.Find("Lobby Preview Voice"));
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.IdleState));
        }

        [UnityTest]
        public IEnumerator AssistantReturn_FiltersShopAndRestoresOwnedSkinOnce()
        {
            yield return LoadHome();
            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            const string selena = "selena-pianissimo";
            if (selection?.Catalog.Get(selena) == null || selection.Catalog.Get("pyroath")?.GetSkin("shimmer") == null)
                Assert.Ignore("Both local character packs are required.");
            var path = Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json");
            var store = new SettingsStore(path);
            home.SettingsStoreFactory = () => store;
            selection.Initialize(selection.Catalog, Object.FindObjectOfType<CharacterManager>(), () => store,
                Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>(), home.Progress.OwnsSkin);
            try
            {
                Assert.IsTrue(selection.SelectCharacter("pyroath", persist: false));
                Assert.IsFalse(selection.RotateAssistant());
                home.OpenInternalPage(InternalPage.Shop);
                home.ShowShopCategory(ShopCategory.Skin);
                var shimmer = home.CanvasRoot.Find("ShopPage").GetComponentsInChildren<Button>()
                    .Single(button => button.name == "Purchase_Shimmer");
                Assert.IsTrue(home.Progress.TryPurchase("character:" + selena, out var message), message);
                Assert.IsTrue(selection.SelectCharacter(selena, persist: false));
                Assert.IsFalse(shimmer.gameObject.activeInHierarchy);
                shimmer.onClick.Invoke();
                Assert.AreEqual(9000, home.Progress.Balance);
                Assert.IsTrue(selection.SelectCharacter("pyroath", persist: false));
                Assert.IsTrue(shimmer.gameObject.activeInHierarchy);
                shimmer.onClick.Invoke();
                Assert.IsTrue(selection.SelectSkin("shimmer"));
                var lobby = new DesktopActivity(true, 0);
                var external = new DesktopActivity(false, 0, externalAppFocused: true);
                home.UpdateLobbyActivity(1, lobby);
                home.UpdateLobbyActivity(2, external);
                home.UpdateLobbyActivity(3, lobby);
                Assert.AreEqual("pyroath", selection.CurrentCharacterId);
                home.CloseInternalPage();
                home.UpdateLobbyActivity(4, lobby);
                Assert.AreEqual(selena, selection.CurrentCharacterId);
                home.UpdateLobbyActivity(5, new DesktopActivity(false, 0));
                home.UpdateLobbyActivity(6, lobby);
                Assert.AreEqual(selena, selection.CurrentCharacterId);
                Assert.IsTrue(home.TryPlayLobbyAction(LobbyActions.IdleState));
                home.UpdateLobbyActivity(7, external);
                var deadline = Time.realtimeSinceStartup + 3f;
                while (selection.CurrentCharacterId == selena && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                    home.UpdateLobbyActivity(8, lobby);
                }
                Assert.AreEqual("shimmer", selection.CurrentSkinId);
                Assert.AreEqual(8000, home.Progress.Balance);

                home.OpenInternalPage(InternalPage.Characters);
                home.CharactersPanel.GetComponentsInChildren<Button>().Single(button => button.name == "AssistantRotation")
                    .onClick.Invoke();
                Assert.IsTrue(new SettingsStore(path).Load().DisableAssistantRotation);
                home.CloseInternalPage();
                home.UpdateLobbyActivity(9, external);
                home.UpdateLobbyActivity(10, lobby);
                Assert.AreEqual("shimmer", selection.CurrentSkinId);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + SettingsStore.BackupSuffix);
            }
        }

        [UnityTest]
        public IEnumerator CharacterCards_UseIndependentGamePortraits()
        {
            var portraits = new[] { "pyroath", "pyroath_default", "pyroath_shimmer", "selena-pianissimo", "selena-pianissimo_default" };
            if (portraits.All(id => Resources.Load<Texture2D>("CharacterPortraits/" + id) == null))
                Assert.Ignore("The local game portraits are required.");

            yield return LoadHome();
            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            Assert.IsTrue(selection.SelectCharacter("pyroath", persist: false), selection.LastError);
            home.OpenInternalPage(InternalPage.Characters);
            AssertPortraits(home.CharacterButtons, "pyroath");
            AssertPortraits(home.SkinButtons, "pyroath_default");
            Assert.IsFalse(selection.SelectCharacter("selena-pianissimo", persist: false));
            Assert.IsFalse(selection.SelectSkin("shimmer", persist: false));

            home.ShopButton.onClick.Invoke();
            Assert.AreEqual(InternalPage.Shop, home.CurrentInternalPage);
            Assert.IsFalse(home.CharactersPanel.activeSelf);
            var shop = home.CanvasRoot.Find("ShopPage");
            var buttons = shop.GetComponentsInChildren<Button>(true);
            var balance = shop.GetComponentsInChildren<Text>().Single(label => label.name == "BlackCardBalance");
            Assert.AreEqual("10,000", balance.text);
            Assert.AreEqual(1, balance.transform.parent.GetComponentsInChildren<Text>().Length);
            Assert.IsNotNull(balance.transform.parent.Find("BlackCardIcon").GetComponent<Image>().sprite);
            var purchase = buttons.Single(button => button.name == "Purchase_Selena");
            Assert.AreEqual("Selena", purchase.transform.parent.GetComponentInChildren<RawImage>().texture.name);
            purchase.onClick.Invoke();
            purchase.onClick.Invoke();
            Assert.IsFalse(purchase.interactable);
            Assert.AreEqual("9,000", balance.text);
            buttons.Single(button => button.name == "ShopTab_Skin").onClick.Invoke();
            buttons.Single(button => button.name == "Purchase_Shimmer").onClick.Invoke();
            buttons.Single(button => button.name == "ShopTab_Scene").onClick.Invoke();
            var homeland = buttons.Single(button => button.name == "Purchase_Homeland");
            var art = homeland.transform.parent.GetComponentInChildren<RawImage>().texture;
            var wideArt = Resources.Load<Texture2D>("Shop/HomelandWide");
            Assert.AreEqual(wideArt != null ? "HomelandWide" : "Homeland", art.name);
            Assert.Greater(art.width, art.height);
            homeland.onClick.Invoke();
            Assert.AreEqual("7,000", balance.text);
            Assert.That(home.HandleEscape());
            Assert.IsFalse(shop.gameObject.activeSelf);
            home.OpenInternalPage(InternalPage.Characters);
            AssertPortraits(home.CharacterButtons, "pyroath", "selena-pianissimo");
            AssertPortraits(home.SkinButtons, "pyroath_default", "pyroath_shimmer");
            Assert.IsTrue(selection.SelectCharacter("selena-pianissimo", persist: false), selection.LastError);
            AssertPortraits(home.CharacterButtons, "pyroath", "selena-pianissimo");
            AssertPortraits(home.SkinButtons, "selena-pianissimo_default");

            if (selection.Catalog.Get("liv-jimeng") != null)
            {
                home.ShopButton.onClick.Invoke();
                home.ShowShopCategory(ShopCategory.Character);
                var livPurchase = shop.GetComponentsInChildren<Button>(true)
                    .Single(button => button.name == "Purchase_LivJimeng");
                Assert.AreEqual("LivJimeng", livPurchase.transform.parent.GetComponentInChildren<RawImage>().texture.name);
                livPurchase.onClick.Invoke();
                home.OpenInternalPage(InternalPage.Characters);
                Assert.IsTrue(selection.SelectCharacter("liv-jimeng", persist: false), selection.LastError);
                AssertPortraits(home.CharacterButtons, "pyroath", "selena-pianissimo", "liv-jimeng");
                AssertPortraits(home.SkinButtons, "liv-jimeng_default");
            }
        }

        [UnityTest]
        public IEnumerator YaoxianShop_PurchasesEquipsAndPersistsOnlyForSelena()
        {
            const string characterId = "selena-pianissimo";
            const string skinId = "yaoxian";
            var path = Path.Combine(Path.GetTempPath(), "pgr-yaoxian-" + System.Guid.NewGuid().ToString("N") + ".json");
            var previous = HomeUIController.ProgressPathOverride;
            HomeUIController.ProgressPathOverride = path;
            try
            {
                yield return LoadHome();
                var home = HomeUIController.Instance;
                var selection = home.CharacterSelection;
                if (selection?.Catalog.Get(characterId)?.GetSkin(skinId) == null)
                    Assert.Ignore("Yaoxian private content is required.");

                home.OpenInternalPage(InternalPage.Shop);
                var shop = home.CanvasRoot.Find("ShopPage");
                shop.GetComponentsInChildren<Button>().Single(button => button.name == "Purchase_Selena").onClick.Invoke();
                home.ShowShopCategory(ShopCategory.Skin);
                Assert.IsFalse(shop.GetComponentsInChildren<Button>().Any(button => button.name == "Purchase_Yaoxian"));
                Assert.IsTrue(selection.SelectCharacter(characterId, persist: false), selection.LastError);
                Assert.IsFalse(selection.SelectSkin(skinId, persist: false));
                home.OpenInternalPage(InternalPage.Shop);
                home.ShowShopCategory(ShopCategory.Skin);
                var purchase = shop.GetComponentsInChildren<Button>().Single(button => button.name == "Purchase_Yaoxian");
                Assert.IsFalse(shop.GetComponentsInChildren<Button>().Any(button => button.name == "Purchase_Shimmer"));
                var art = purchase.transform.parent.GetComponentInChildren<RawImage>();
                Assert.AreEqual("Yaoxian", art.texture.name);
                Assert.AreEqual(256, art.texture.width);
                Assert.AreEqual(512, art.texture.height);
                Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), art.uvRect);
                var balance = home.Progress.Balance;
                purchase.onClick.Invoke();
                purchase.onClick.Invoke();
                Assert.AreEqual(balance - 1000, home.Progress.Balance);
                Assert.IsFalse(purchase.interactable);
                Assert.IsTrue(selection.SelectSkin(skinId, persist: false), selection.LastError);
                home.OpenInternalPage(InternalPage.Characters);
                AssertPortraits(home.SkinButtons, "selena-pianissimo_default", "selena-pianissimo_yaoxian");
                home.Progress.Flush();
                var restored = new ShopProgress(path);
                Assert.AreEqual(balance - 1000, restored.Balance);
                Assert.IsTrue(restored.OwnsSkin(characterId, skinId, "default"));
            }
            finally
            {
                HomeUIController.ProgressPathOverride = previous;
            }
        }

        [UnityTest]
        public IEnumerator YaoxianLighting_SwitchesClothAndReflectionWithoutMovingCharacter()
        {
            yield return LoadHome();
            var home = HomeUIController.Instance;
            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            var selection = home.CharacterSelection;
            if (selection?.Catalog.Get("selena-pianissimo")?.GetSkin("yaoxian") == null ||
                stage.Get("dawn-wedding") == null || stage.Get("homeland") == null)
                Assert.Ignore("Yaoxian and private scenes are required.");
            Assert.IsTrue(selection.SelectForCapture("selena-pianissimo", "yaoxian"), selection.LastError);
            var root = selection.Current.Root.transform;
            var cloth = root.GetComponentsInChildren<SkinnedMeshRenderer>()
                .First(node => node.name.EndsWith("Upper01") || node.name.EndsWith("Upper02"));
            var block = new MaterialPropertyBlock();
            var lit = Shader.PropertyToID("_PGRSceneLitTint");
            var reflection = Shader.PropertyToID("_PGRSceneReflectionTint");
            Assert.IsTrue(stage.Show("hangar"));
            var pivot = root.position;
            var camera = stage.NearCamera.transform.position;
            cloth.GetPropertyBlock(block);
            var hangar = block.GetVector(lit);
            Assert.AreEqual(Vector4.one, block.GetVector(reflection));
            Assert.IsTrue(stage.Show("homeland"));
            cloth.GetPropertyBlock(block);
            Assert.That(block.GetVector(lit).z, Is.GreaterThan(hangar.z));
            Assert.That(block.GetVector(reflection).z, Is.GreaterThan(1f));
            stage.SetWeddingTimeOverride(false);
            Assert.IsTrue(stage.Show("dawn-wedding"));
            cloth.GetPropertyBlock(block);
            var daylight = block.GetVector(lit);
            Assert.That(block.GetVector(reflection).x, Is.GreaterThan(1f));
            stage.SetWeddingTimeOverride(true);
            cloth.GetPropertyBlock(block);
            Assert.That(block.GetVector(lit).x, Is.LessThan(daylight.x));
            Assert.That(block.GetVector(reflection).z, Is.GreaterThan(1f));
            Assert.AreEqual(pivot, root.position);
            Assert.AreEqual(camera, stage.NearCamera.transform.position);
            Assert.IsTrue(stage.Show("hangar"));
            cloth.GetPropertyBlock(block);
            Assert.AreEqual(hangar, block.GetVector(lit));
            Assert.AreEqual(Vector4.one, block.GetVector(reflection));
        }

        [UnityTest]
        public IEnumerator RadianceLobby_PurchaseAndPlayOriginalActionsInBothScenes()
        {
            yield return LoadHome();
            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            const string skinId = LobbyActions.PyroathRadianceSkinId;
            var skin = selection?.Catalog.Get(LobbyActions.PyroathCharacterId)?.GetSkin(skinId);
            if (skin == null || stage?.Get("homeland") == null)
                Assert.Ignore("Radiance and Homeland private content are required.");

            Assert.IsTrue(selection.SelectCharacter(LobbyActions.PyroathCharacterId, persist: false), selection.LastError);
            Assert.IsFalse(selection.SelectSkin(skinId, persist: false));
            home.ShopButton.onClick.Invoke();
            var shop = home.CanvasRoot.Find("ShopPage");
            shop.GetComponentsInChildren<Button>(true).Single(button => button.name == "ShopTab_Skin").onClick.Invoke();
            yield return null;
            var scroll = shop.GetComponentInChildren<ScrollRect>();
            Assert.AreEqual("Product_Radiance", scroll.content.Cast<Transform>().First(card => card.gameObject.activeSelf).name);
            Assert.IsTrue(scroll.verticalScrollbar.gameObject.activeInHierarchy);
            var purchase = shop.GetComponentsInChildren<Button>().Single(button => button.name == "Purchase_Radiance");
            Assert.AreEqual("Radiance", purchase.transform.parent.GetComponentInChildren<RawImage>().texture.name);
            var balance = home.Progress.Balance;
            purchase.onClick.Invoke();
            Assert.AreEqual(balance - 1000, home.Progress.Balance);
            Assert.IsFalse(purchase.interactable);
            Assert.IsTrue(selection.SelectSkin(skinId, persist: false), selection.LastError);
            Assert.AreEqual("光耀颂赞", skin.DisplayName);
            home.OpenInternalPage(InternalPage.Characters);
            AssertPortraits(home.SkinButtons, "pyroath_default", "pyroath_radiance");

            var character = selection.Current.Root.transform;
            var animator = selection.Current.Animator;
            Assert.IsFalse(animator.HasState(0, LobbyActions.StateHash("UiStand1")));
            Assert.AreEqual(16, character.GetComponentsInChildren<SkinnedMeshRenderer>().Length);
            Assert.IsNotNull(character.GetComponentInChildren<FringeShadow>());
            Assert.IsNotNull(character.GetComponent<ShimmerFringeTransparency>());
            Assert.That(character.GetComponentsInChildren<ShimmerBoneMotion>().Length, Is.GreaterThan(30));
            var head = character.GetComponentsInChildren<Transform>().Single(node => node.name == "Bip001Head");
            var anchor = character.position;
            var camera = stage.NearCamera;
            var cameraRotation = camera.transform.rotation;
            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(clip => clip.name);
            Object.FindObjectOfType<FocusPowerController>()?.Configure(60, 60);
            animator.speed = 0f;
            var fade = home.CanvasRoot.Find("LobbyPreviewFade").GetComponent<CanvasGroup>();
            foreach (var action in LobbyActions.All)
            {
                var samples = new[] { 0.08f, 0.5f, 0.73f, 0.92f };
                var framing = new Vector3[samples.Length];
                for (var scene = 0; scene < 2; scene++)
                {
                    Assert.IsTrue(stage.Show(scene == 0 ? "hangar" : "homeland"));
                    Assert.IsTrue(home.TryPlayLobbyAction(action.State));
                    for (var index = 0; index < samples.Length; index++)
                    {
                        animator.Play(LobbyActions.StateHash(action.State), 0, samples[index]);
                        animator.Update(0f);
                        yield return null;
                        Assert.AreEqual(action.State, animator.GetCurrentAnimatorClipInfo(0).Single().clip.name);
                        Assert.Greater(clips[action.State].length, 10f);
                        var voice = character.Find("Lobby Preview Voice")?.GetComponent<AudioSource>();
                        Assert.IsNotNull(voice, $"{action.State}, scene {scene}, sample {samples[index]}");
                        Assert.AreEqual(action.State, voice.clip.name);
                        Assert.Greater(voice.clip.length, 0f);
                        Assert.AreEqual(anchor, character.position);
                        var viewport = camera.WorldToViewportPoint(head.position);
                        if (fade.alpha < 0.5f)
                            Assert.Greater(viewport.z, camera.nearClipPlane, action.State);
                        if (scene == 0)
                            framing[index] = viewport;
                        else
                            Assert.That(Vector3.Distance(framing[index], viewport), Is.LessThan(0.001f), action.State);

                        if (action.State == LobbyActions.Board3 && index == 1)
                            Assert.Greater(Quaternion.Angle(cameraRotation, camera.transform.rotation), 3f);
                        if (action.State == LobbyActions.TrustIncrease && index == 0)
                            Assert.IsNotNull(character.Find("FxR6LuxiyaBoardAct1001Pingban/G/pingban"));
                        if (action.State == LobbyActions.Unattended && index == 0)
                            Assert.IsNotNull(character.Find("FxR6LuxiyaBoardAct1001Sping/Boli"));
                    }
                }
            }
            Assert.IsTrue(stage.Show("hangar"));
            yield return null;
            Assert.IsNull(character.Find("Lobby Preview Voice"));
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.IdleState));
        }

        [UnityTest]
        public IEnumerator DawnOath_PurchaseAndPlayBoardFourInBothScenes()
        {
            yield return LoadHome();
            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            const string skin = LobbyActions.PyroathDawnSkinId;
            const string state = LobbyActions.DawnBoardAction;
            if (selection?.Catalog.Get(LobbyActions.PyroathCharacterId)?.GetSkin(skin) == null || stage?.Get("homeland") == null)
                Assert.Ignore("Dawn Oath and Homeland private content are required.");

            Assert.IsTrue(selection.SelectCharacter(LobbyActions.PyroathCharacterId, persist: false), selection.LastError);
            Assert.IsFalse(home.TryPlayLobbyAction(state));
            Assert.IsFalse(selection.SelectSkin(skin, persist: false));
            home.ShopButton.onClick.Invoke();
            var shop = home.CanvasRoot.Find("ShopPage");
            shop.GetComponentsInChildren<Button>(true).Single(button => button.name == "ShopTab_Skin").onClick.Invoke();
            var purchase = shop.GetComponentsInChildren<Button>().Single(button => button.name == "Purchase_DawnOath");
            Assert.AreEqual("DawnOath", purchase.transform.parent.GetComponentInChildren<RawImage>().texture.name);
            var balance = home.Progress.Balance;
            purchase.onClick.Invoke();
            Assert.AreEqual(balance - 5000, home.Progress.Balance);
            Assert.IsTrue(selection.SelectSkin(skin, persist: false), selection.LastError);
            home.OpenInternalPage(InternalPage.Characters);
            AssertPortraits(home.SkinButtons, "pyroath_default", "pyroath_dawn-oath");

            var root = selection.Current.Root.transform;
            var animator = selection.Current.Animator;
            var head = root.GetComponentsInChildren<Transform>().Single(node => node.name == "Bip001Head");
            var wedding = root.GetComponent<LobbyPerformance>().FindState(LobbyActions.DawnWeddingBoardAction);
            Assert.AreEqual(wedding != null, animator.HasState(0, LobbyActions.StateHash(LobbyActions.DawnWeddingBoardAction)));
            if (wedding != null)
                Assert.AreEqual(LobbyActions.DawnWeddingSceneId, wedding.RequiredSceneId);
            Assert.IsFalse(animator.HasState(0, LobbyActions.StateHash("UiStand1")));
            Assert.That(root.GetComponentsInChildren<ShimmerBoneMotion>().Length, Is.GreaterThan(20));
            Object.FindObjectOfType<FocusPowerController>()?.Configure(60, 60);
            animator.speed = 0f;
            var framing = Vector3.zero;
            foreach (var scene in new[] { "hangar", "homeland" })
            {
                Assert.IsTrue(stage.Show(scene));
                var camera = stage.NearCamera;
                var homePosition = camera.transform.localPosition;
                Assert.IsTrue(home.TryPlayLobbyAction(state));
                animator.Play(LobbyActions.StateHash(state), 0, 0.42f);
                animator.Update(0f);
                yield return null;
                Assert.That(animator.GetCurrentAnimatorClipInfo(0).Single().clip.length, Is.EqualTo(27.3f).Within(0.25f));
                Assert.That(Vector3.Distance(camera.transform.localPosition, homePosition), Is.GreaterThan(0.01f));
                var projected = camera.WorldToViewportPoint(head.position);
                Assert.That(projected.z, Is.GreaterThan(camera.nearClipPlane));
                if (scene == "hangar")
                    framing = projected;
                else
                    Assert.That(Vector3.Distance(framing, projected), Is.LessThan(0.001f));
                Assert.AreSame(Resources.Load<AudioClip>("PyroathLobby/Voice/" + state),
                    root.Find("Lobby Preview Voice").GetComponent<AudioSource>().clip);
            }
            var settingsPath = Path.Combine(Path.GetTempPath(), "pgr-dawn-" + System.Guid.NewGuid() + ".json");
            var previousStore = home.SettingsStoreFactory;
            var store = new SettingsStore(settingsPath);
            home.SettingsStoreFactory = () => store;
            try
            {
                var draft = store.Load();
                draft.ShowLobbySubtitles = true;
                store.Save(draft);
                foreach (var code in new[] { "ja", "ca" })
                {
                    home.OpenInternalPage(InternalPage.Settings);
                    home.CanvasRoot.Find("DesktopSettings/SettingsSheet/LobbyVoiceLanguage")
                        .GetComponent<Button>().onClick.Invoke();
                    home.DesktopSettings.SaveButton.onClick.Invoke();
                    home.DesktopSettings.Close();
                    Assert.IsTrue(home.TryPlayLobbyAction(state));
                    animator.Play(LobbyActions.StateHash(state), 0, 0f);
                    animator.Update(0f);
                    yield return null;
                    yield return null;
                    var voice = root.Find("Lobby Preview Voice").GetComponent<AudioSource>();
                    var clip = Resources.Load<AudioClip>($"PyroathLobby/Voice/{code}/{state}");
                    Assert.IsNotNull(clip);
                    Assert.AreSame(clip, voice.clip);
                    voice.timeSamples = 5 * voice.clip.frequency;
                    yield return null;
                    yield return null;
                    var caption = home.CanvasRoot.Find("LobbySubtitle/Label").GetComponent<Text>();
                    StringAssert.StartsWith("指挥官，今天的待办事项", caption.text);
                }
            }
            finally
            {
                home.SettingsStoreFactory = previousStore;
                File.Delete(settingsPath);
                File.Delete(settingsPath + SettingsStore.BackupSuffix);
            }
        }

        private static void AssertPortraits(IEnumerable<Button> buttons, params string[] expected)
        {
            var portraits = buttons.Select(button => button.GetComponentInChildren<RawImage>()).ToArray();
            Assert.That(portraits.All(image => image != null && image.texture != null));
            CollectionAssert.AreEquivalent(expected, portraits.Select(image => image.texture.name));
            foreach (var image in portraits)
                Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), image.uvRect);
        }

        [UnityTest]
        public IEnumerator ShopGift_PlaysTrustActionForEachActiveCharacterAndCanBeBoughtAgain()
        {
            yield return LoadHome();
            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            const string selena = "selena-pianissimo";
            if (selection?.Catalog.Get(selena) == null || selection.Catalog.Get(LobbyActions.PyroathCharacterId)?.GetSkin("shimmer") == null)
                Assert.Ignore("Pyroath, Shimmer and Selena private content are required.");

            Assert.IsTrue(home.Progress.TryPurchase("character:" + selena, out var unlockCharacter), unlockCharacter);
            Assert.IsTrue(home.Progress.TryPurchase("skin:pyroath/shimmer", out var unlockSkin), unlockSkin);
            var skins = new List<(string, string)>
            {
                (LobbyActions.PyroathCharacterId, "default"), (LobbyActions.PyroathCharacterId, "shimmer"), (selena, "default")
            };
            if (selection.Catalog.Get("alpha-nimian") != null)
            {
                Assert.IsTrue(home.Progress.TryPurchase("character:alpha-nimian", out var unlockAlpha), unlockAlpha);
                skins.Add(("alpha-nimian", "default"));
            }
            var radiance = LobbyActions.PyroathRadianceSkinId;
            if (selection.Catalog.Get(LobbyActions.PyroathCharacterId).GetSkin(radiance) != null)
            {
                Assert.IsTrue(home.Progress.TryPurchase("skin:pyroath/" + radiance, out var unlockRadiance), unlockRadiance);
                skins.Add((LobbyActions.PyroathCharacterId, radiance));
            }
            foreach (var (characterId, skinId) in skins)
            {
                Assert.IsTrue(selection.SelectForCapture(characterId, skinId), selection.LastError);
                var recipient = selection.Current;
                var animator = recipient.Animator;
                animator.Update(0f);
                var balance = home.Progress.Balance;
                home.ShopButton.onClick.Invoke();
                var shop = home.CanvasRoot.Find("ShopPage");
                var buttons = shop.GetComponentsInChildren<Button>(true);
                var giftTab = buttons.Single(button => button.name == "ShopTab_Gift");
                var gift = buttons.Single(button => button.name == "Purchase_TrustGift");

                animator.enabled = false;
                giftTab.onClick.Invoke();
                Assert.IsFalse(gift.interactable);
                gift.onClick.Invoke();
                Assert.AreEqual(balance, home.Progress.Balance);
                Assert.IsTrue(shop.gameObject.activeSelf);
                animator.enabled = true;

                giftTab.onClick.Invoke();
                Assert.IsTrue(gift.interactable);
                var labels = gift.GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
                CollectionAssert.AreEquivalent(new[] { "购买并赠送", "100" }, labels);
                gift.onClick.Invoke();
                gift.onClick.Invoke();
                Assert.AreEqual(balance - 100, home.Progress.Balance);
                Assert.IsFalse(shop.gameObject.activeSelf);
                Assert.AreSame(recipient, selection.Current);

                animator.Update(0.2f);
                yield return null;
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.TrustIncrease));
                var voice = recipient.Root.transform.Find("Lobby Preview Voice");
                Assert.IsNotNull(voice);
                Assert.AreEqual(LobbyActions.TrustIncrease, voice.GetComponent<AudioSource>().clip.name);
            }
        }

        [UnityTest]
        public IEnumerator SelenaLobbyPreview_PlaysVoicePropsAndSharedFraming()
        {
            yield return LoadHome();
            const string selena = "selena-pianissimo";
            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            if (selection?.Catalog.Get(selena) == null || stage?.Get("homeland") == null)
                Assert.Ignore("Selena and Homeland private content are required.");

            Assert.IsTrue(home.Progress.TryPurchase("character:selena-pianissimo", out var message), message);
            Assert.IsTrue(selection.SelectCharacter(selena, persist: false), selection.LastError);
            Assert.AreEqual("泛用式·终", selection.Catalog.Get(selena).GetSkin(selection.Current.SkinId).DisplayName);
            var character = selection.Current.Root.transform;
            var animator = selection.Current.Animator;
            var performance = character.GetComponent<LobbyPerformance>();
            Assert.AreEqual(LobbyActions.All.Count, performance.Actions.Length);
            Assert.IsFalse(animator.HasState(0, LobbyActions.StateHash("UiStand1")));
            Assert.AreEqual("BoardAct1007", performance.ResolveEvent(LobbyActions.ExternalActivity));
            Assert.AreEqual("BoardAct1005", performance.ResolveEvent(LobbyActions.AfterAppClose));
            home.OpenInternalPage(InternalPage.Characters);
            var sheet = home.CharactersPanel.transform.Find("CharacterSheet");
            sheet.Find("LobbyPreviewToggle").GetComponent<Button>().onClick.Invoke();
            var buttons = sheet.Find("CharacterViewport/CharacterOptions").GetComponentsInChildren<Button>();
            Assert.IsFalse(buttons.Any(button => button.name == "UiStand1"));
            var fade = home.CanvasRoot.Find("LobbyPreviewFade").GetComponent<CanvasGroup>();
            var head = character.GetComponentsInChildren<Transform>().Single(node => node.name == "Bip001Head");
            var camera = stage.NearCamera;
            var anchor = character.position;
            var cameraRotation = camera.transform.rotation;
            Object.FindObjectOfType<FocusPowerController>()?.Configure(60, 60);
            animator.speed = 0f;

            var clips = animator.runtimeAnimatorController.animationClips.ToDictionary(clip => clip.name);
            foreach (var action in performance.Actions)
            {
                if (action.EffectMotion != null)
                    Assert.IsTrue(action.EffectMotion.legacy, action.State);
                var length = clips[action.State].length;
                var times = new[] { 0f, 0.50f, 0.92f, 5f, 9f, length * 0.64f }.Where(time => time < length).ToArray();
                var positions = new Vector3[times.Length];
                var fades = new float[times.Length];
                for (var scene = 0; scene < 2; scene++)
                {
                    Assert.IsTrue(stage.Show(scene == 0 ? "hangar" : "homeland"));
                    buttons.Single(button => button.name == action.State).onClick.Invoke();
                    for (var sample = 0; sample < times.Length; sample++)
                    {
                        var time = times[sample];
                        animator.Play(LobbyActions.StateHash(action.State), 0, time / length);
                        animator.Update(0f);
                        yield return null;
                        Assert.AreEqual(anchor, character.position, action.State);
                        var viewport = camera.WorldToViewportPoint(head.position);
                        Assert.Greater(viewport.z, camera.nearClipPlane, action.State);
                        if (scene == 0)
                        {
                            positions[sample] = viewport;
                            fades[sample] = fade.alpha;
                        }
                        else
                        {
                            Assert.That(Vector3.Distance(positions[sample], viewport), Is.LessThan(0.0001f), action.State);
                            Assert.AreEqual(fades[sample], fade.alpha, 0.0001f, action.State);
                        }

                        if (sample == 0)
                        {
                            var voice = character.Find("Lobby Preview Voice").GetComponent<AudioSource>();
                            Assert.AreEqual(action.State, voice.clip.name);
                            Assert.Greater(voice.clip.length, 0f);
                            Assert.IsTrue(voice.isPlaying, action.State);
                        }
                        if (time == 0.50f && action.State is "BoardAct1004" or "BoardAct1006")
                            Assert.Greater(fade.alpha, 0.98f, action.State);
                        if (time == 5f && action.State == "BoardAct1005")
                            Assert.AreEqual(5.88f, Quaternion.Angle(cameraRotation, camera.transform.rotation), 0.2f);
                        if (time == 9f && action.State == "BoardAct0203")
                        {
                            var instrument = character.GetComponentsInChildren<SkinnedMeshRenderer>()
                                .Single(renderer => renderer.name == "FxSailinnacelloMd010012");
                            Assert.IsNotNull(instrument.sharedMesh);
                            Assert.Greater(instrument.bounds.size.sqrMagnitude, 0.001f);
                        }
                        if (time == 0.92f && action.State == "BoardAct1001")
                        {
                            var gift = character.GetComponentsInChildren<MeshRenderer>().Single(renderer => renderer.name == "yuanweihua");
                            Assert.IsTrue(gift.enabled);
                            Assert.AreEqual("WeaponCase1", gift.transform.parent.parent.parent.name);
                        }
                    }
                }
            }

            Assert.IsTrue(stage.Show("hangar"));
            yield return null;
            Assert.AreEqual(0f, fade.alpha);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.IdleState));
            Assert.IsNull(character.Find("Lobby Preview Voice"));
            Assert.AreEqual(1, character.GetComponentsInChildren<LobbyPerformance>().Length);
            Assert.IsTrue(selection.SelectCharacter(LobbyActions.PyroathCharacterId, persist: false));
            Assert.AreEqual("hangar", stage.CurrentSceneId);
        }

        [UnityTest]
        public IEnumerator PyroathLobbyPreview_HomelandKeepsHangarCloseUpDistance()
        {
            yield return LoadHome();
            var home = HomeUIController.Instance;
            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            if (stage?.Get("homeland") == null || home.CharacterSelection?.Catalog.Get(LobbyActions.PyroathCharacterId) == null)
            {
                Assert.Ignore("Homeland and Pyroath private content are required.");
            }

            Assert.IsTrue(home.CharacterSelection.SelectForCapture(LobbyActions.PyroathCharacterId, "default"));
            home.OpenInternalPage(InternalPage.Characters);
            Object.FindObjectOfType<FocusPowerController>()?.Configure(60, 60);
            var character = home.CharacterSelection.Current;
            var animator = character.Animator;
            var bones = character.Root.GetComponentsInChildren<Transform>();
            var landmarks = new[] { "Bip001Head", "Bip001", "Bip001Neck" }
                .Select(name => bones.Single(bone => bone.name == name)).ToArray();
            var fade = home.CanvasRoot.Find("LobbyPreviewFade").GetComponent<CanvasGroup>();
            const int samples = 45;
            var baseline = new Vector3[samples, landmarks.Length];
            var baselineFade = new float[samples];
            animator.speed = 0f;

            foreach (var state in LobbyActions.All.Select(action => action.State).Prepend(LobbyActions.IdleState))
            {
                var maxDifference = 0f;
                for (var scene = 0; scene < 2; scene++)
                {
                    Assert.IsTrue(stage.Show(scene == 0 ? "hangar" : "homeland"));
                    if (state != LobbyActions.IdleState)
                        Assert.IsTrue(home.TryPlayLobbyAction(state));

                    for (var frame = 0; frame < samples; frame++)
                    {
                        animator.Play(LobbyActions.StateHash(state), 0, frame / (float)samples);
                        animator.Update(0f);
                        yield return null;
                        for (var point = 0; point < landmarks.Length; point++)
                        {
                            var viewport = stage.NearCamera.WorldToViewportPoint(landmarks[point].position);
                            if (scene == 0)
                                baseline[frame, point] = viewport;
                            else
                            {
                                var delta = baseline[frame, point] - viewport;
                                maxDifference = Mathf.Max(maxDifference, Mathf.Abs(delta.x), Mathf.Abs(delta.y));
                            }
                        }

                        if (scene == 0)
                            baselineFade[frame] = fade.alpha;
                        else
                            Assert.That(fade.alpha, Is.EqualTo(baselineFade[frame]).Within(0.002f), state);
                    }
                }

                TestContext.WriteLine($"{state}: maximum normalized x/y difference {maxDifference:P3}.");
                Assert.Less(maxDifference, 0.005f, state);
            }

            animator.speed = 1f;
        }

        [UnityTest]
        public IEnumerator ShortcutIds_AreUniqueAndPresent()
        {
            yield return LoadHome();

            var controller = HomeUIController.Instance;
            Assert.IsNotNull(controller, "Home scene must contain a HomeUIController.");

            var ids = controller.Shortcuts.Select(shortcut => shortcut.ShortcutId).ToList();
            Assert.AreEqual(ids.Count, ids.Distinct().Count(), "Shortcut ids must be unique.");
            CollectionAssert.IsSubsetOf(DefaultShortcuts.Create().Select(shortcut => shortcut.Id).ToArray(), ids);
        }

        [UnityTest]
        public IEnumerator CanvasScaler_UsesReferenceResolution1920x1080()
        {
            yield return LoadHome();

            var scaler = HomeUIController.Instance.CanvasScaler;
            Assert.IsNotNull(scaler, "The home canvas must have a CanvasScaler.");
            Assert.AreEqual(CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
            Assert.AreEqual(new Vector2(1920f, 1080f), scaler.referenceResolution);
        }

        [UnityTest]
        public IEnumerator CharacterHitArea_ExistsAndIsNotCoveredByShortcutButtons()
        {
            yield return LoadHome();

            var controller = HomeUIController.Instance;
            Assert.IsNotNull(controller.CharacterArea, "The character must have a click area.");

            var characterRect = ScreenRect(controller.CharacterArea.RectTransform);
            Assert.Greater(characterRect.width, 100f, "The character click area must have a usable width.");
            Assert.Greater(characterRect.height, 100f, "The character click area must have a usable height.");

            foreach (var shortcut in controller.Shortcuts.Where(item => item.gameObject.activeInHierarchy))
            {
                var buttonRect = ScreenRect(shortcut.RectTransform);
                Assert.IsFalse(characterRect.Overlaps(buttonRect),
                    $"Shortcut '{shortcut.ShortcutId}' ({buttonRect}) must not cover the central character area ({characterRect}).");
            }
        }

        [UnityTest]
        public IEnumerator ShortcutButtons_DoNotOverlapEachOther()
        {
            yield return LoadHome();

            var shortcuts = HomeUIController.Instance.Shortcuts.Where(item => item.gameObject.activeInHierarchy).ToList();
            for (var i = 0; i < shortcuts.Count; i++)
            {
                for (var j = i + 1; j < shortcuts.Count; j++)
                {
                    var left = ScreenRect(shortcuts[i].RectTransform);
                    var right = ScreenRect(shortcuts[j].RectTransform);
                    var overlapWidth = Mathf.Min(left.xMax, right.xMax) - Mathf.Max(left.xMin, right.xMin);
                    var overlapHeight = Mathf.Min(left.yMax, right.yMax) - Mathf.Max(left.yMin, right.yMin);
                    Assert.IsFalse(overlapWidth > 0.01f && overlapHeight > 0.01f,
                        $"Shortcuts '{shortcuts[i].ShortcutId}' and '{shortcuts[j].ShortcutId}' overlap.");
                }
            }
        }

        [UnityTest]
        public IEnumerator ShortcutLabels_FitInsideTheirButtons()
        {
            yield return LoadHome();

            var home = HomeUIController.Instance;
            home.SetMiniDockLayout(false);
            home.SetHudExpanded(true, persist: false);
            yield return new WaitForSecondsRealtime(0.4f);
            foreach (var shortcut in home.Shortcuts.Where(item => item.gameObject.activeInHierarchy))
            {
                Assert.IsNotNull(shortcut.Label, $"Shortcut '{shortcut.ShortcutId}' needs a visible label.");
                var buttonRect = ScreenRect(shortcut.RectTransform);
                var labelRect = ScreenRect(shortcut.Label.rectTransform);
                var tolerance = new Vector2(0.5f, 0.5f);
                var paddedButton = new Rect(buttonRect.min - tolerance, buttonRect.size + tolerance * 2f);
                Assert.IsTrue(paddedButton.Contains(labelRect.min) && paddedButton.Contains(labelRect.max),
                    $"Label of '{shortcut.ShortcutId}' must stay inside its button. button={buttonRect} label={labelRect}");
            }
        }

        [UnityTest]
        public IEnumerator ShortcutButtons_AreInsideTheCanvas()
        {
            yield return LoadHome();

            var canvasRect = ScreenRect((RectTransform)HomeUIController.Instance.Canvas.transform);
            foreach (var shortcut in HomeUIController.Instance.Shortcuts.Where(item => item.gameObject.activeInHierarchy))
            {
                var buttonRect = ScreenRect(shortcut.RectTransform);
                Assert.IsTrue(canvasRect.Contains(buttonRect.min) && canvasRect.Contains(buttonRect.max),
                    $"Shortcut '{shortcut.ShortcutId}' must be fully visible on screen.");
            }
        }

        [UnityTest]
        public IEnumerator QuitButton_IsAvailableOnlyInDesktopSettings()
        {
            yield return LoadHome();

            var home = HomeUIController.Instance;
            var header = home.CanvasRoot.Find("DesktopControls");
            Assert.IsNull(header.Find("MinimizeButton"));
            Assert.IsNull(header.Find("QuitButton"));

            var settings = home.GetShortcut(HomeUIController.SettingsId).Button;
            Assert.IsTrue(settings.gameObject.activeInHierarchy);
            Assert.IsNull(home.CanvasRoot.Find("DesktopSettings/SettingsSheet/QuitDesktop"));

            settings.onClick.Invoke();
            var quit = home.CanvasRoot.Find("DesktopSettings/SettingsSheet/QuitDesktop").GetComponent<Button>();
            Assert.IsTrue(quit.IsActive() && quit.IsInteractable());
            Assert.IsTrue(quit.targetGraphic.raycastTarget);

            home.DesktopSettings.CloseButton.onClick.Invoke();
            Assert.IsFalse(quit.gameObject.activeInHierarchy);
            Assert.IsNotNull(AppShell.Instance);
        }

        [UnityTest]
        public IEnumerator TopNavigation_UnderlinesFollowPointerAndOpenPage()
        {
            yield return LoadHome();

            var home = HomeUIController.Instance;
            var buttons = new[]
            {
                home.GetShortcut(HomeUIController.MembersId).Button,
                home.SceneButton,
                home.GetShortcut(HomeUIController.SettingsId).Button
            };
            Canvas.ForceUpdateCanvases();
            var pointer = new PointerEventData(EventSystem.current);
            var hits = new List<RaycastResult>();
            foreach (var button in buttons)
            {
                var rect = (RectTransform)button.transform;
                var underline = (RectTransform)rect.Find("NavigationUnderline");
                Assert.AreEqual(0f, underline.rect.width);
                Assert.AreEqual(0.5f, underline.pivot.x);
                Assert.AreSame(button.gameObject, button.targetGraphic.gameObject);

                pointer.position = RectTransformUtility.WorldToScreenPoint(home.Canvas.worldCamera, rect.TransformPoint(rect.rect.center));
                hits.Clear();
                EventSystem.current.RaycastAll(pointer, hits);
                Assert.IsNotEmpty(hits);
                Assert.AreSame(button.gameObject, hits[0].gameObject);

                ExecuteEvents.Execute(hits[0].gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Assert.AreEqual(0f, underline.rect.width, "The underline must animate in.");
                yield return new WaitForSecondsRealtime(0.32f);
                Assert.AreEqual(24f, underline.rect.width, 0.01f);

                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.AreEqual(0f, underline.rect.width);
            }

            home.OpenInternalPage(InternalPage.Settings);
            var settingsLine = (RectTransform)buttons[2].transform.Find("NavigationUnderline");
            yield return new WaitForSecondsRealtime(0.32f);
            Assert.Greater(settingsLine.rect.width, 0f);
            home.CloseInternalPage();
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.AreEqual(0f, settingsLine.rect.width);
        }

        [UnityTest]
        public IEnumerator HandleShortcut_RaisesRequestForKnownId()
        {
            yield return LoadHome();

            var controller = HomeUIController.Instance;
            controller.Executor = new NoOpShortcutExecutor();
            string requested = null;
            controller.ShortcutRequested += id => requested = id;

            controller.GetShortcut(HomeUIController.MembersId).Button.onClick.Invoke();
            Assert.AreEqual(HomeUIController.MembersId, requested, "Clicking an entry must request its stable id.");

            requested = null;
            controller.HandleShortcut(HomeUIController.ShopId);
            Assert.AreEqual(HomeUIController.ShopId, requested);
        }

        [UnityTest]
        public IEnumerator HandleShortcut_UnknownId_Throws()
        {
            yield return LoadHome();

            Assert.Throws<KeyNotFoundException>(() => HomeUIController.Instance.HandleShortcut("does-not-exist"));
        }

        [UnityTest]
        public IEnumerator CharacterClick_DoesNotTriggerShortcuts()
        {
            yield return LoadHome();

            var controller = HomeUIController.Instance;
            var clicks = 0;
            controller.CharacterArea.Clicked += () => clicks++;
            string requested = null;
            controller.ShortcutRequested += id => requested = id;

            controller.CharacterArea.SendMessage("OnPointerClick", new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current));
            yield return null;

            Assert.AreEqual(1, clicks, "Clicking the character must reach the character hit area.");
            Assert.IsNull(requested, "Clicking the character must not activate a shortcut.");
        }

        private sealed class NoOpShortcutExecutor : IShortcutExecutor
        {
            public ShortcutResult Execute(ShortcutDefinition definition) => ShortcutResult.Ok();
        }
    }
}
