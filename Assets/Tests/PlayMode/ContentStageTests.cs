using System.Collections;
using NUnit.Framework;
using PGRDesktop.Home;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PGRDesktop.Tests
{
    /// <summary>
    /// Task 6 gate: the real (locally imported) character and hangar must be present, textured and
    /// animated inside the Home scene. Tests are ignored when the private content is not imported.
    /// </summary>
    public class ContentStageTests
    {
        private static IEnumerator LoadHome()
        {
            var operation = SceneManager.LoadSceneAsync("Home");
            Assert.IsNotNull(operation, "Home scene must be registered in the build settings.");
            yield return operation;
            yield return null;

            // Stage assertions describe the hangar baseline; force it so a persisted scene choice
            // from another test or from the user settings cannot change the fixture.
            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            if (stage != null && stage.Get("hangar") != null)
            {
                stage.Show("hangar");
                yield return null;
            }
        }

        private static GameObject RequireCharacter()
        {
            var character = GameObject.Find("Stage/Character");
            if (character == null)
            {
                Assert.Ignore("private character content is not imported in this checkout.");
            }

            return character;
        }

        private static GameObject RequireHonglian()
        {
            RequireCharacter();
            var selection = HomeUIController.Instance.CharacterSelection;
            Assert.IsTrue(selection.SelectForCapture("luxiya", "honglian"), selection.LastError);
            return selection.Current.Root;
        }

        [UnityTest]
        public IEnumerator Stage_ContainsTexturedCharacterAndHangar()
        {
            yield return LoadHome();
            var character = RequireCharacter();

            var characterRenderers = character.GetComponentsInChildren<SkinnedMeshRenderer>();
            Assert.GreaterOrEqual(characterRenderers.Length, 7, "The character must have its skinned meshes imported.");
            foreach (var renderer in characterRenderers)
            {
                Assert.IsNotNull(renderer.sharedMaterial, $"Renderer '{renderer.name}' has no material (would render pink).");
                Assert.AreNotEqual("Default-Material", renderer.sharedMaterial.name, $"Renderer '{renderer.name}' still uses the default material.");
                Assert.IsNotNull(renderer.sharedMaterial.mainTexture, $"Renderer '{renderer.name}' has no albedo texture.");
            }

            var hangar = GameObject.Find("Stage/Hangar");
            Assert.IsNotNull(hangar, "The hangar environment must be present.");
            var hangarRenderers = hangar.GetComponentsInChildren<Renderer>(true);
            Assert.Greater(hangarRenderers.Length, 30, "The hangar must contain its mesh renderers.");
            foreach (var renderer in hangarRenderers)
            {
                Assert.IsNotNull(renderer.sharedMaterial, $"Hangar renderer '{renderer.name}' has no material.");
            }
        }

        [UnityTest]
        public IEnumerator Hangar_ContainsOriginalCeilingLights()
        {
            yield return LoadHome();
            RequireCharacter();

            for (var index = 1; index <= 4; index++)
            {
                var light = GameObject.Find("Stage/Hangar/UiMain3dDeng0" + index);
                Assert.IsNotNull(light, $"Original ceiling light UiMain3dDeng0{index} is missing.");
                var renderer = light.GetComponentInChildren<Renderer>(true);
                Assert.IsNotNull(renderer, $"Ceiling light UiMain3dDeng0{index} has no renderer.");
                Assert.IsNotNull(renderer.sharedMaterial, $"Ceiling light UiMain3dDeng0{index} has no emissive material.");
            }
        }

        [UnityTest]
        public IEnumerator Hangar_WindowGlassUsesItsTransparentMaterial()
        {
            yield return LoadHome();
            RequireCharacter();

            var hangar = GameObject.Find("Stage/Hangar");
            var glassCount = 0;
            foreach (var renderer in hangar.GetComponentsInChildren<Renderer>())
            {
                var material = renderer.sharedMaterial;
                if (material == null || material.name != "M_uism02b")
                {
                    continue;
                }

                glassCount++;
                Assert.AreEqual("PGRDesktop/HangarGlass", material.shader.name);
                Assert.AreEqual((int)UnityEngine.Rendering.RenderQueue.Transparent, material.renderQueue);
                Assert.AreEqual("boli", material.mainTexture.name);
                Assert.That(material.color.a, Is.InRange(0.01f, 0.99f));
            }

            Assert.Greater(glassCount, 0, "The authored window glass is missing.");
        }

        [UnityTest]
        public IEnumerator HangarFloorReflection_PreservesLightmapAndReleasesOnSceneSwitch()
        {
            yield return LoadHome();
            RequireCharacter();

            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            var hangar = stage.Get("hangar").Root;
            var reflection = hangar.GetComponentInChildren<PGRDesktop.Scenes.HangarFloorReflection>();
            Assert.IsNotNull(reflection);
            var floor = System.Array.Find(hangar.GetComponentsInChildren<MeshRenderer>(), renderer => renderer.name == "uism02mdimian01");
            Assert.IsNotNull(floor);

            var block = new MaterialPropertyBlock();
            floor.GetPropertyBlock(block);
            var lightmap = block.GetTexture("_LightMap");
            Assert.IsNotNull(lightmap);

            var screenshot = App.ScreenshotCapture.CaptureStage(Camera.main, 320, 180);
            Object.Destroy(screenshot);
            floor.GetPropertyBlock(block);
            var reflected = block.GetTexture("_FloorReflectionTex") as RenderTexture;
            Assert.IsNotNull(reflected);
            Assert.AreEqual(160, reflected.width);
            Assert.AreEqual(90, reflected.height);
            Assert.AreEqual(1f, block.GetFloat("_FloorReflectionEnabled"));
            Assert.AreSame(lightmap, block.GetTexture("_LightMap"));

            hangar.SetActive(false);
            Assert.IsFalse(hangar.activeSelf);
            floor.GetPropertyBlock(block);
            Assert.AreEqual(0f, block.GetFloat("_FloorReflectionEnabled"));
            Assert.IsFalse(reflected.IsCreated());
            Assert.IsTrue(stage.Show("hangar"));
        }

        [UnityTest]
        public IEnumerator Character_BaseMaterials_UsePgrShader()
        {
            yield return LoadHome();
            var character = RequireHonglian();

            foreach (var renderer in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var isOverlay = renderer.name.IndexOf("Eye", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                renderer.name.IndexOf("Cheek", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                renderer.name.IndexOf("Alpha", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                                renderer.name.IndexOf("HairHET", System.StringComparison.OrdinalIgnoreCase) >= 0;
                Assert.IsNotNull(renderer.sharedMaterial, $"Renderer '{renderer.name}' has no material.");
                if (isOverlay)
                {
                    // Eye/Cheek/Alpha are compositing layers: they may use the overlay shader or a
                    // regular character material when the extracted prefab has no overlay slot.
                    var overlayShader = renderer.sharedMaterial.shader.name;
                    Assert.IsTrue(overlayShader == "PGRDesktop/CharacterOverlay" || overlayShader == "PGRDesktop/Character" || overlayShader == "lilToon",
                        $"Overlay renderer '{renderer.name}' uses an unexpected shader: {overlayShader}");
                    continue;
                }

                var baseShader = renderer.sharedMaterial.shader.name;
                Assert.AreEqual(".festivity/PrimoToon", baseShader,
                    $"Honglian renderer '{renderer.name}' must use the selected PrimoToon default when its trial binding is installed.");
            }
        }

        [UnityTest]
        public IEnumerator LightmappedMeshes_ContainExportedUv2()
        {
            yield return LoadHome();
            RequireCharacter();

            var hangar = GameObject.Find("Stage/Hangar");
            Assert.IsNotNull(hangar, "The hangar environment must be present.");
            var lightmaps = hangar.GetComponent<Scenes.SceneLightmapSet>();
            Assert.IsNotNull(lightmaps, "The hangar must have its baked lightmap binding.");
            Assert.Greater(lightmaps.Renderers.Length, 0, "At least one hangar renderer must use a baked lightmap.");

            foreach (var renderer in lightmaps.Renderers)
            {
                var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
                Assert.IsNotNull(mesh, $"Lightmapped renderer '{renderer.name}' has no mesh.");
                Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord1),
                    $"Lightmapped renderer '{renderer.name}' lost its second UV channel during FBX export.");
            }
        }

        [UnityTest]
        public IEnumerator Character_PlaysIdleAnimation()
        {
            yield return LoadHome();
            var character = RequireHonglian();
            yield return null;

            var animator = character.GetComponent<Animator>();
            Assert.IsNotNull(animator, "The character must have an Animator.");
            Assert.IsNotNull(animator.runtimeAnimatorController, "The character must have an AnimatorController assigned.");

            animator.Play("Idle", 0, 0f);
            yield return new WaitForSeconds(0.5f);

            var state = animator.GetCurrentAnimatorStateInfo(0);
            Assert.IsTrue(state.IsName("Idle"), $"The default state must be Idle, was '{state.shortNameHash}'.");
            var firstTime = state.normalizedTime;

            yield return new WaitForSeconds(1f);

            var secondState = animator.GetCurrentAnimatorStateInfo(0);
            Assert.AreNotEqual(firstTime, secondState.normalizedTime,
                "The idle animation must advance over time instead of showing a static model.");
        }

        [UnityTest]
        public IEnumerator Camera_FramesTheCharacter()
        {
            yield return LoadHome();
            var character = RequireCharacter();
            var camera = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>().NearCamera;
            Assert.IsNotNull(camera, "A main camera is required.");

            var center = character.transform.position + Vector3.up * 1.0f;
            var distance = Vector3.Distance(camera.transform.position, center);
            Assert.Greater(distance, 1.2f, "The camera must not be inside the character.");
            Assert.Less(distance, 8f, "The camera must frame the character from a usable distance.");

            var viewport = camera.WorldToViewportPoint(center);
            Assert.Greater(viewport.z, 0f, "The character must be in front of the camera.");
            Assert.IsTrue(viewport.x > 0f && viewport.x < 1f, $"The character must be horizontally on screen (x={viewport.x}).");
            Assert.IsTrue(viewport.y > 0f && viewport.y < 1f, $"The character must be vertically on screen (y={viewport.y}).");
        }

        [UnityTest]
        public IEnumerator Hangar_FramesCharacterLikeReference()
        {
            yield return LoadHome();
            var character = RequireCharacter();
            var camera = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>().NearCamera;
            Assert.IsNotNull(camera, "A main camera is required.");

            var bottom = camera.WorldToViewportPoint(character.transform.position);
            var top = camera.WorldToViewportPoint(character.transform.position + Vector3.up * 1.75f);
            var height = top.y - bottom.y;
            var centerX = bottom.x;
            Debug.Log($"[PGRDesktop] reference frame: top={top.y:F3} height={height:F3} centerX={centerX:F3}");
            Assert.GreaterOrEqual(top.y, 0.82f, "The character's head is too low in the reference frame.");
            Assert.LessOrEqual(top.y, 0.90f, "The character's head is too high in the reference frame.");
            Assert.That(height, Is.InRange(1.11f, 1.21f), "The reference frame crops the character's lower legs.");
            Assert.Less(bottom.y, -0.20f, "The character's boots should sit below the frame.");
            Assert.GreaterOrEqual(centerX, 0.47f, "The character is too far left.");
            Assert.LessOrEqual(centerX, 0.53f, "The character is too far right.");
        }

        [UnityTest]
        public IEnumerator HomeCamera_DoesNotStackPostProcessingPipelines()
        {
            yield return LoadHome();
            RequireCharacter();

            var camera = Camera.main;
            Assert.IsNotNull(camera, "A main camera is required.");
            var hasLegacyFx = camera.GetComponent<App.StagePostFx>() != null;
            var hasPpv2 = camera.GetComponent<UnityEngine.Rendering.PostProcessing.PostProcessLayer>() != null;
            Assert.IsFalse(hasLegacyFx && hasPpv2,
                "The camera must not apply both the custom PostFx and Post Processing Stack v2.");
        }

        [UnityTest]
        public IEnumerator EyeOverlay_DoesNotClipIrisDetail()
        {
            yield return LoadHome();
            var character = RequireHonglian();

            foreach (var renderer in character.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.name.IndexOf("Eye", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                var material = renderer.sharedMaterial;
                Assert.IsNotNull(material, $"Eye renderer '{renderer.name}' has no material.");
                if (!material.HasProperty("_AlphaBoost"))
                {
                    continue;
                }

                var tint = material.GetColor("_Color");
                Assert.LessOrEqual(Mathf.Max(tint.r, tint.g, tint.b), 1f,
                    "Eye tint must not multiply the iris beyond its authored colour range.");
                Assert.LessOrEqual(tint.g, 0.75f,
                    "The iris must stay red rather than bright orange after the face outline is removed.");
                Assert.AreEqual(0.15f, material.GetFloat("_HETStrength"), 0.001f,
                    "EyeHET is limited to a subtle highlight after the raw eye baseline is established.");
                Assert.LessOrEqual(material.GetFloat("_LightColorIntensity"), 1f,
                    "Eye lighting must not push the whole iris into white.");
                Assert.LessOrEqual(material.GetFloat("_AlphaBoost"), 1.5f,
                    "Eye opacity must preserve the antialiased iris edge.");
                Assert.LessOrEqual(material.GetFloat("_HETStrength"), 0.75f,
                    "Eye highlights must leave the dark pupil and coloured iris readable.");
                Assert.AreEqual(1f, material.GetFloat("_Opaque"),
                    "The authored eye material is opaque; its main-texture alpha must not filter out the iris.");
                Assert.AreEqual(0f, material.GetFloat("_DstBlend"), "The eye must not alpha-blend away its iris.");
                Assert.AreEqual(1f, material.GetFloat("_ZWrite"), "The opaque eye must write depth like the authored material.");
                Assert.AreEqual(1f, material.GetFloat("_HETMatcap"),
                    "EyeHET must use the eye's view-space normal instead of a flat unrelated UV overlay.");
            }
        }

        [UnityTest]
        public IEnumerator HangarCeiling_DoesNotDoubleDarkenAlbedo()
        {
            yield return LoadHome();
            RequireCharacter();

            var hangar = GameObject.Find("Stage/Hangar");
            Assert.IsNotNull(hangar, "The hangar environment must be present.");
            foreach (var renderer in hangar.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name.IndexOf("uism02dtianhuaban03", System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                var tint = renderer.sharedMaterial.GetColor("_Color");
                Assert.GreaterOrEqual(Mathf.Min(tint.r, tint.g, tint.b), 0.65f,
                    "The ceiling already has dark albedo and baked lighting; another dark tint removes all surface detail.");
                Assert.GreaterOrEqual(renderer.sharedMaterial.GetFloat("_Ambient"), 0.35f,
                    "Weak baked regions need enough indirect light to keep the ceiling panels readable.");
                yield break;
            }

            Assert.Fail("The authored hangar ceiling renderer is missing.");
        }

        [UnityTest]
        public IEnumerator DefaultPostFx_PreservesCharacterHighlightColour()
        {
            yield return LoadHome();
            RequireCharacter();

            var postFx = Camera.main.GetComponent<App.StagePostFx>();
            Assert.IsNotNull(postFx, "The calibrated stage post processor must be active.");
            var field = typeof(App.StagePostFx).GetField("material", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field);
            var material = field.GetValue(postFx) as Material;
            Assert.IsNotNull(material, "The stage post processor must initialise its material.");
            Assert.LessOrEqual(material.GetFloat("_Brightness"), 1.05f,
                "Global exposure compensation must not clip the face and eye highlights.");
            Assert.LessOrEqual(material.GetFloat("_Saturation"), 1.2f,
                "Global saturation must not turn the authored red hair highlights into flat neon red.");
            Assert.LessOrEqual(material.GetFloat("_BloomIntensity"), 0.35f,
                "Bloom must not wash the iris and small facial features into the surrounding skin.");
            Assert.LessOrEqual(material.GetFloat("_LinearToSrgb"), 0.5f,
                "The composite must not gamma-encode the stage a second time and wash out the character.");

            var stage = Object.FindObjectOfType<PGRDesktop.Scenes.HomeStageController>();
            var hangarBloom = stage.Get("hangar").WideBloomIntensity;
            Assert.Greater(hangarBloom, 0f);
            Assert.AreEqual(hangarBloom, postFx.WideBloomIntensity);
            foreach (var scene in stage.AllScenes)
            {
                if (scene.Id != "hangar" && scene.Root != null)
                {
                    Assert.IsTrue(stage.Show(scene.Id));
                    Assert.AreEqual(scene.WideBloomIntensity, postFx.WideBloomIntensity);
                }
            }
            Assert.IsTrue(stage.Show("hangar"));
            Assert.AreEqual(hangarBloom, postFx.WideBloomIntensity);
        }

        [UnityTest]
        public IEnumerator HomeUi_StaysTransparentOverTheRealStage()
        {
            yield return LoadHome();
            RequireCharacter();

            var controller = HomeUIController.Instance;
            Assert.IsNotNull(controller);
            Assert.IsTrue(controller.UsingRealStage, "The UI must know that a real 3D stage is present.");
            Assert.IsNotNull(controller.CharacterArea, "The character hit area must still exist over the 3D character.");
        }
    }
}
