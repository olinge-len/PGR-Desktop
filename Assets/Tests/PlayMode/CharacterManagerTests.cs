using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using PGRDesktop.Characters;
using UnityEngine;
using UnityEngine.TestTools;

namespace PGRDesktop.Tests
{
    public class CharacterManagerTests
    {
        private readonly List<Object> cleanup = new List<Object>();

        private GameObject CreatePrefab(string name)
        {
            var prefab = new GameObject(name);
            prefab.AddComponent<Animator>();
            prefab.AddComponent<BoxCollider>();
            cleanup.Add(prefab);
            return prefab;
        }

        private CharacterCatalog CreateCatalog(params CharacterDefinition[] definitions)
        {
            var catalog = ScriptableObject.CreateInstance<CharacterCatalog>();
            catalog.Characters = new List<CharacterDefinition>(definitions);
            cleanup.Add(catalog);
            return catalog;
        }

        private CharacterManager CreateManager(CharacterCatalog catalog)
        {
            var managerObject = new GameObject("CharacterManager");
            var parent = new GameObject("Stage");
            cleanup.Add(managerObject);
            cleanup.Add(parent);
            var manager = managerObject.AddComponent<CharacterManager>();
            manager.Catalog = catalog;
            manager.Parent = parent.transform;
            return manager;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in cleanup)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            cleanup.Clear();
        }

        [UnityTest]
        public IEnumerator ShowCharacter_ReturnsInstanceWithAnimatorAndCollider()
        {
            var prefab = CreatePrefab("luxiya-red");
            var catalog = CreateCatalog(new CharacterDefinition("luxiya", "露西亚", "red", "hangar",
                new[] { new SkinDefinition("red", "红莲", prefab) }));
            var manager = CreateManager(catalog);

            var instance = manager.ShowCharacter("luxiya", "red");
            yield return null;

            Assert.IsNotNull(instance.Root);
            Assert.IsNotNull(instance.Animator);
            Assert.IsNotNull(instance.HitCollider);
            Assert.AreEqual("luxiya", instance.CharacterId);
            Assert.AreEqual("red", instance.SkinId);
            Assert.AreEqual(1, manager.Parent.childCount);
        }

        [UnityTest]
        public IEnumerator ConsecutiveShows_KeepOnlyOneInstance()
        {
            var red = CreatePrefab("luxiya-red");
            var crimson = CreatePrefab("luxiya-crimson");
            var catalog = CreateCatalog(new CharacterDefinition("luxiya", "露西亚", "red", "hangar", new[]
            {
                new SkinDefinition("red", "红莲", red),
                new SkinDefinition("crimson", "鸦羽", crimson)
            }));
            var manager = CreateManager(catalog);

            manager.ShowCharacter("luxiya", "red");
            yield return null;
            var second = manager.ShowCharacter("luxiya", "crimson");
            yield return null;

            Assert.AreEqual("crimson", second.SkinId);
            Assert.AreEqual(1, manager.Parent.childCount, "只允许存在一个角色实例");
            Assert.AreEqual(second.Root, manager.Current.Root);
        }

        [UnityTest]
        public IEnumerator UnknownCharacter_ThrowsAndKeepsCurrentInstance()
        {
            var red = CreatePrefab("luxiya-red");
            var catalog = CreateCatalog(new CharacterDefinition("luxiya", "露西亚", "red", "hangar",
                new[] { new SkinDefinition("red", "红莲", red) }));
            var manager = CreateManager(catalog);
            var first = manager.ShowCharacter("luxiya", "red");
            yield return null;

            Assert.Throws<System.ArgumentException>(() => manager.ShowCharacter("unknown", "red"));
            yield return null;

            Assert.AreEqual(first.Root, manager.Current.Root, "失败后不应清除已有角色");
            Assert.AreEqual(1, manager.Parent.childCount);
        }

        [UnityTest]
        public IEnumerator InvalidCatalog_ThrowsBeforeInstantiating()
        {
            var catalog = CreateCatalog(new CharacterDefinition("luxiya", "露西亚", "missing", "hangar",
                new[] { new SkinDefinition("red", "红莲", CreatePrefab("luxiya-red")) }));
            var manager = CreateManager(catalog);

            Assert.Throws<System.InvalidOperationException>(() => manager.ShowCharacter("luxiya", "red"));
            yield return null;

            Assert.AreEqual(0, manager.Parent.childCount);
            Assert.IsNull(manager.Current);
        }

        [UnityTest]
        public IEnumerator Clear_RemovesCurrentInstance()
        {
            var prefab = CreatePrefab("luxiya-red");
            var catalog = CreateCatalog(new CharacterDefinition("luxiya", "露西亚", "red", "hangar",
                new[] { new SkinDefinition("red", "红莲", prefab) }));
            var manager = CreateManager(catalog);
            manager.ShowCharacter("luxiya", "red");
            yield return null;

            manager.Clear();
            yield return null;

            Assert.IsNull(manager.Current);
            Assert.AreEqual(0, manager.Parent.childCount);
        }
    }
}
