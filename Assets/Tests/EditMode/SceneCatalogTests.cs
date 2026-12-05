using System.Collections.Generic;
using NUnit.Framework;
using PGRDesktop.Scenes;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class SceneCatalogTests
    {
        private static SceneCatalog Create(params SceneDefinition[] scenes)
        {
            var catalog = ScriptableObject.CreateInstance<SceneCatalog>();
            catalog.Scenes = new List<SceneDefinition>(scenes);
            return catalog;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var catalog in Object.FindObjectsOfType<SceneCatalog>())
            {
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void ValidCatalog_HasNoErrors()
        {
            var catalog = Create(
                new SceneDefinition("hangar", "机库", "Hangar"),
                new SceneDefinition("holiday", "黄金假日", "Holiday"),
                new SceneDefinition("flowercreek", "花溪憩乡", "FlowerCreek"));

            Assert.IsEmpty(catalog.Validate());
        }

        [Test]
        public void DuplicateIds_AreReported()
        {
            var catalog = Create(
                new SceneDefinition("hangar", "机库", "Hangar"),
                new SceneDefinition("hangar", "机库2", "Hangar2"));

            Assert.IsTrue(catalog.Validate().Exists(error => error.Contains("场景 id 重复")));
        }

        [Test]
        public void DuplicateSceneNames_AreReported()
        {
            var catalog = Create(
                new SceneDefinition("a", "A", "Same"),
                new SceneDefinition("b", "B", "Same"));

            Assert.IsTrue(catalog.Validate().Exists(error => error.Contains("SceneName 重复")));
        }

        [Test]
        public void EmptySceneName_IsReported()
        {
            var catalog = Create(new SceneDefinition("a", "A", string.Empty));

            Assert.IsTrue(catalog.Validate().Exists(error => error.Contains("缺少 SceneName")));
        }

        [Test]
        public void MissingId_IsReported()
        {
            var catalog = Create(new SceneDefinition(string.Empty, "A", "Hangar"));

            Assert.IsTrue(catalog.Validate().Exists(error => error.Contains("缺少 id")));
        }

        [Test]
        public void Get_ReturnsKnownScene()
        {
            var catalog = Create(new SceneDefinition("hangar", "机库", "Hangar"));

            Assert.AreEqual("Hangar", catalog.Get("hangar").SceneName);
            Assert.IsNull(catalog.Get("missing"));
        }
    }
}
