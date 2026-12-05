using System.Collections.Generic;
using NUnit.Framework;
using PGRDesktop.Characters;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class CharacterCatalogTests
    {
        private static CharacterCatalog CreateCatalog(params CharacterDefinition[] characters)
        {
            var catalog = ScriptableObject.CreateInstance<CharacterCatalog>();
            catalog.Characters = new List<CharacterDefinition>(characters);
            return catalog;
        }

        private static SkinDefinition Skin(string id)
        {
            var prefab = new GameObject("prefab-" + id);
            return new SkinDefinition(id, id, prefab);
        }

        private static CharacterDefinition Character(string id, string defaultSkin, params SkinDefinition[] skins)
        {
            return new CharacterDefinition(id, id, defaultSkin, "hangar", skins);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var prefab in Object.FindObjectsOfType<GameObject>())
            {
                if (prefab.name.StartsWith("prefab-"))
                {
                    Object.DestroyImmediate(prefab);
                }
            }
        }

        [Test]
        public void ValidCatalog_HasNoErrors()
        {
            var catalog = CreateCatalog(Character("luxiya", "red", Skin("red"), Skin("crimson")));

            Assert.IsEmpty(catalog.Validate());
        }

        [Test]
        public void DuplicateCharacterIds_AreReported()
        {
            var catalog = CreateCatalog(
                Character("luxiya", "red", Skin("red")),
                Character("luxiya", "red", Skin("red")));

            var errors = catalog.Validate();
            Assert.IsTrue(errors.Exists(error => error.Contains("角色 id 重复")));
        }

        [Test]
        public void DuplicateSkinIds_AreReported()
        {
            var catalog = CreateCatalog(Character("luxiya", "red", Skin("red"), Skin("red")));

            var errors = catalog.Validate();
            Assert.IsTrue(errors.Exists(error => error.Contains("皮肤 id 重复")));
        }

        [Test]
        public void UnknownDefaultSkin_IsReported()
        {
            var catalog = CreateCatalog(Character("luxiya", "missing", Skin("red")));

            var errors = catalog.Validate();
            Assert.IsTrue(errors.Exists(error => error.Contains("默认皮肤不存在")));
        }

        [Test]
        public void MissingPrefab_IsReported()
        {
            var catalog = CreateCatalog(Character("luxiya", "red", new SkinDefinition("red", "red", null)));

            var errors = catalog.Validate();
            Assert.IsTrue(errors.Exists(error => error.Contains("皮肤没有 prefab")));
        }

        [Test]
        public void EmptyCatalog_IsValidButHasNoEntries()
        {
            var catalog = CreateCatalog();

            Assert.IsEmpty(catalog.Validate());
            Assert.IsNull(catalog.Get("luxiya"));
        }

        [Test]
        public void ResolveSkin_FallsBackToDefault()
        {
            var definition = Character("luxiya", "red", Skin("red"), Skin("crimson"));

            Assert.AreEqual("red", definition.ResolveSkin("unknown").Id);
            Assert.AreEqual("crimson", definition.ResolveSkin("crimson").Id);
            Assert.AreEqual("red", definition.ResolveSkin(null).Id);
        }
    }
}
