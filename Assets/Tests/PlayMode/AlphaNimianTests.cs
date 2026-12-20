using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PGRDesktop.Characters;
using PGRDesktop.Home;
using PGRDesktop.Scenes;
using PGRDesktop.Settings;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PGRDesktop.Tests
{
    public class AlphaNimianTests
    {
        private const string Id = "alpha-nimian";
        private static readonly string[] CameraStates =
        {
            "BoardAct0201", "BoardAct0203", "BoardAct1001", "BoardAct1004", "BoardAct1006", "BoardAct1007"
        };

#if UNITY_EDITOR
        private static CharacterCatalog LoadCatalog() =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<CharacterCatalog>(
                "Assets/Content/Private/Characters/CharacterCatalog.asset");

        private static IEnumerator LoadHome()
        {
            var operation = SceneManager.LoadSceneAsync("Home");
            Assert.IsNotNull(operation, "Home scene must be registered in the build settings.");
            yield return operation;
            for (var frame = 0; frame < 240 && HomeUIController.Instance?.CharacterSelection == null; frame++)
                yield return null;
            Assert.IsNotNull(HomeUIController.Instance?.CharacterSelection);
            yield return null;
        }
#endif

        [UnityTest]
        public IEnumerator AlphaEnterCoversOpeningCut() => CheckOpeningCut(LobbyActions.Enter);

        [UnityTest]
        public IEnumerator AlphaUnattendedCoversOpeningCut() => CheckOpeningCut(LobbyActions.Unattended);

        private static IEnumerator CheckOpeningCut(string action)
        {
#if UNITY_EDITOR
            if (LoadCatalog()?.Get(Id) == null)
                Assert.Ignore("Alpha Nimian private assets are not imported in this checkout.");
            yield return LoadHome();
            var ui = HomeUIController.Instance;
            Assert.IsTrue(ui.CharacterSelection.SelectForCapture(Id, "default"));
            yield return null;
            var fade = GameObject.Find("LobbyPreviewFade").GetComponent<CanvasGroup>();
            Assert.IsTrue(ui.TryPlayLobbyAction(action));
            Assert.That(fade.alpha, Is.EqualTo(1f), "Cover the first pose before rendering the cut.");
            var animator = ui.CharacterSelection.Current.Animator;
            var hash = LobbyActions.StateHash(action);
            animator.speed = 0f;
            animator.Play(hash, 0, 0f);
            animator.Update(0f);
            var length = animator.GetCurrentAnimatorClipInfo(0)[0].clip.length;
            foreach (var (time, opacity) in new[] { (0.16f, 1f), (0.49f, 0.5f), (0.8f, 0f) })
            {
                animator.Play(hash, 0, time / length);
                animator.Update(0f);
                yield return null;
                Assert.That(fade.alpha, Is.EqualTo(opacity).Within(0.02f), $"{action} at {time}s");
            }
            animator.speed = 1f;
            Assert.IsTrue(ui.TryPlayLobbyAction(action));
            Assert.AreEqual(1f, fade.alpha);
            Assert.IsTrue(ui.TryPlayLobbyAction(LobbyActions.IdleState));
            yield return new WaitForSeconds(0.35f);
            Assert.Zero(fade.alpha);
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator RealCatalog_AlphaNimianUsesOriginalArtAndLobbyBindings()
        {
#if UNITY_EDITOR
            var catalog = LoadCatalog();
            var definition = catalog?.Get(Id);
            if (definition == null)
                Assert.Ignore("Alpha Nimian private assets are not imported in this checkout.");
            Assert.AreEqual("露西亚·逆冕", definition.DisplayName);
            Assert.AreEqual("default", definition.DefaultSkinId);
            Assert.AreEqual(1, definition.Skins.Count);
            Assert.AreEqual("泛用式·终", definition.GetSkin("default").DisplayName);
            Assert.AreEqual("R7LuxiyaMd010031", definition.GetSkin("default").Prefab.name);
            Assert.IsNotNull(CharacterPacks.LoadResource<Texture2D>("CharacterPortraits/" + Id),
                "The character selector must use the original 2D portrait.");
            Assert.IsNotNull(CharacterPacks.LoadResource<Texture2D>("CharacterPortraits/" + Id + "_default"),
                "The default skin card must use the original 2D portrait.");
            Assert.IsNotNull(CharacterPacks.LoadResource<Texture2D>("Shop/AlphaNimian"),
                "The shop must use the original 2D artwork.");

            var holder = new GameObject("AlphaNimianRigTest");
            try
            {
                var manager = holder.AddComponent<CharacterManager>();
                manager.Catalog = catalog;
                var character = manager.ShowCharacter(Id, "default");
                yield return null;
                var animator = character.Animator;
                Assert.IsNotNull(animator);
                Assert.IsNotNull(character.Root.GetComponent<LobbyAnimationEventReceiver>(),
                    "Source animation SFX events need a receiver so they do not log errors.");
                Assert.IsNotNull(animator.runtimeAnimatorController);
                foreach (var state in new[] { LobbyActions.IdleState }
                             .Concat(LobbyActions.All.Select(action => action.State)))
                {
                    Assert.IsTrue(animator.HasState(0, LobbyActions.StateHash(state)), state);
                }
                foreach (var state in LobbyActions.All.Select(action => action.State))
                {
                    Assert.IsNotNull(CharacterPacks.LoadResource<AudioClip>("Lobby/alpha-nimian/Voice/" + state),
                        state + " Mandarin voice");
                    Assert.IsNotNull(CharacterPacks.LoadResource<AudioClip>("Lobby/alpha-nimian/Voice/ja/" + state),
                        state + " Japanese voice");
                    Assert.IsNotNull(CharacterPacks.LoadResource<AudioClip>("Lobby/alpha-nimian/Voice/ca/" + state),
                        state + " Cantonese voice");
                    Assert.IsNotNull(CharacterPacks.LoadResource<TextAsset>("Lobby/alpha-nimian/Subtitles/" + state),
                        state + " subtitle");
                }

                var renderers = character.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.AreEqual(36, renderers.Length);
                foreach (var renderer in renderers)
                {
                    Assert.IsNotNull(renderer.sharedMesh, renderer.name);
                    Assert.IsNotNull(renderer.sharedMaterial, renderer.name);
                    Assert.IsTrue(renderer.sharedMaterial.shader.isSupported, renderer.name);
                }
                var active = renderers.Where(renderer => renderer.gameObject.activeSelf).ToArray();
                Assert.AreEqual(20, active.Length, "Only the 16 Onijinka EX shells may stay inactive.");
                var ribbon = active.Single(renderer => renderer.name == "R7LuxiyaMd010021Alpha01");
                StringAssert.DoesNotContain("EX", ribbon.sharedMaterial.mainTexture.name);
                var eye = active.Single(renderer => renderer.name == "R7LuxiyaMd010011Eye").sharedMaterial;
                foreach (var slot in new[] { "_MainTex", "_MaskTex", "_BumpMap", "_PBRMask", "_CubeMap", "_EmissionFlowMap" })
                    Assert.IsNotNull(eye.GetTexture(slot), slot);
                Assert.Greater(eye.GetFloat("_ReflectionStrength"), 0f);
                Assert.Greater(eye.GetFloat("_EmissionIntensity"), 0f);
                foreach (var hair in active.Where(renderer => renderer.name.Contains("Hair")))
                {
                    Assert.AreEqual(1f, hair.sharedMaterial.GetFloat("_UseBumpMap"));
                    Assert.IsNotNull(hair.sharedMaterial.GetTexture("_BumpMap"));
                }
                var entry = animator.runtimeAnimatorController.animationClips.Single(item => item.name == LobbyActions.Enter);
                var tracks = UnityEditor.AnimationUtility.GetCurveBindings(entry);
                foreach (var bone in new[] { 27, 28, 29, 32, 33 })
                {
                    var track = tracks.First(item => item.path.EndsWith("/BangsBone" + bone, StringComparison.Ordinal)
                        && item.propertyName == "m_LocalRotation.x");
                    Assert.IsNotNull(animator.transform.Find(track.path), track.path);
                    Assert.Greater(UnityEditor.AnimationUtility.GetEditorCurve(entry, track).length, 2);
                }
                foreach (var hidden in new[]
                         {
                             "R7LuxiyaMd010011AlphaEX", "R7LuxiyaMd010011Alpha01EX",
                             "R7LuxiyaMd010011Alpha04EX", "R7LuxiyaMd010011BodyEX01",
                             "R7LuxiyaMd010011BodyEX02", "R7LuxiyaMd010011Down01EX",
                             "R7LuxiyaMd010011EyeEX", "R7LuxiyaMd010011FaceEX",
                             "R7LuxiyaMd010011Hair01EX", "R7LuxiyaMd010011Hair02EX",
                             "R7LuxiyaMd010011Upper01EX", "R7LuxiyaMd010011Upper03EX",
                             "R7LuxiyaMd010011Upper04EX", "R7LuxiyaMd010021Alpha01EX",
                             "R7LuxiyaMd010031DownEX", "R7LuxiyaMd010031Upper02EX"
                         })
                    Assert.IsFalse(renderers.Single(renderer => renderer.name == hidden).gameObject.activeSelf, hidden);
                foreach (var common in new[]
                         {
                             "R7LuxiyaMd010011Alpha02", "R7LuxiyaMd010011Alpha03",
                             "R7LuxiyaMd010011Alpha04", "R7LuxiyaMd010011Alpha05",
                             "R7LuxiyaMd010011shade"
                         })
                    Assert.IsTrue(renderers.Single(renderer => renderer.name == common).gameObject.activeSelf, common);
                Assert.AreEqual(39, character.Root.GetComponentsInChildren<ShimmerBoneMotion>(true).Length,
                    "39 hair/cloth/ribbon springs remain after replacing the two chest springs.");

                var chest = animator.GetComponent<PyroathChestMotion>();
                Assert.IsTrue(chest != null && chest.enabled, "Both rigged chest springs must bind.");
                var spine = animator.transform.Find(
                    "Root/Bip001/Bip001Pelvis/Bip001Spine/Bip001Spine1/Bip001Spine2");
                var left = spine?.Find("ChestBoneL00");
                var right = spine?.Find("ChestBoneR00");
                Assert.IsNotNull(left);
                Assert.IsNotNull(right);
                chest.enabled = false;
                var originalPosition = animator.transform.position;
                var leftPose = left.localRotation;
                var rightPose = right.localRotation;
                chest.Apply(1f / 60f);
                animator.transform.position = originalPosition + Vector3.up * 0.023f;
                chest.Apply(1f / 60f);
                Assert.That(Quaternion.Angle(leftPose, left.localRotation), Is.InRange(3f, 9.02f));
                Assert.That(Quaternion.Angle(rightPose, right.localRotation), Is.InRange(3f, 9.02f));
                chest.RestoreAnimatedPose();
                animator.transform.position = originalPosition;
                chest.enabled = true;

                var shadows = character.Root.GetComponentsInChildren<FringeShadow>(true);
                Assert.AreEqual(1, shadows.Length, "Only one runtime fringe projector may be active.");
                var serialized = new UnityEditor.SerializedObject(shadows[0]);
                Assert.IsNotNull(serialized.FindProperty("fringe").objectReferenceValue);
                Assert.AreEqual(0.18f, serialized.FindProperty("strength").floatValue, 0.001f);
                Assert.IsNotNull(character.Root.GetComponentsInChildren<ShimmerFringeTransparency>(true)
                    .FirstOrDefault(), "The original close-range fringe blending must stay wired.");

                var forearm = character.Root.GetComponentsInChildren<Transform>(true)
                    .First(node => node.name == "Bip001RForearm");
                // The nested wrist prefab is saved under the forearm as "wrist".
                Assert.IsNotNull(forearm.GetComponentsInChildren<Transform>(true)
                        .FirstOrDefault(node => node != forearm && (node.name == "wrist" ||
                            node.name.StartsWith("FxR7LuxiyaBip001RForearm", StringComparison.Ordinal))),
                    "The original forearm ornament must stay mounted.");

                var performance = character.Root.GetComponent<LobbyPerformance>();
                Assert.IsNotNull(performance);
                var bindings = performance.Actions;
                Assert.AreEqual(LobbyActions.All.Count, bindings.Length);
                foreach (var state in LobbyActions.All.Select(action => action.State))
                    Assert.IsNotNull(bindings.Single(binding => binding.State == state).Voice, state);

                var external = bindings.Single(binding => binding.Event == LobbyActions.ExternalActivity);
                Assert.AreEqual(LobbyActions.AfterAppClose, external.State);
                Assert.AreEqual("链接时间过长", external.Label);
                Assert.IsNotNull(external.CameraTrack);
                Assert.IsNotNull(external.Effect);
                Assert.AreEqual("WeaponCase1", external.Mount);
                Assert.IsNotNull(external.EffectMotion);

                var idle = bindings.Single(binding => binding.Event == LobbyActions.AfterAppClose);
                Assert.AreEqual(LobbyActions.ExternalActivity, idle.State);
                Assert.AreEqual("空闲", idle.Label);
                Assert.IsNull(idle.CameraTrack);
                Assert.IsNull(idle.Effect);

                foreach (var state in CameraStates)
                    Assert.IsNotNull(bindings.Single(binding => binding.State == state).CameraTrack, state);
                for (var index = 0; index < CameraStates.Length; index++)
                {
                    var text = bindings.Single(binding => binding.State == CameraStates[index]).CameraTrack.text;
                    Assert.IsTrue(text.Contains("\"positionX\"") && text.Contains("\"rotationX\""), CameraStates[index]);
                    Assert.IsTrue(text.Contains("\"farPositionX\"") && text.Contains("\"farRotationX\""), CameraStates[index]);
                }
                Assert.IsFalse(bindings.Single(binding => binding.State == LobbyActions.ExternalActivity).CameraTrack != null &&
                    bindings.Single(binding => binding.State == LobbyActions.AfterAppClose).CameraTrack == null,
                    "The source 1007 camera belongs to the external-activity event.");

                var trust = bindings.Single(binding => binding.State == LobbyActions.TrustIncrease);
                Assert.IsNotNull(trust.Effect);
                Assert.IsNotNull(trust.EffectMotion);
                Assert.IsNotNull(trust.CameraTrack);
                var unattended = bindings.Single(binding => binding.State == LobbyActions.Unattended);
                Assert.IsNotNull(unattended.Effect);
                Assert.AreEqual("", unattended.Mount);
                Assert.IsNotNull(unattended.CameraTrack);
                var prop = unattended.AdditionalEffects.Single();
                Assert.AreEqual("WeaponCase1", prop.Mount);
                Assert.IsNotNull(prop.Motion);
                Assert.IsTrue(prop.Motion.legacy);
                Assert.AreEqual(2, prop.Prefab.GetComponentsInChildren<SkinnedMeshRenderer>().Length);

                animator.fireEvents = false;
                foreach (var state in new[] { LobbyActions.IdleState }
                             .Concat(LobbyActions.All.Select(action => action.State)))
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
                var face = renderers.Single(renderer => renderer.name == "R7LuxiyaMd010011Face");
                Assert.Greater(face.sharedMaterial.GetFloat("_PGRFaceRampStrength"), 0f,
                    "PrimoToon samples fringe depth only inside the portrait pass.");
                Assert.That(face.sharedMesh.blendShapeCount, Is.GreaterThanOrEqualTo(54));
                Assert.That(AlphaFaceWeightRange(animator, face, LobbyActions.IdleState), Is.GreaterThan(0.5f),
                    "The idle clip must drive at least one facial channel (blink/expression).");
                Assert.That(AlphaFaceWeightRange(animator, face, LobbyActions.TrustIncrease), Is.GreaterThan(0.5f),
                    "BoardAct1001 must drive at least one mouth/expression blendshape.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
#else
            Assert.Ignore("Real catalog test only runs in the editor.");
            yield break;
#endif
        }

#if UNITY_EDITOR
        private static float AlphaFaceWeightRange(Animator animator, SkinnedMeshRenderer face, string state)
        {
            var count = face.sharedMesh.blendShapeCount;
            var minimum = new float[count];
            var maximum = new float[count];
            for (var index = 0; index < count; index++)
            {
                minimum[index] = float.MaxValue;
                maximum[index] = float.MinValue;
            }
            for (var time = 0f; time <= 0.96f; time += 0.04f)
            {
                animator.Play(state, 0, time);
                animator.Update(0f);
                for (var index = 0; index < count; index++)
                {
                    var value = face.GetBlendShapeWeight(index);
                    minimum[index] = Mathf.Min(minimum[index], value);
                    maximum[index] = Mathf.Max(maximum[index], value);
                }
            }
            var range = 0f;
            for (var index = 0; index < count; index++)
                range = Mathf.Max(range, maximum[index] - minimum[index]);
            return range;
        }
#endif

        [Serializable]
        private sealed class SubtitleSegment
        {
            public string text;
            public float start, end;
        }

        [Serializable]
        private sealed class SubtitleData
        {
            public string text, japaneseText, cantoneseText;
            public SubtitleSegment[] mandarinSegments, japaneseSegments, cantoneseSegments;
        }

        [Test]
        public void AlphaNimianSubtitlesStaySimplifiedChineseInEveryLanguage()
        {
            var sample = CharacterPacks.LoadResource<TextAsset>(
                "Lobby/alpha-nimian/Subtitles/" + LobbyActions.Board1);
            if (sample == null)
                Assert.Ignore("Alpha Nimian private subtitles are not imported in this checkout.");
            foreach (var action in LobbyActions.All)
            {
                var asset = CharacterPacks.LoadResource<TextAsset>(
                    "Lobby/alpha-nimian/Subtitles/" + action.State);
                Assert.IsNotNull(asset, action.State);
                var data = JsonUtility.FromJson<SubtitleData>(asset.text);
                Assert.IsNotNull(data.mandarinSegments, action.State);
                Assert.IsNotEmpty(data.mandarinSegments, action.State);
                Assert.AreEqual(data.mandarinSegments.Length, data.japaneseSegments.Length, action.State);
                Assert.AreEqual(data.mandarinSegments.Length, data.cantoneseSegments.Length, action.State);
                Assert.AreEqual(data.text, string.Concat(data.mandarinSegments.Select(segment => segment.text)),
                    action.State);
                for (var index = 0; index < data.mandarinSegments.Length; index++)
                {
                    var mandarin = data.mandarinSegments[index];
                    var japanese = data.japaneseSegments[index];
                    var cantonese = data.cantoneseSegments[index];
                    Assert.AreEqual(mandarin.text, japanese.text, action.State + " Japanese segment " + index);
                    Assert.AreEqual(mandarin.text, cantonese.text, action.State + " Cantonese segment " + index);
                    Assert.IsTrue(mandarin.text.Any(character => character >= '\u4e00' && character <= '\u9fff'),
                        action.State + " must stay Simplified Chinese");
                    Assert.IsFalse(japanese.text.Any(character => character >= '\u3040' && character <= '\u30ff'),
                        action.State + " Japanese subtitles must not contain kana");
                    Assert.AreEqual(mandarin.text, LobbyPresentation.EvaluateSubtitle(asset.text,
                        LobbyVoiceLanguage.Japanese, (japanese.start + japanese.end) * 0.5f, false),
                        action.State + " Japanese segment " + index);
                    Assert.AreEqual(mandarin.text, LobbyPresentation.EvaluateSubtitle(asset.text,
                        LobbyVoiceLanguage.Cantonese, (cantonese.start + cantonese.end) * 0.5f, false),
                        action.State + " Cantonese segment " + index);
                }
            }
        }

        [UnityTest]
        public IEnumerator AssistantRotation_IncludesOwnedAlphaAndExcludesItWhenUnowned()
        {
#if UNITY_EDITOR
            var catalog = LoadCatalog();
            if (catalog?.Get(Id) == null || catalog.Get("pyroath") == null)
                Assert.Ignore("The local character packs are required for assistant rotation.");
            var path = Path.Combine(Application.temporaryCachePath,
                "alpha-rotation-" + Guid.NewGuid().ToString("N") + ".json");
            var holder = new GameObject("AlphaNimianRotationTest");
            try
            {
                var manager = holder.AddComponent<CharacterManager>();
                manager.Catalog = catalog;
                var selection = holder.AddComponent<CharacterSelectionController>();
                var store = new SettingsStore(path);
                var ownsAlpha = true;
                Func<string, string, string, bool> ownsSkin = (character, skin, defaultSkin) =>
                    character == "pyroath" || (ownsAlpha && character == Id);
                selection.Initialize(catalog, manager, () => store, null, ownsSkin);
                Assert.IsTrue(selection.SelectCharacter("pyroath", persist: false));
                Assert.IsTrue(selection.Characters.Any(character => character.Id == Id),
                    "Owned Alpha must enter the assistant rotation candidate set.");
                Assert.IsTrue(selection.RotateAssistant());
                Assert.AreEqual(Id, selection.CurrentCharacterId,
                    "With only Alpha and Pyroath selectable, rotation must reach Alpha.");

                ownsAlpha = false;
                selection.Initialize(catalog, manager, () => store, null, ownsSkin);
                Assert.IsFalse(selection.Characters.Any(character => character.Id == Id),
                    "Unowned Alpha must stay out of the assistant rotation candidate set.");
                yield return null;
            }
            finally
            {
                UnityEngine.Object.Destroy(holder);
                if (File.Exists(path))
                    File.Delete(path);
            }
#endif
        }

        [UnityTest]
        public IEnumerator AlphaPointerActions_InterruptAndKeepTheBeltInFrontOfTheThigh()
        {
#if UNITY_EDITOR
            yield return LoadHome();
            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            if (selection.Catalog.Get(Id) == null)
                Assert.Ignore("The local Alpha pack is required.");
            Assert.IsTrue(selection.SelectForCapture(Id, "default"), selection.LastError);
            yield return null;
            var animator = selection.Current.Animator;
            var area = home.CharacterArea;
            var pointer = new PointerEventData(EventSystem.current);
            home.UpdateLobbyActivity(Time.unscaledTimeAsDouble, new DesktopActivity(true, 0));
            animator.Update(0.22f);
            for (var i = 0; i < 3; i++)
            {
                area.OnPointerDown(pointer);
                area.OnPointerUp(pointer);
                area.OnPointerClick(pointer);
            }
            animator.Update(0f);
            animator.Update(0.22f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("BoardAct1002"));
            area.OnPointerDown(pointer);
            yield return new WaitForSecondsRealtime(0.18f);
            var swing = Vector2.right * Mathf.Min(Screen.width, Screen.height) * 0.05f;
            foreach (var position in new[] { swing, Vector2.zero, swing })
            {
                pointer.position = position;
                area.OnDrag(pointer);
            }
            area.OnPointerUp(pointer);
            area.OnPointerClick(pointer);
            animator.Update(0f);
            animator.Update(0.22f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("BoardAct1003"));
            var clearance = animator.GetComponent<AlphaBeltClearance>();
            Assert.IsTrue(clearance != null && clearance.isActiveAndEnabled);
            var duration = animator.GetCurrentAnimatorClipInfo(0).Single().clip.length;
            var pelvis = animator.transform.Find("Root/Bip001/Bip001Pelvis");
            var thigh = pelvis.Find("Bip001LThigh");
            var upper = pelvis.Find("SkirtBone53/SkirtBone54/SkirtBone55");
            var middle = upper.Find("SkirtBone56");
            animator.speed = 0f;
            foreach (var seconds in new[] { 7f, 7.5f, 8.5f, 9f, 9.5f, 10f, 13f })
            {
                animator.Play(LobbyActions.Shake, 0, seconds / duration);
                animator.Update(0f);
                // A coroutine resumed by yield null is already past Update's pose
                // restore. Sample the correction alongside the manual animator step.
                clearance.Apply();
                var top = thigh.InverseTransformPoint(upper.position);
                var mid = thigh.InverseTransformPoint(middle.position);
                Assert.Greater(top.y, 0.080f, $"upper strap at {seconds}s, {top:F4}");
                Assert.Greater(mid.y, 0.065f, $"middle strap at {seconds}s, {mid:F4}");
            }
            animator.speed = 1f;
            Assert.IsTrue(home.TryPlayLobbyAction(LobbyActions.IdleState));
            yield return new WaitForSeconds(0.35f);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.IdleState));
            var randomState = UnityEngine.Random.state;
            try
            {
                // Roll a successful single click through the shared character hit area.
                UnityEngine.Random.InitState(42);
                for (var attempt = 0; attempt < 10 && !animator.IsInTransition(0); attempt++)
                {
                    area.OnPointerDown(pointer);
                    area.OnPointerUp(pointer);
                    area.OnPointerClick(pointer);
                    home.UpdateLobbyActivity(Time.unscaledTimeAsDouble + 0.56, new DesktopActivity(true, 0));
                    animator.Update(0f);
                }
                animator.Update(0.22f);
                var clip = animator.GetCurrentAnimatorClipInfo(0).Single().clip;
                CollectionAssert.Contains(new[] { "BoardAct0201", "BoardAct0202", "BoardAct0203" }, clip.name);
            }
            finally
            {
                UnityEngine.Random.state = randomState;
            }
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator DesktopTimers_ResolveTheActualAlphaClipsOnce()
        {
#if UNITY_EDITOR
            yield return LoadHome();
            var home = HomeUIController.Instance;
            var selection = home.CharacterSelection;
            if (selection.Catalog.Get(Id) == null)
                Assert.Ignore("The local Alpha pack is required.");
            Assert.IsTrue(selection.SelectForCapture(Id, "default"), selection.LastError);
            yield return null;
            var animator = selection.Current.Animator;
            IEnumerator CheckAndReturn(string clip)
            {
                animator.Update(0.22f);
                yield return null;
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(clip), clip);
                Assert.AreEqual(clip, animator.GetComponent<AudioSource>().clip.name);
                Assert.IsTrue(home.TryPlayLobbyAction(LobbyActions.IdleState));
                yield return new WaitForSeconds(0.35f);
                Assert.IsNull(animator.GetComponent<AudioSource>().clip);
            }
            home.UpdateLobbyActivity(0, new DesktopActivity(true, 0));
            yield return CheckAndReturn("BoardAct1004");
            for (var seconds = 1; seconds < 1800; seconds++)
                home.UpdateLobbyActivity(seconds, new DesktopActivity(true, 0));
            Assert.IsNull(animator.GetComponent<AudioSource>().clip);
            home.UpdateLobbyActivity(1800, new DesktopActivity(true, 0));
            yield return CheckAndReturn("BoardAct1007");
            home.UpdateLobbyActivity(1801, new DesktopActivity(true, 0, appClosed: true));
            home.UpdateLobbyActivity(1840, new DesktopActivity(true, 39));
            Assert.IsNull(animator.GetComponent<AudioSource>().clip);
            home.UpdateLobbyActivity(1841, new DesktopActivity(true, 40));
            yield return CheckAndReturn("BoardAct1005");
            home.UpdateLobbyActivity(2100, new DesktopActivity(true, 299));
            Assert.IsNull(animator.GetComponent<AudioSource>().clip);
            home.UpdateLobbyActivity(2101, new DesktopActivity(true, 300));
            yield return CheckAndReturn("BoardAct1006");
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator AllLobbyActions_ReturnToIdleAndCleanPreviewStage()
        {
#if UNITY_EDITOR
            yield return LoadHome();
            var home = HomeUIController.Instance;
            var selection = home?.CharacterSelection;
            if (selection?.Catalog.Get(Id) == null)
                Assert.Ignore("Alpha Nimian private assets are not imported in this checkout.");
            Assert.IsTrue(selection.SelectForCapture(Id, "default"), selection.LastError);
            yield return null;
            yield return null;
            var character = selection.Current;
            var animator = character.Animator;
            var stage = UnityEngine.Object.FindObjectOfType<HomeStageController>();
            if (animator == null || stage == null)
                Assert.Ignore("Alpha lobby stage is unavailable.");
            var near = stage.NearCamera;
            var far = stage.FarCamera;
            var basePosition = character.Root.transform.position;
            var nearPosition = near.transform.position;
            var nearRotation = near.transform.rotation;
            var farPosition = far.transform.position;
            var farRotation = far.transform.rotation;
            var baseChildren = character.Root.GetComponentsInChildren<Transform>(true).Length;
            foreach (var action in LobbyActions.All)
            {
                Assert.IsTrue(home.TryPlayLobbyAction(action.State), action.State);
                animator.Update(0f);
                animator.Update(0.2f);
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(action.State), action.State);
                var clip = animator.GetCurrentAnimatorClipInfo(0).Single().clip;
                Assert.AreEqual(action.State, clip.name, action.State);
                Assert.IsFalse(clip.isLooping, action.State);
                yield return null;
                var sound = animator.GetComponent<AudioSource>();
                Assert.IsNotNull(sound);
                Assert.AreSame(CharacterPacks.LoadResource<AudioClip>("Lobby/alpha-nimian/Sfx/" + action.State),
                    sound.clip, action.State);
                Assert.IsTrue(sound.isPlaying, action.State);
                if (action.State == LobbyActions.Unattended)
                {
                    var mount = animator.transform.Find("Root/WeaponCase1");
                    var propMeshes = mount.GetComponentsInChildren<SkinnedMeshRenderer>();
                    Assert.AreEqual(2, propMeshes.Length);
                    foreach (var renderer in propMeshes)
                    {
                        Assert.IsNotNull(renderer.sharedMesh);
                        Assert.IsTrue(renderer.bones.All(bone => bone != null));
                        Assert.IsTrue(renderer.sharedMaterials.All(material => material != null));
                    }
                    animator.Play(action.State, 0, 30.45f / clip.length);
                    animator.Update(0f);
                    Assert.Greater(mount.localScale.magnitude, 1f);
                    animator.Play(action.State, 0, 30.65f / clip.length);
                    animator.Update(0f);
                    Assert.Less(mount.localScale.magnitude, 0.01f);
                    animator.Play(action.State, 0, 0.01f);
                    animator.Update(0f);
                }
                for (var sample = 0; sample < 8; sample++)
                    animator.Update(clip.length / 8f);
                animator.Update(0.25f);
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.IdleState),
                    action.State + " must return to idle after its clip.");
                Assert.AreEqual(basePosition, character.Root.transform.position, action.State);
                Assert.IsTrue(home.TryPlayLobbyAction(LobbyActions.IdleState), action.State + " idle");
                yield return new WaitForSeconds(0.3f);
                Assert.IsFalse(sound.isPlaying, action.State);
                Assert.IsNull(sound.clip, action.State);
                Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName(LobbyActions.IdleState), action.State);
                Assert.AreEqual(baseChildren, character.Root.GetComponentsInChildren<Transform>(true).Length,
                    action.State + " left temporary prop/effect objects under the character.");
                Assert.IsNull(character.Root.GetComponentsInChildren<Transform>(true)
                    .FirstOrDefault(node => node.name == "Lobby Preview Voice"), action.State + " voice");
                Assert.That(Vector3.Distance(near.transform.position, nearPosition), Is.LessThan(0.01f), action.State);
                Assert.That(Quaternion.Angle(near.transform.rotation, nearRotation), Is.LessThan(0.2f), action.State);
                Assert.That(Vector3.Distance(far.transform.position, farPosition), Is.LessThan(0.01f), action.State);
                Assert.That(Quaternion.Angle(far.transform.rotation, farRotation), Is.LessThan(0.2f), action.State);
            }
#endif
        }
    }
}
