using System.Collections;
using NUnit.Framework;
using System.Linq;
using PGRDesktop.Characters;
using PGRDesktop.Settings;
using UnityEngine;
using UnityEngine.TestTools;

namespace PGRDesktop.Tests
{
    /// <summary>
    /// Task 7 step 3: the real (git ignored) character catalog created by ContentBuilder must be able
    /// to instantiate the composed character. Ignored in checkouts without private content.
    /// </summary>
    public class RealCharacterCatalogTests
    {
        [UnityTest]
        public IEnumerator RealCatalog_LivJimengDisplaysInHome()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterCatalog>(
                "Assets/Content/Private/Characters/CharacterCatalog.asset");
            if (catalog?.Get("liv-jimeng") == null)
                Assert.Ignore("Liv Jimeng private assets are not imported in this checkout.");
            Assert.IsNotNull(CharacterPacks.LoadResource<Texture2D>("CharacterPortraits/liv-jimeng"),
                "The character selector uses the game's original 2D portrait.");
            Assert.IsNotNull(CharacterPacks.LoadResource<Texture2D>("CharacterPortraits/liv-jimeng_default"),
                "The default skin card uses the game's original 2D portrait.");
            Assert.IsNotNull(CharacterPacks.LoadResource<Texture2D>("Shop/LivJimeng"),
                "The shop uses original game 2D artwork.");
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Home");
            yield return null;
            var ui = PGRDesktop.Home.HomeUIController.Instance;
            Assert.IsTrue(ui.CharacterSelection.SelectForCapture("liv-jimeng", "default"));
            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            Assert.IsTrue(stage.Show("homeland"));
            var character = ui.CharacterSelection.Current;
            var face = character.Animator.transform.Find("R5LifuMd010011Face").GetComponent<SkinnedMeshRenderer>().sharedMaterial;
            StringAssert.StartsWith("R5LifuMd010011FaceHEAO", face.GetTexture("_LightMapTex").name);
            Assert.Greater(face.GetFloat("_PGRFaceNormalFromMask"), 0f);
            Assert.IsNull(face.GetTexture("_PGRFaceRamp"), "Liv must not inherit Lucia's lighting ramp.");
            var shade = character.Animator.transform.Find("R5LifuMd010011Shade").GetComponent<SkinnedMeshRenderer>().sharedMaterial;
            Assert.That(shade.GetFloat("_Alpha"), Is.InRange(0.01f, shade.GetColor("_Color").a));
            var chestMotion = character.Animator.GetComponent<PyroathChestMotion>();
            Assert.IsTrue(chestMotion != null && chestMotion.enabled, "Liv's two rigged chest springs must bind.");
            var left = character.Animator.transform.Find(
                "Root/Bip001/Bip001Pelvis/Bip001Spine/Bip001Spine1/Bip001Spine2/ChestBoneL00");
            var right = left.parent.Find("ChestBoneR00");
            chestMotion.enabled = false;
            var originalPosition = character.Animator.transform.position;
            var leftPose = left.localRotation;
            var rightPose = right.localRotation;
            chestMotion.Apply(1f / 60f);
            character.Animator.transform.position = originalPosition + Vector3.up * 0.023f;
            chestMotion.Apply(1f / 60f);
            Assert.That(Quaternion.Angle(leftPose, left.localRotation), Is.InRange(3f, 9.02f));
            Assert.That(Quaternion.Angle(rightPose, right.localRotation), Is.InRange(3f, 9.02f));
            chestMotion.RestoreAnimatedPose();
            character.Animator.transform.position = originalPosition;
            chestMotion.enabled = true;
            PGRDesktop.App.AppShell.FreezeCharacterForCapture(character.Root);
            yield return null;
            AssertFiniteBounds(character.Root);
            var streaks = character.Root.GetComponent<LivJimengIdleDisplay>()
                .GetComponentsInChildren<ParticleSystem>(true).Where(system => system.name == "GLow (1)").ToArray();
            Assert.AreEqual(2, streaks.Length, "Both source idle light streaks must remain available.");
            foreach (var streak in streaks)
            {
                Assert.Greater(streak.main.startSizeXMultiplier, 0f);
                Assert.LessOrEqual(streak.main.startSizeXMultiplier, 0.75f,
                    "Idle light streaks must stay within the wrist area.");
            }
            var capture = System.Environment.GetEnvironmentVariable("PGR_LIV_CAPTURE_PATH");
            if (!string.IsNullOrEmpty(capture))
            {
                var texture = PGRDesktop.App.ScreenshotCapture.CaptureStage(Camera.main, 1920, 1080);
                System.IO.File.WriteAllBytes(capture, texture.EncodeToPNG());
                Object.Destroy(texture);

            }
#else
            Assert.Ignore("Real catalog test only runs in the editor.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator RealCatalog_LivJimengActionsStayInFrame()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterCatalog>(
                "Assets/Content/Private/Characters/CharacterCatalog.asset");
            if (catalog?.Get("liv-jimeng") == null)
                Assert.Ignore("Liv Jimeng private assets are not imported in this checkout.");
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Home");
            yield return null;
            var ui = PGRDesktop.Home.HomeUIController.Instance;
            Assert.IsTrue(ui.CharacterSelection.SelectForCapture("liv-jimeng", "default"));
            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            Assert.IsTrue(stage.Show("homeland"));
            var character = ui.CharacterSelection.Current;
            PGRDesktop.App.AppShell.FreezeCharacterForCapture(character.Root);
            var pelvis = character.Root.transform.Find("Root/Bip001");
            var rig = pelvis.parent;
            var rest = rig.localPosition;
            var presentation = new LobbyPresentation();
            var fade = ui.gameObject.AddComponent<CanvasGroup>();
            try
            {
                foreach (var action in LobbyActions.All)
                {
                    var cameraPosition = stage.NearCamera.transform.position;
                    var cameraRotation = stage.NearCamera.transform.rotation;
                    var farPosition = stage.FarCamera.transform.position;
                    var binding = character.Root.GetComponent<LobbyPerformance>().FindState(action.State);
                    var hasCameraMovement = binding?.CameraTrack != null;
                    var nearFov = stage.NearCamera.fieldOfView;
                    var approachStart = 0f;
                    presentation.Play(character.Animator, character.Root.transform, character.CharacterId,
                        stage.NearCamera, stage.FarCamera, action.State, fade);
                    foreach (var time in new[] { 0.05f, 0.2f, 0.5f, 0.9f, 0.98f })
                    {
                        rig.localPosition = rest;
                        character.Animator.Play(LobbyActions.StateHash(action.State), 0, time);
                        character.Animator.Update(0f);
                        var depthBefore = Vector3.Dot(pelvis.position, stage.NearCamera.transform.forward);
                        presentation.Update();
                        var viewport = stage.NearCamera.WorldToViewportPoint(pelvis.position);
                        Assert.That(viewport.x, Is.InRange(0.2f, 0.8f), action.State + " at " + time);
                        Assert.Greater(viewport.z, 1f, action.State + " must remain in front of the camera.");
                        if (action.State == LobbyActions.ExternalActivity && Mathf.Approximately(time, 0.05f))
                            approachStart = viewport.z;
                        if (action.State == LobbyActions.ExternalActivity && Mathf.Approximately(time, 0.20f))
                        {
                            var push = Vector3.Dot(stage.NearCamera.transform.position - cameraPosition,
                                cameraRotation * Vector3.forward);
                            Assert.That(push, Is.InRange(0.7f, 0.95f), "Liv's native idle shot pushes in during her approach.");
                            Assert.That(viewport.z, Is.InRange(1.1f, 1.6f), "The approach should end in a close-up.");
                            Assert.That(approachStart - viewport.z, Is.GreaterThan(2.5f));
                        }
                        if (action.State == LobbyActions.Board2 && Mathf.Approximately(time, 0.2f))
                            Assert.Greater(viewport.x, 0.66f, "The report should start on the right side of the shot.");
                        if (action.State == LobbyActions.Board2 && Mathf.Approximately(time, 0.98f))
                            Assert.That(viewport.x, Is.InRange(0.40f, 0.60f), "Liv should walk back to centre.");
                        if (action.State == LobbyActions.ExternalActivity && Mathf.Approximately(time, 0.90f))
                            Assert.Greater(fade.alpha, 0.85f, "The source after-app-close sequence closes to black.");
                        if (action.State == LobbyActions.ExternalActivity && Mathf.Approximately(time, 0.50f))
                            Assert.AreEqual(0f, fade.alpha, "The fade should not flash during the approach.");
                        if (!hasCameraMovement)
                        {
                            Assert.That(Vector3.Distance(stage.NearCamera.transform.position, cameraPosition), Is.LessThan(0.001f), action.State);
                            Assert.That(Quaternion.Angle(stage.NearCamera.transform.rotation, cameraRotation), Is.LessThan(0.05f), action.State);
                            Assert.That(Vector3.Distance(stage.FarCamera.transform.position, farPosition), Is.LessThan(0.001f), action.State);
                            Assert.That(stage.NearCamera.fieldOfView, Is.EqualTo(nearFov).Within(0.001f), action.State);
                            Assert.That(Vector3.Dot(pelvis.position, stage.NearCamera.transform.forward),
                                Is.EqualTo(depthBefore).Within(0.002f), action.State);
                        }
                    }
                    presentation.Stop();
                    Assert.AreEqual(0f, fade.alpha, "The native cinematic fade must clear when the action stops.");
                    Assert.That(Vector3.Distance(rig.localPosition, rest), Is.LessThan(0.001f));
                }
            }
            finally
            {
                presentation.Stop();
                Object.Destroy(fade);
            }
#else
            Assert.Ignore("Real catalog test only runs in the editor.");
            yield break;
#endif
        }

