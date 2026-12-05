using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class PrimoToonTrialBuilderTests
    {
        private const string PrefabPath = "Assets/Content/Private/Characters/Honglian/Prefabs/R1LuxiyaMd010011.prefab";
        private const string BaselineFolder = "Assets/Content/Private/Characters/Honglian/Materials";
        private const string TrialFolder = "Assets/Content/Private/Characters/Honglian/PrimoToonTrial/Materials";

        [Test]
        public void Build_CreatesIndependentSafeMaterialsWithoutMutatingBaseline()
        {
            if (!File.Exists(PrefabPath))
            {
                Assert.Ignore("private Honglian content is not imported in this checkout.");
            }

            var baselineHashes = HashBaselineMaterials();
            var builderType = Type.GetType("PGRDesktop.Editor.PrimoToonTrialBuilder, PGRDesktop.Editor");
            Assert.IsNotNull(builderType, "The isolated PrimoToon trial builder must exist.");
            var build = builderType.GetMethod("Build", Type.EmptyTypes);
            Assert.IsNotNull(build, "The trial builder must expose Build().");
            build.Invoke(null, null);

            var normalImporter = (TextureImporter)AssetImporter.GetAtPath(
                "Assets/Content/Private/Characters/Honglian/R1Luxiya01001NM.png");
            Assert.AreEqual(TextureImporterType.NormalMap, normalImporter.textureType);
            Assert.AreEqual(TextureImporterSwizzle.A, normalImporter.swizzleR);
            Assert.AreEqual(TextureImporterSwizzle.One, normalImporter.swizzleA);

            Assert.AreNotEqual(BaselineFolder, TrialFolder, "Trial output must not overwrite the lilToon material directory.");
            var files = Directory.GetFiles(TrialFolder, "*.mat");
            Assert.Greater(files.Length, 0, "The trial must create actual PrimoToon materials.");

            foreach (var file in files)
            {
                var path = file.Replace('\\', '/');
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                Assert.IsNotNull(material, $"Trial material did not import: {path}");
                Assert.AreEqual(".festivity/PrimoToon", material.shader.name, path);
                Assert.AreEqual(0f, material.GetFloat("_UseFaceMapNew"), "Unverified FaceHET semantics must stay disabled.");
                Assert.AreEqual(0f, material.GetFloat("_UseShadowRamp"), "A Genshin packed ramp must not be forced onto PGR materials.");
                Assert.AreEqual(0f, material.GetFloat("_UseVertexColorAO"), "Unverified vertex colours must not darken the whole character as AO.");
                Assert.AreEqual(0f, material.GetFloat("_MetalMaterial"), "A white fallback lightmap must not turn every material metallic.");
                Assert.AreEqual(0f, material.GetFloat("_ToggleEyeGlow"), "Eye glow must not stack onto the existing overlay.");
                Assert.AreEqual(0f, material.GetFloat("_UseWeapon"), "Character materials must not run the weapon dissolve path.");
                var main = material.GetTexture("_MainTex");
                Assert.IsNotNull(main, $"Trial material lost its albedo: {path}");
                Assert.AreEqual(main.name + "AO", material.GetTexture("_LightMapTex").name,
                    $"Trial material must use the authored PGR AO map instead of a white fallback: {path}");
                Assert.AreEqual(1f, material.GetFloat("_UseLightMapColorAO"), $"The authored AO must be active: {path}");
                if (material.name.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Assert.AreEqual(0f, material.GetFloat("_OutlineType"),
                        "The face outline shell must not cover the eye mesh during the compositing test.");
                    Assert.AreEqual("R1Luxiya01001SkinFace", material.GetTexture("_PGRFaceRamp").name);
                    Assert.Greater(material.GetFloat("_PGRFaceRampStrength"), 0f);
                }
                else
                {
                    Assert.AreEqual(0f, material.GetFloat("_PGRFaceRampStrength"));
                }
                if (material.name.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Assert.AreEqual(main.name + "HET", material.GetTexture("_HairHETTex") != null ? material.GetTexture("_HairHETTex").name : string.Empty,
                        "PrimoToon hair must retain the authored HET highlight texture.");
                    Assert.AreEqual(0.35f, material.GetFloat("_HairHETStrength"), 0.0001f);
                }
            }

            var afterHashes = HashBaselineMaterials();
            CollectionAssert.AreEqual(baselineHashes, afterHashes, "Building the trial must not rewrite existing lilToon materials.");
        }

        [Test]
        public void Cleanup_RemovesStageBindingAndCanRebuild()
        {
            if (!File.Exists(PrefabPath))
            {
                Assert.Ignore("private Honglian content is not imported in this checkout.");
            }

            var baselineHashes = HashBaselineMaterials();
            var builderType = Type.GetType("PGRDesktop.Editor.PrimoToonTrialBuilder, PGRDesktop.Editor");
            Assert.IsNotNull(builderType);
            builderType.GetMethod("Build", Type.EmptyTypes).Invoke(null, null);
            var stage = GameObject.Find("Stage");
            Assert.IsNotNull(stage.GetComponent<PGRDesktop.Characters.CharacterShaderTrial>());

            try
            {
                var cleanup = builderType.GetMethod("Cleanup", Type.EmptyTypes);
                Assert.IsNotNull(cleanup, "The trial must provide an explicit scene/material cleanup entry.");
                cleanup.Invoke(null, null);
                Assert.IsNull(GameObject.Find("Stage").GetComponent<PGRDesktop.Characters.CharacterShaderTrial>(),
                    "Cleanup must remove the serialized trial component from Home.");
                CollectionAssert.AreEqual(baselineHashes, HashBaselineMaterials());
            }
            finally
            {
                builderType.GetMethod("Build", Type.EmptyTypes).Invoke(null, null);
            }
        }

        [Test]
        public void Preset_ValuesSurviveRebuild()
        {
            if (!File.Exists(PrefabPath) || Shader.Find(".festivity/PrimoToon") == null)
            {
                Assert.Ignore("the private Honglian trial is not imported in this checkout.");
            }

            const string presetPath = "Assets/Content/Rendering/HonglianPrimoToon.asset";
            var builderType = Type.GetType("PGRDesktop.Editor.PrimoToonTrialBuilder, PGRDesktop.Editor");
            Assert.IsNotNull(builderType);
            var build = builderType.GetMethod("Build", Type.EmptyTypes);
            build.Invoke(null, null);
            var preset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(presetPath);
            Assert.IsNotNull(preset, "The builder must create a stable, human-editable render preset.");
            var serialized = new SerializedObject(preset);
            var outline = serialized.FindProperty("OutlineWidth");
            var face = serialized.FindProperty("FaceLightArea");
            var clothShadowWidth = serialized.FindProperty("ClothShadowWidth");
            Assert.IsNotNull(outline);
            Assert.IsNotNull(face);
            Assert.IsNotNull(clothShadowWidth);
            var oldOutline = outline.floatValue;
            var oldFace = face.floatValue;
            var oldClothShadowWidth = clothShadowWidth.floatValue;

            try
            {
                outline.floatValue = 0.017f;
                face.floatValue = 0.42f;
                clothShadowWidth.floatValue = 0.22f;
                serialized.ApplyModifiedProperties();
                build.Invoke(null, null);
                var faceMaterial = AssetDatabase.LoadAssetAtPath<Material>(TrialFolder + "/M_R1Luxiya01001Face.mat");
                var hairMaterial = AssetDatabase.LoadAssetAtPath<Material>(TrialFolder + "/M_R1Luxiya01001Hair.mat");
                var clothMaterial = AssetDatabase.LoadAssetAtPath<Material>(TrialFolder + "/M_R1Luxiya01001Cloth01.mat");
                var bodyMaterial = AssetDatabase.LoadAssetAtPath<Material>(TrialFolder + "/M_R1Luxiya01001Body01.mat");
                Assert.AreEqual(0f, faceMaterial.GetFloat("_OutlineType"));
                Assert.AreEqual(0.42f, faceMaterial.GetFloat("_LightArea"), 0.0001f);
                Assert.AreEqual(0.017f * serialized.FindProperty("HairOutlineScale").floatValue, hairMaterial.GetFloat("_OutlineWidth"), 0.0001f);
                Assert.AreEqual(0.017f, clothMaterial.GetFloat("_OutlineWidth"), 0.0001f);
                Assert.Less(Vector4.Distance(serialized.FindProperty("HairOutlineColor").colorValue, hairMaterial.GetColor("_OutlineColor2")), 0.0001f);
                Assert.Less(Vector4.Distance(serialized.FindProperty("ClothOutlineColor").colorValue, clothMaterial.GetColor("_OutlineColor2")), 0.0001f);
                Assert.AreEqual(0.22f, clothMaterial.GetFloat("_PGRClothShadowWidth"), 0.0001f);
                Assert.AreEqual(0.22f, bodyMaterial.GetFloat("_PGRClothShadowWidth"), 0.0001f);
                Assert.AreEqual(0f, faceMaterial.GetFloat("_PGRClothShadowWidth"));
                Assert.AreEqual(0f, hairMaterial.GetFloat("_PGRClothShadowWidth"));
            }
            finally
            {
                outline.floatValue = oldOutline;
                face.floatValue = oldFace;
                clothShadowWidth.floatValue = oldClothShadowWidth;
                serialized.ApplyModifiedProperties();
                build.Invoke(null, null);
            }
        }

        [Test]
        public void RebuildHome_RestoresTrialBinding()
        {
            if (!File.Exists(PrefabPath) || Shader.Find(".festivity/PrimoToon") == null)
            {
                Assert.Ignore("the private Honglian trial is not imported in this checkout.");
            }

            var builderType = Type.GetType("PGRDesktop.Editor.PrimoToonTrialBuilder, PGRDesktop.Editor");
            Assert.IsNotNull(builderType);
            builderType.GetMethod("Build", Type.EmptyTypes).Invoke(null, null);
            var contentBuilderType = Type.GetType("PGRDesktop.Editor.ContentBuilder, PGRDesktop.Editor");
            Assert.IsNotNull(contentBuilderType);
            contentBuilderType.GetMethod("BuildAll", Type.EmptyTypes).Invoke(null, null);

            var stage = GameObject.Find("Stage");
            Assert.IsNotNull(stage);
            Assert.IsNotNull(stage.GetComponent<PGRDesktop.Characters.CharacterShaderTrial>(),
                "Rebuilding Home content must not silently delete the optional trial binding.");
        }

        private static List<string> HashBaselineMaterials()
        {
            var hashes = new List<string>();
            foreach (var file in Directory.GetFiles(BaselineFolder, "*.mat"))
            {
                using (var sha = SHA256.Create())
                using (var stream = File.OpenRead(file))
                {
                    hashes.Add(Path.GetFileName(file) + ":" + Convert.ToBase64String(sha.ComputeHash(stream)));
                }
            }

            hashes.Sort(StringComparer.Ordinal);
            Assert.Greater(hashes.Count, 0, "The real lilToon baseline materials must exist for this test.");
            return hashes;
        }
    }
}
