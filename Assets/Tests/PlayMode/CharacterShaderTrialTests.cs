using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PGRDesktop.App;
using PGRDesktop.Characters;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PGRDesktop.Tests
{
    public class CharacterShaderTrialTests
    {
        private readonly List<Object> cleanup = new List<Object>();

        [TearDown]
        public void Cleanup()
        {
            foreach (var item in cleanup)
            {
                if (item != null)
                {
                    Object.DestroyImmediate(item);
                }
            }

            cleanup.Clear();
        }

        [Test]
        public void Apply_SwitchesBaseAndRestoresOriginalReferences()
        {
            var fixture = CreateFixture(includeSecondBase: false, includeTrialMaterial: true);

            Assert.IsTrue(fixture.Trial.Apply(fixture.Root, "primotoon"));
            Assert.AreEqual("primotoon", fixture.Trial.CurrentMode);
            Assert.AreSame(fixture.Primo, fixture.BaseRenderer.sharedMaterials[0]);
            Assert.AreSame(fixture.Overlay, fixture.OverlayRenderer.sharedMaterials[0]);

            Assert.IsTrue(fixture.Trial.Apply(fixture.Root, "liltoon"));
            Assert.AreEqual("liltoon", fixture.Trial.CurrentMode);
            Assert.AreSame(fixture.LilToon, fixture.BaseRenderer.sharedMaterials[0]);
            Assert.AreSame(fixture.Overlay, fixture.OverlayRenderer.sharedMaterials[0]);
        }

        [Test]
        public void Apply_RejectsUnknownModeWithoutChangingMaterials()
        {
            var fixture = CreateFixture(includeSecondBase: false, includeTrialMaterial: true);

            Assert.IsFalse(fixture.Trial.Apply(fixture.Root, "unknown"));
            Assert.AreEqual("liltoon", fixture.Trial.CurrentMode);
            Assert.AreSame(fixture.LilToon, fixture.BaseRenderer.sharedMaterials[0]);
        }

        [Test]
        public void Apply_MissingTrialMaterialDoesNotPartiallyApply()
        {
            var fixture = CreateFixture(includeSecondBase: true, includeTrialMaterial: false);

            Assert.IsFalse(fixture.Trial.Apply(fixture.Root, "primotoon"));
            Assert.AreEqual("liltoon", fixture.Trial.CurrentMode);
            Assert.AreSame(fixture.LilToon, fixture.BaseRenderer.sharedMaterials[0]);
            Assert.AreEqual("lilToon", fixture.SecondBaseRenderer.sharedMaterials[0].shader.name);
        }

        [Test]
        public void Apply_RejectsWrongShaderWithoutChangingMaterials()
        {
            var fixture = CreateFixture(includeSecondBase: false, includeTrialMaterial: true);
            fixture.Primo.shader = Shader.Find("PGRDesktop/CharacterOverlay");

            Assert.IsFalse(fixture.Trial.Apply(fixture.Root, "primotoon"));
            Assert.AreEqual("liltoon", fixture.Trial.CurrentMode);
            Assert.AreSame(fixture.LilToon, fixture.BaseRenderer.sharedMaterials[0]);
        }

        [UnityTest]
        public IEnumerator Diagnostics_SwitchesPrimoToonAndReportsActualShaders()
        {
            yield return LoadRealHome();
            var apply = typeof(AppShell).GetMethod("ApplyCharacterShaderMode");
            Assert.IsNotNull(apply, "AppShell must expose the real shader-mode diagnostic entry.");
            Assert.IsTrue((bool)apply.Invoke(null, new object[] { "primotoon" }));

            var trial = Object.FindObjectOfType<CharacterShaderTrial>();
            Assert.AreEqual("primotoon", trial.CurrentMode);
            foreach (var renderer in GameObject.Find("Stage/Character").GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var isOverlay = renderer.name.IndexOf("Eye", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                renderer.name.IndexOf("Cheek", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                renderer.name.IndexOf("Alpha", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                renderer.name.IndexOf("HairHET", System.StringComparison.OrdinalIgnoreCase) >= 0;
                if (!isOverlay)
                {
                    Assert.AreEqual(".festivity/PrimoToon", renderer.sharedMaterial.shader.name, renderer.name);
                }
            }
        }

        [UnityTest]
        public IEnumerator Diagnostics_UnknownModeFallsBackToLilToon()
        {
            yield return LoadRealHome();
            var apply = typeof(AppShell).GetMethod("ApplyCharacterShaderMode");
            Assert.IsNotNull(apply, "AppShell must expose the real shader-mode diagnostic entry.");
            apply.Invoke(null, new object[] { "primotoon" });
            Assert.IsFalse((bool)apply.Invoke(null, new object[] { "unknown" }));

            var trial = Object.FindObjectOfType<CharacterShaderTrial>();
            Assert.AreEqual("liltoon", trial.CurrentMode);
            foreach (var renderer in GameObject.Find("Stage/Character").GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.name.IndexOf("Eye", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    renderer.name.IndexOf("HairHET", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Assert.AreEqual("lilToon", renderer.sharedMaterial.shader.name, renderer.name);
                }
            }
        }

        [UnityTest]
        public IEnumerator Diagnostics_FixesIdlePoseAndDisablesInteraction()
        {
            yield return LoadRealHome();
            var character = GameObject.Find("Stage/Character");
            Assert.IsNotNull(character, "The real Honglian instance must be present.");
            var freeze = typeof(AppShell).GetMethod("FreezeCharacterForCapture");
            Assert.IsNotNull(freeze, "AppShell must expose the fixed-frame capture entry.");
            freeze.Invoke(null, new object[] { character });

            var animator = character.GetComponent<Animator>();
            var driver = character.GetComponent<CharacterInteractionDriver>();
            Assert.IsNotNull(animator);
            Assert.IsNotNull(driver);
            Assert.AreSame(driver, PGRDesktop.Home.HomeUIController.Instance.CharacterArea.Driver);
            Assert.IsFalse(driver.enabled);
            Assert.AreEqual(0f, animator.speed);
            Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Idle"));
            Assert.AreEqual(0.25f, animator.GetCurrentAnimatorStateInfo(0).normalizedTime, 0.001f);
        }

        private static IEnumerator LoadRealHome()
        {
            var operation = SceneManager.LoadSceneAsync("Home");
            Assert.IsNotNull(operation);
            yield return operation;
            yield return null;
            var selection = PGRDesktop.Home.HomeUIController.Instance.CharacterSelection;
            Assert.IsTrue(selection.SelectForCapture("luxiya", "honglian"), selection.LastError);
            yield return null;
        }

        private Fixture CreateFixture(bool includeSecondBase, bool includeTrialMaterial)
        {
            var root = new GameObject("Character");
            cleanup.Add(root);
            var trialObject = new GameObject("Trial");
            cleanup.Add(trialObject);
            var trial = trialObject.AddComponent<CharacterShaderTrial>();
            var lilToon = Material("lilToon", "base-liltoon");
            var primo = includeTrialMaterial ? Material(".festivity/PrimoToon", "base-primo") : null;
            var overlay = Material("PGRDesktop/CharacterOverlay", "eye-overlay");
            var baseRenderer = root.AddComponent<SkinnedMeshRenderer>();
            baseRenderer.sharedMaterials = new[] { lilToon };
            var eye = new GameObject("Eye");
            cleanup.Add(eye);
            eye.transform.SetParent(root.transform, false);
            var eyeRenderer = eye.AddComponent<SkinnedMeshRenderer>();
            eyeRenderer.sharedMaterials = new[] { overlay };
            trial.Entries.Add(new CharacterShaderTrial.Entry
            {
                RendererName = baseRenderer.name,
                LilToon = new[] { lilToon },
                PrimoToon = primo != null ? new[] { primo } : new Material[0],
            });

            SkinnedMeshRenderer second = null;
            if (includeSecondBase)
            {
                var secondObject = new GameObject("Cloth");
                cleanup.Add(secondObject);
                secondObject.transform.SetParent(root.transform, false);
                second = secondObject.AddComponent<SkinnedMeshRenderer>();
                second.sharedMaterials = new[] { Material("lilToon", "cloth-liltoon") };
                trial.Entries.Add(new CharacterShaderTrial.Entry
                {
                    RendererName = second.name,
                    LilToon = second.sharedMaterials,
                    PrimoToon = new Material[0],
                });
            }

            return new Fixture
            {
                Root = root,
                Trial = trial,
                BaseRenderer = baseRenderer,
                SecondBaseRenderer = second,
                OverlayRenderer = eyeRenderer,
                LilToon = lilToon,
                Primo = primo,
                Overlay = overlay,
            };
        }

        private Material Material(string shader, string name)
        {
            var material = new Material(Shader.Find(shader)) { name = name };
            cleanup.Add(material);
            return material;
        }

        private sealed class Fixture
        {
            public GameObject Root;
            public CharacterShaderTrial Trial;
            public SkinnedMeshRenderer BaseRenderer;
            public SkinnedMeshRenderer SecondBaseRenderer;
            public SkinnedMeshRenderer OverlayRenderer;
            public Material LilToon;
            public Material Primo;
            public Material Overlay;
        }
    }
}