        [Test]
        public void RealCatalog_LivSubtitlesUseFullChineseTextInAllLanguages()
        {
            const string path = "Lobby/liv-jimeng/Subtitles/";
            var entrance = CharacterPacks.LoadResource<TextAsset>(path + LobbyActions.Enter);
            if (entrance == null)
                Assert.Ignore("Liv Jimeng private subtitles are not imported in this checkout.");
            var cases = new[]
            {
                (LobbyVoiceLanguage.Mandarin, new[] {2f, 6f, 10.6f, 15.2f, 22f, 27.5f, 32.8f}, 25f),
                (LobbyVoiceLanguage.Japanese, new[] {2f, 6f, 9f, 15.2f, 21f, 27.5f, 33f}, 25f),
                (LobbyVoiceLanguage.Cantonese, new[] {2f, 6f, 10.6f, 15.2f, 21f, 25.1f, 35.9f}, 24.2f)
            };
            var expected = "我曾想成为不拖累大家的强大队友；渐渐的……我想与你交心，成为朋友；经历那许多之后，彼此的陪伴刻入灵魂，我会用“家人”这个词来形容你我……而今天，我更愿意这样表述——早上好，我亲爱的你，今天又是崭新的一天。";
            foreach (var (language, times, beforeGreeting) in cases)
            {
                var cues = times.Select(time => LobbyPresentation.EvaluateSubtitle(entrance.text, language, time, true));
                Assert.AreEqual(expected, string.Concat(cues), language.ToString());
                Assert.IsEmpty(LobbyPresentation.EvaluateSubtitle(entrance.text, language, beforeGreeting, true),
                    "The greeting must not appear during the preceding pause.");
            }
            foreach (var action in LobbyActions.All.Where(action => action.State != LobbyActions.Enter))
            {
                var subtitle = CharacterPacks.LoadResource<TextAsset>(path + action.State);
                Assert.NotNull(subtitle, action.State);
                var chinese = LobbyPresentation.EvaluateSubtitle(subtitle.text, LobbyVoiceLanguage.Mandarin, 20f, true);
                Assert.IsNotEmpty(chinese, action.State);
                foreach (var (language, _, _) in cases)
                    Assert.AreEqual(chinese, LobbyPresentation.EvaluateSubtitle(subtitle.text, language, 20f, true),
                        action.State + " " + language);
            }
        }

