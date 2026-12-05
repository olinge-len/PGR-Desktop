using System.Collections;
using NUnit.Framework;
using System.Linq;
using PGRDesktop.Characters;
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
                var expected = catalog.Get("selena-pianissimo") == null
                    ? new[] { pyroath.Id } : new[] { pyroath.Id, "selena-pianissimo" };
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