        [UnityTest]
        public IEnumerator RealCatalog_LobbySkinsRestoreSubtleFringeShading()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterCatalog>(
                "Assets/Content/Private/Characters/CharacterCatalog.asset");
            if (catalog == null)
                Assert.Ignore("Private character catalog is required.");
            var holder = new GameObject("FringeShadingRegression");
            try
            {
                var manager = holder.AddComponent<CharacterManager>();
                manager.Catalog = catalog;
                foreach (var definition in catalog.All)
                foreach (var skin in definition.Skins)
                {
                    var character = manager.ShowCharacter(definition.Id, skin.Id);
                    yield return null;
                    var shadows = character.Root.GetComponentsInChildren<FringeShadow>(true);
                    var supported = definition.Id is "pyroath" or "selena-pianissimo" or "liv-jimeng" or "alpha-nimian";
                    Assert.That(shadows, Has.Length.EqualTo(supported ? 1 : 0), definition.Id + "/" + skin.Id);
                    if (supported)
                    {
                        var serialized = new UnityEditor.SerializedObject(shadows[0]);
                        Assert.IsNotNull(serialized.FindProperty("fringe").objectReferenceValue, skin.Id);
                        var expected = definition.Id == "pyroath" ? 0.26f :
                            definition.Id == "selena-pianissimo" ? 0.19f :
                            definition.Id == "alpha-nimian" ? 0.18f : 0.15f;
                        Assert.That(serialized.FindProperty("strength").floatValue, Is.EqualTo(expected).Within(0.001f),
                            definition.Id + "/" + skin.Id);
                        var falloff = serialized.FindProperty("contact").vector4Value;
                        Assert.That(falloff.x, Is.LessThan(falloff.y));
                        Assert.That(falloff.y, Is.LessThan(falloff.z));
                        Assert.That(falloff.z, Is.LessThan(falloff.w));
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
#else
            Assert.Ignore("Private catalog test runs in the editor.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator RealCatalog_LivJimengHasFinitePosesThroughoutLobbyAnimations()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterCatalog>(
                "Assets/Content/Private/Characters/CharacterCatalog.asset");
            if (catalog?.Get("liv-jimeng") == null)
                Assert.Ignore("Liv Jimeng private assets are not imported in this checkout.");

            var stage = new GameObject("LivJimengPoseTestStage");
            try
            {
                var manager = stage.AddComponent<CharacterManager>();
                manager.Catalog = catalog;
                var character = manager.ShowCharacter("liv-jimeng", "default");
                yield return null;
                var animator = character.Animator;
                // This isolated rig has no lobby audio receiver while scrubbing poses.
                animator.fireEvents = false;
                var states = new[] { LobbyActions.IdleState }.Concat(LobbyActions.All.Select(action => action.State));
                foreach (var state in states)
                {
                    foreach (var time in new[] { 0f, 0.05f, 0.25f, 0.5f, 0.95f })
                    {
                        animator.Play(state, 0, time);
                        animator.Update(0f);
                        foreach (var bone in character.Root.GetComponentsInChildren<Transform>(true))
                        {
                            var position = bone.position;
                            Assert.IsFalse(float.IsNaN(position.sqrMagnitude) || float.IsInfinity(position.sqrMagnitude),
                                state + " at " + time + ": " + bone.name);
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(stage);
            }
#else
            Assert.Ignore("Real catalog test only runs in the editor.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator RealCatalog_PyroathPlaysDisplayIdleInPlace()
        {
#if UNITY_EDITOR
            var source = UnityEditor.AssetDatabase.LoadAssetAtPath<AnimationClip>(
                "Assets/Content/Private/Characters/Pyroath/StandAct0101.anim");
            if (source == null)
            {
                Assert.Ignore("Pyroath display animation is not imported in this checkout.");
            }

            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterCatalog>(
                "Assets/Content/Private/Characters/CharacterCatalog.asset");
            var stage = new GameObject("PyroathIdleTestStage");
            try
            {
                var manager = stage.AddComponent<CharacterManager>();
                manager.Catalog = catalog;
                var character = manager.ShowCharacter("pyroath", "default");
                yield return null;

                var animator = character.Animator;
                Assert.IsNotNull(animator);
                Assert.IsFalse(animator.applyRootMotion);
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"));
                var clip = animator.GetCurrentAnimatorClipInfo(0).Single().clip;
                Assert.AreEqual("StandAct0101", clip.name);
                Assert.AreEqual(source.length, clip.length, 0.001f);
                Assert.IsTrue(clip.isLooping);

                var head = character.Root.GetComponentsInChildren<Transform>().Single(bone => bone.name == "Bip001Head");
                var eye = character.Root.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .Single(renderer => renderer.name == "R6LuxiyaMd010011Eye");
                var pupil = eye.sharedMesh.GetBlendShapeIndex("pupil04");
                Assert.GreaterOrEqual(pupil, 0);
                var position = character.Root.transform.localPosition;
                animator.Play("Idle", 0, 0f);
                animator.Update(0f);
                var start = head.localRotation;
                Assert.Greater(eye.GetBlendShapeWeight(pupil), 1f);
                AssertFiniteBounds(character.Root);

                animator.Update(1.15f);
                Assert.Greater(Quaternion.Angle(start, head.localRotation), 0.5f);
                AssertFiniteBounds(character.Root);
                animator.Update(clip.length - 1.15f + 0.001f);
                Assert.Greater(animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f);
                Assert.Less(Quaternion.Angle(start, head.localRotation), 0.25f);
                Assert.AreEqual(position, character.Root.transform.localPosition);
                AssertFiniteBounds(character.Root);
            }
            finally
            {
                Object.DestroyImmediate(stage);
            }
#else
            Assert.Ignore("real catalog test only runs in the editor.");
            yield break;
#endif
        }

        private static void AssertFiniteBounds(GameObject root)
        {
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var center = root.transform.InverseTransformPoint(renderer.bounds.center);
                var size = renderer.bounds.size;
                Assert.That(center.sqrMagnitude, Is.InRange(0f, 9f), renderer.name);
                Assert.That(size.sqrMagnitude, Is.InRange(0.0001f, 100f), renderer.name);
            }
        }

        [UnityTest]
        public IEnumerator RealCatalog_PyroathReplacesRetiredSelectionAndCanBeReselected()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterCatalog>(
                "Assets/Content/Private/Characters/CharacterCatalog.asset");
            var pyroath = catalog?.Get("pyroath");
            if (pyroath == null)
            {
                Assert.Ignore("Pyroath private assets are not imported in this checkout.");
            }

            var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pgr-real-chars-" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(directory);
            var managerObject = new GameObject("RealSecondCharacterManager");
            var parent = new GameObject("RealSecondCharacterStage");
            try
            {
                var manager = managerObject.AddComponent<CharacterManager>();
                manager.Catalog = catalog;
                manager.Parent = parent.transform;
                var selection = managerObject.AddComponent<PGRDesktop.Home.CharacterSelectionController>();
                var store = new PGRDesktop.Settings.SettingsStore(System.IO.Path.Combine(directory, "settings.json"));
                var settings = PGRDesktop.Settings.UserSettings.CreateDefault();
                settings.SelectedCharacterId = "luxiya";
                settings.SelectedSkinId = "crimson";
                store.Save(settings);
                selection.Initialize(catalog, manager, () => store);
                yield return null;

                Assert.AreEqual("pyroath", selection.CurrentCharacterId);
                Assert.AreEqual("露西亚-誓炎", pyroath.DisplayName);
                Assert.IsNull(catalog.Get("changyu"));
                var expected = new[] { pyroath.Id }
                    .Concat(catalog.Get("selena-pianissimo") == null ? System.Array.Empty<string>() : new[] { "selena-pianissimo" })
                    .Concat(catalog.Get("liv-jimeng") == null ? System.Array.Empty<string>() : new[] { "liv-jimeng" })
                    .Concat(catalog.Get("alpha-nimian") == null ? System.Array.Empty<string>() : new[] { "alpha-nimian" });
                CollectionAssert.AreEqual(expected, selection.Characters.Select(character => character.Id));
                Assert.IsFalse(selection.SelectCharacter("luxiya"));
                Assert.IsTrue(selection.SelectForCapture("luxiya", "honglian"), selection.LastError);
                Assert.AreEqual("honglian", manager.Current.SkinId);
                Assert.IsTrue(selection.SelectCharacter(pyroath.Id), selection.LastError);
                yield return null;

                Assert.AreEqual(pyroath.Id, selection.CurrentCharacterId);
                Assert.AreEqual(pyroath.DefaultSkinId, manager.Current.SkinId);
                var skin = pyroath.GetSkin(pyroath.DefaultSkinId);
                Assert.AreEqual("泛用型·终", skin.DisplayName);
                Assert.AreEqual("R6LuxiyaMd010031", skin.Prefab.name);
                Assert.AreEqual(pyroath.Id, store.Load().SelectedCharacterId);
                var renderers = manager.Current.Root.GetComponentsInChildren<SkinnedMeshRenderer>();
                Assert.AreEqual(10, renderers.Length);
                Assert.IsTrue(renderers.All(renderer => renderer.sharedMaterial != null && renderer.sharedMaterial.mainTexture != null));
                Assert.AreEqual(8, renderers.Count(renderer => renderer.sharedMaterial.shader.name == ".festivity/PrimoToon"));
                Assert.AreEqual(2, renderers.Count(renderer => renderer.sharedMaterial.shader.name == "PGRDesktop/CharacterOverlay"));
                var fringe = renderers.Single(renderer => renderer.name == "R6LuxiyaMd010011Hair01");
                Assert.IsTrue(fringe.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1),
                    "The painted fringe highlights use the second UV set.");
                foreach (var part in new[] { "Upper", "Down", "Metal" })
                {
                    var renderer = renderers.Single(item => item.name == "R6LuxiyaMd010031" + part);
                    Assert.AreEqual("Assets/Content/Private/Characters/Pyroath/R6LuxiyaMd010031.fbx",
                        UnityEditor.AssetDatabase.GetAssetPath(renderer.sharedMesh));
                    Assert.IsNotNull(renderer.sharedMaterial.GetTexture("_LightMapTex"), part);
                    Assert.IsNotNull(renderer.sharedMaterial.GetTexture("_PGRReflectionCube") as Cubemap, part);
                }
            }
            finally
            {
                Object.DestroyImmediate(managerObject);
                Object.DestroyImmediate(parent);
                System.IO.Directory.Delete(directory, true);
            }
#else
            Assert.Ignore("real catalog test only runs in the editor.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator RealCatalog_PyroathShimmerPlaysItsOwnLobbyContent()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterCatalog>(
                "Assets/Content/Private/Characters/CharacterCatalog.asset");
            var pyroath = catalog?.Get("pyroath");
            if (pyroath?.GetSkin(ShimmerLobbyEffects.SkinId) == null)
                Assert.Ignore("Shimmer private content is not imported in this checkout.");

            var stage = new GameObject("ShimmerTestStage");
            var settingsPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pgr-shimmer-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var manager = stage.AddComponent<CharacterManager>();
                manager.Catalog = catalog;
                manager.Parent = stage.transform;
                var selection = stage.AddComponent<PGRDesktop.Home.CharacterSelectionController>();
                var store = new PGRDesktop.Settings.SettingsStore(settingsPath);
                selection.Initialize(catalog, manager, () => store);
                Assert.IsTrue(selection.SelectSkin(ShimmerLobbyEffects.SkinId), selection.LastError);
                yield return null;

                var character = manager.Current;
                var animator = character.Animator;
                Assert.AreEqual(ShimmerLobbyEffects.SkinId, store.Load().SelectedSkinId);
                Assert.AreEqual("StandAct0101", animator.GetCurrentAnimatorClipInfo(0).Single().clip.name);
                var head = character.Root.GetComponentsInChildren<Transform>().Single(node => node.name == "Bip001Head");
                animator.Play(LobbyActions.StateHash(LobbyActions.IdleState), 0, 0f);
                animator.Update(0f);
                var headStart = head.localRotation;
                animator.Update(1.15f);
                Assert.Greater(Quaternion.Angle(headStart, head.localRotation), 0.1f);
                var fringe = character.Root.GetComponent<ShimmerFringeTransparency>();
                Assert.IsNotNull(fringe);
                var fringeData = new UnityEditor.SerializedObject(fringe);
                var closeHair = (Material)fringeData.FindProperty("closeMaterial").objectReferenceValue;
                Assert.AreEqual(2380, closeHair.renderQueue);
                StringAssert.StartsWith("R6LuxiyaMd019271Hair01HET", closeHair.GetTexture("_HairHETTex").name);
                Assert.AreEqual(2f, fringeData.FindProperty("fadeDistance").floatValue);
                var fringeMasks = fringeData.FindProperty("masks");
                Assert.AreEqual(2, fringeMasks.arraySize);
                StringAssert.StartsWith("R6LuxiyaMd010021EyesHET", fringeMasks.GetArrayElementAtIndex(0).objectReferenceValue.name);
                StringAssert.StartsWith("R6LuxiyaMd010021FaceHET", fringeMasks.GetArrayElementAtIndex(1).objectReferenceValue.name);
                var hair = character.Root.GetComponentsInChildren<SkinnedMeshRenderer>()
                    .Single(renderer => renderer.name == "R6LuxiyaMd019271Hair02");
                CollectionAssert.AreEqual(new[] { "FxR6LuxiyaWaterMA1704", "R6LuxiyaMd019271Hair02OL", "R6LuxiyaMd019271Alpha04XT" },
                    hair.sharedMaterials.Select(material => material.name));
                Assert.AreEqual(new Vector4(0f, 5f, 0f, 0f), hair.sharedMaterial.GetVector("_WaterDissolutionSpeed"));
                Assert.That(hair.sharedMaterials[1].GetColor("_OutlineTipColor").b, Is.EqualTo(1f).Within(0.001f));
                var hairBloom = hair.sharedMaterials[2];
                Assert.AreEqual((float)UnityEngine.Rendering.ColorWriteMask.Alpha, hairBloom.GetFloat("_ColorMask"));
                Assert.AreEqual(0.03f, hairBloom.GetFloat("_BloomFactor"), 0.0001f);
                Assert.AreEqual((float)UnityEngine.Rendering.BlendOp.Max, hairBloom.GetFloat("_BlendOpAlpha"));
                var hairWater = character.Root.transform.Find("R6LuxiyaMd019271Hair03")
                    .GetComponent<SkinnedMeshRenderer>().sharedMaterial;
                Assert.AreEqual(new Vector4(0f, -1f, 1f, 0f), hairWater.GetVector("_WaterUvRotation"));
                Assert.AreEqual(new Vector4(1f, 1f, 0f, 1f), hairWater.GetVector("_WaterMapFlow"));
                Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.Zero, hairWater.GetFloat("_SrcBlendAlpha"));
                Assert.AreEqual((float)UnityEngine.Rendering.BlendMode.One, hairWater.GetFloat("_DstBlendAlpha"));
                Assert.IsNotNull(hairWater.GetTexture("_EffectTex"));
                Assert.IsNotNull(hairWater.GetTexture("_VertexOffset_Tex"));
                Assert.Greater(hairWater.GetVector("_WaterVertexMotion").w, 0f);
                var skirtRenderer = character.Root.transform.Find("R6LuxiyaMd019271Alpha03")
                    .GetComponent<SkinnedMeshRenderer>();
                var skirtWater = skirtRenderer.sharedMaterials.Single(material => material.name == "FxR6LuxiyaWaterMA1706");
                Assert.AreEqual(new Vector4(0f, 10f, 0f, 2f), skirtWater.GetVector("_WaterMapFlow"));
                var skirtMaterial = skirtRenderer.sharedMaterial;
                var skirtSparkle = skirtRenderer.sharedMaterials.Single(material => material.name == "R6LuxiyaMd019271Alpha03SK");
                Assert.AreEqual(3015, skirtSparkle.renderQueue);
                Assert.That(skirtSparkle.GetFloat("_ClothSparkle"), Is.InRange(0.01f, 0.25f));
                Assert.AreEqual(1f, skirtMaterial.GetFloat("_HasClothDetail"));
                Assert.AreEqual(0.4f, skirtMaterial.GetVector("_PbrMapParams").z, 0.0001f);
                Assert.IsNotNull(skirtMaterial.GetTexture("_EmissionFlowMap"));
                var accessory = character.Root.transform.Find("R6LuxiyaMd019271Alpha01")
                    .GetComponent<SkinnedMeshRenderer>().sharedMaterial;
                Assert.AreEqual(new Vector4(1f, 1f, 0.274f, 0f), accessory.GetVector("_MatCapParams"));
                Assert.AreEqual(hair.sharedMesh.bindposes.Length, hair.bones.Length);
                Assert.IsTrue(hair.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord3));
                var bakedHair = new Mesh();
                try
                {
                    hair.BakeMesh(bakedHair);
                    Assert.AreEqual(hair.sharedMesh.vertexCount, bakedHair.vertexCount);
                    Assert.That(bakedHair.bounds.size.sqrMagnitude, Is.InRange(0.01f, 16f));
                }
                finally
                {
                    Object.DestroyImmediate(bakedHair);
                }
                var wrist = character.Root.GetComponentsInChildren<Transform>()
                    .Single(node => node.name == "FxR6LuxiyaBip001RForearm");
                Assert.AreEqual("Bip001RForearm", wrist.parent.name);
                var particles = wrist.GetComponentsInChildren<ParticleSystemRenderer>(true);
                Assert.AreEqual(3, particles.Length);
                Assert.IsTrue(particles.All(item => item.sharedMaterial != null));
                var skirt = character.Root.transform.Find("DynamicBone/SkirtBone01").GetComponent<ShimmerBoneMotion>();
                Assert.IsNull(character.Root.transform.Find("FxR6LuxiyaUistand"));
                Assert.IsNull(character.Root.transform.Find("Root/R6LuxiyaMd019271Jellyfish"));
                Assert.IsFalse(animator.HasState(0, LobbyActions.StateHash("UiStand1")));
                Assert.IsTrue(skirt.enabled);

                foreach (var state in LobbyActions.All.Select(action => action.State))
                {
                    var hash = LobbyActions.StateHash(state);
                    Assert.IsTrue(animator.HasState(0, hash), state);
                    animator.Play(hash, 0, 0.5f);
                    animator.Update(0f);
                    Assert.AreEqual(state, animator.GetCurrentAnimatorClipInfo(0).Single().clip.name);
                }
                yield return null;
                Assert.IsTrue(skirt.enabled);
                animator.Play(LobbyActions.StateHash(LobbyActions.IdleState), 0, 0f);
                yield return null;
                Assert.IsTrue(skirt.enabled);

                Assert.IsTrue(selection.SelectSkin(pyroath.DefaultSkinId), selection.LastError);
                yield return null;
                Assert.AreEqual(pyroath.DefaultSkinId, manager.Current.SkinId);
                Assert.IsTrue(character.Root == null, "The previous skin and its effects should be destroyed.");
            }
            finally
            {
                Object.DestroyImmediate(stage);
                System.IO.File.Delete(settingsPath);
                System.IO.File.Delete(settingsPath + PGRDesktop.Settings.SettingsStore.BackupSuffix);
            }
#else
            Assert.Ignore("real catalog test only runs in the editor.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator RealCatalog_RetiredLuxiyaSkinsRemainAvailableForCapture()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterCatalog>(
                "Assets/Content/Private/Characters/CharacterCatalog.asset");
            var character = catalog?.Get("luxiya");
            if (character == null || character.Skins.Count < 2)
            {
                Assert.Ignore("two real skins are not imported in this checkout.");
            }

            var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pgr-real-skins-" + System.Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(directory);
            var managerObject = new GameObject("RealSkinManager");
            var parent = new GameObject("RealSkinStage");
            try
            {
                var manager = managerObject.AddComponent<CharacterManager>();
                manager.Catalog = catalog;
                manager.Parent = parent.transform;
                var selection = managerObject.AddComponent<PGRDesktop.Home.CharacterSelectionController>();
                selection.Initialize(catalog, manager, () => new PGRDesktop.Settings.SettingsStore(System.IO.Path.Combine(directory, "settings.json")));
                yield return null;

                Assert.IsFalse(selection.Characters.Any(option => option.Id == character.Id));
                Assert.IsFalse(selection.SelectCharacter(character.Id));
                foreach (var skin in character.Skins)
                {
                    Assert.IsTrue(skin.PreviewOnly);
                    Assert.IsTrue(selection.SelectForCapture(character.Id, skin.Id), selection.LastError);
                    yield return null;
                    Assert.AreEqual(skin.Id, manager.Current.SkinId);
                    Assert.IsEmpty(selection.Skins);
                    Assert.IsFalse(selection.SelectSkin(skin.Id));
                    Assert.GreaterOrEqual(manager.Current.Root.GetComponentsInChildren<Renderer>(true).Length, 7);
                }
            }
            finally
            {
                Object.DestroyImmediate(managerObject);
                Object.DestroyImmediate(parent);
                System.IO.Directory.Delete(directory, true);
            }
#else
            Assert.Ignore("real catalog test only runs in the editor.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator RealCatalog_ShowsComposedCharacter()
        {
#if UNITY_EDITOR
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterCatalog>(
                "Assets/Content/Private/Characters/CharacterCatalog.asset");
            if (catalog == null)
            {
                Assert.Ignore("private character content is not imported in this checkout.");
            }

            Assert.IsEmpty(catalog.Validate(), "真实角色清单必须有效");


            var managerObject = new GameObject("RealCharacterManager");
            var parent = new GameObject("RealStage");
            try
            {
                var manager = managerObject.AddComponent<CharacterManager>();
                manager.Catalog = catalog;
                manager.Parent = parent.transform;

                var instance = manager.ShowCharacter("luxiya", "honglian");
                yield return null;


                Assert.IsNotNull(instance.Root);
                Assert.IsNotNull(instance.Animator);
                Assert.GreaterOrEqual(instance.Root.GetComponentsInChildren<Renderer>(true).Length, 7,
                    "组合角色应包含至少 7 个网格");
                Assert.AreEqual("honglian", instance.SkinId);

                var driver = instance.Root.GetComponent<CharacterInteractionDriver>();
                Assert.IsNotNull(driver, "真实角色必须带互动驱动");
                Assert.IsTrue(
                    System.Linq.Enumerable.Any(driver.Rules, rule => rule.Trigger == InteractionTrigger.IdleTimeout),
                    "应配置长待机动作");
                Assert.IsTrue(
                    System.Linq.Enumerable.Any(driver.Rules, rule => rule.Trigger == InteractionTrigger.RandomIdle),
                    "应配置随机待机动作");
            }
            finally
            {
                Object.DestroyImmediate(managerObject);
                Object.DestroyImmediate(parent);
            }
#else
            Assert.Ignore("real catalog test only runs in the editor.");
            yield break;
#endif
        }
    }
}
