using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PGRDesktop.Characters;
using PGRDesktop.Home;
using PGRDesktop.Settings;
using UnityEngine;
using UnityEngine.TestTools;

namespace PGRDesktop.Tests
{
    public class CharacterSelectionTests
    {
        private readonly List<Object> cleanup = new List<Object>();
        private string directory;

        private CharacterCatalog catalog;
        private CharacterManager manager;
        private CharacterSelectionController selection;

        private GameObject CreatePrefab(string name)
        {
            var prefab = new GameObject(name);
            prefab.AddComponent<Animator>();
            prefab.AddComponent<CharacterInteractionDriver>();
            cleanup.Add(prefab);
            return prefab;
        }

        private CharacterCatalog CreateCatalog()
        {
            catalog = ScriptableObject.CreateInstance<CharacterCatalog>();
            catalog.Characters = new List<CharacterDefinition>
            {
                new CharacterDefinition("luciya", "露西亚", "red", "hangar", new[]
                {
                    new SkinDefinition("red", "红莲", CreatePrefab("red")),
                    new SkinDefinition("crimson", "鸦羽", CreatePrefab("crimson"))
                }),
                new CharacterDefinition("other", "其他", "base", "hangar", new[]
                {
                    new SkinDefinition("base", "默认", CreatePrefab("other-base")),
                    new SkinDefinition("crimson", "其他涂装", CreatePrefab("other-crimson"))
                })
            };
            cleanup.Add(catalog);
            return catalog;
        }

        private SettingsStore Store()
        {
            return new SettingsStore(Path.Combine(directory, "settings.json"));
        }

        private IEnumerator Setup(UserSettings initial = null, System.Func<string, string, string, bool> ownsSkin = null)
        {
            directory = Path.Combine(Path.GetTempPath(), "pgr-selection-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            if (initial != null)
            {
                Store().Save(initial);
            }

            CreateCatalog();
            var managerObject = new GameObject("Manager");
            var parent = new GameObject("StageRoot");
            cleanup.Add(managerObject);
            cleanup.Add(parent);
            manager = managerObject.AddComponent<CharacterManager>();
            manager.Catalog = catalog;
            manager.Parent = parent.transform;
            selection = managerObject.AddComponent<CharacterSelectionController>();
            selection.Initialize(catalog, manager, Store, ownsSkin: ownsSkin);
            yield return null;
        }

        private UserSettings LoadStored()
        {
            return Store().Load();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var item in cleanup)
            {
                if (item != null)
                {
                    Object.DestroyImmediate(item);
                }
            }

            cleanup.Clear();
            if (directory != null && Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Initialize_AppliesSavedSelection()
        {
            var stored = UserSettings.CreateDefault();
            stored.SelectedCharacterId = "luciya";
            stored.SelectedSkinId = "crimson";
            yield return Setup(stored);

            Assert.AreEqual("luciya", selection.CurrentCharacterId);
            Assert.AreEqual("crimson", selection.CurrentSkinId);
            Assert.AreEqual("crimson", manager.Current.SkinId);
        }

        [UnityTest]
        public IEnumerator SelectSkin_UpdatesInstanceAndPersists()
        {
            yield return Setup();
            Assert.AreEqual("red", selection.CurrentSkinId, "默认应使用默认皮肤");

            var changed = selection.SelectSkin("crimson");
            yield return null;

            Assert.IsTrue(changed);
            Assert.AreEqual("crimson", selection.CurrentSkinId);
            Assert.AreEqual("crimson", manager.Current.SkinId);
            Assert.AreEqual("crimson", LoadStored().SelectedSkinId);
        }

        [UnityTest]
        public IEnumerator SelectCharacter_FallsBackToItsDefaultSkin()
        {
            yield return Setup();
            selection.SelectSkin("crimson");
            yield return null;

            var changed = selection.SelectCharacter("other");
            yield return null;

            Assert.IsTrue(changed);
            Assert.AreEqual("other", selection.CurrentCharacterId);
            Assert.AreEqual("base", selection.CurrentSkinId);
            Assert.AreEqual(1, manager.Parent.childCount, "切换角色后只应存在一个实例");
        }

        [UnityTest]
        public IEnumerator ManualSwitch_RecallsOutfitsIndependentlyAcrossReload()
        {
            var stored = UserSettings.CreateDefault();
            stored.SelectedCharacterId = "luciya";
            stored.SelectedSkinId = "crimson";
            yield return Setup(stored);

            Assert.IsTrue(selection.SelectCharacter("other"));
            Assert.AreEqual("base", selection.CurrentSkinId, "A matching skin ID must not be borrowed from the previous character.");
            Assert.IsTrue(selection.SelectSkin("crimson"));
            Assert.IsTrue(selection.SelectCharacter("luciya"));
            Assert.AreEqual("crimson", selection.CurrentSkinId, "Keep the last outfit from a legacy settings file.");
            Assert.IsTrue(selection.SelectSkin("red"));
            selection.Initialize(catalog, manager, Store);
            Assert.IsTrue(selection.SelectCharacter("other"));
            Assert.AreEqual("crimson", selection.CurrentSkinId);
            Assert.IsTrue(selection.SelectCharacter("luciya"));
            Assert.AreEqual("red", selection.CurrentSkinId);
        }

        [UnityTest]
        public IEnumerator ManualSwitch_UnavailableOutfitFallsBackWithoutForgettingIt()
        {
            var stored = UserSettings.CreateDefault();
            stored.RememberSkin("luciya", "crimson");
            stored.SelectedCharacterId = "other";
            var unlocked = false;
            yield return Setup(stored, (character, skin, defaultSkin) => skin == defaultSkin || unlocked);

            Assert.IsTrue(selection.SelectCharacter("luciya"));
            Assert.AreEqual("red", selection.CurrentSkinId);
            Assert.AreEqual("crimson", LoadStored().RememberedSkin("luciya"));
            Assert.IsTrue(selection.SelectCharacter("other"));
            unlocked = true;
            Assert.IsTrue(selection.RotateAssistant());
            Assert.AreEqual("crimson", selection.CurrentSkinId);
            Assert.AreEqual("other", LoadStored().SelectedCharacterId, "Assistant rotation must remain transient.");
        }

        [UnityTest]
        public IEnumerator RapidSwitch_EndsWithLastChoice()
        {
            yield return Setup();

            selection.SelectCharacter("other");
            selection.SelectCharacter("luciya");
            selection.SelectSkin("crimson");
            yield return null;

            Assert.AreEqual("luciya", selection.CurrentCharacterId);
            Assert.AreEqual("crimson", selection.CurrentSkinId);
            Assert.AreEqual(1, manager.Parent.childCount);
            Assert.AreEqual("crimson", manager.Current.SkinId);
        }

        [UnityTest]
        public IEnumerator InvalidSkin_KeepsCurrentAndReportsError()
        {
            yield return Setup();
            var before = manager.Current;

            var changed = selection.SelectSkin("missing-skin");
            yield return null;

            Assert.IsFalse(changed);
            Assert.AreEqual(before.Root, manager.Current.Root, "无效皮肤不应替换当前角色");
            Assert.IsNotEmpty(selection.LastError);
            Assert.AreEqual("red", selection.CurrentSkinId);
        }

        [UnityTest]
        public IEnumerator SelectForCapture_ChangesInstanceWithoutPersisting()
        {
            var stored = UserSettings.CreateDefault();
            stored.SelectedCharacterId = "other";
            stored.SelectedSkinId = "base";
            yield return Setup(stored);
            var method = typeof(CharacterSelectionController).GetMethod("SelectForCapture");
            Assert.IsNotNull(method, "Capture selection must have a non-persisting entry point.");

            var changed = (bool)method.Invoke(selection, new object[] { "luciya", "crimson" });
            yield return null;

            Assert.IsTrue(changed);
            Assert.AreEqual("luciya", selection.CurrentCharacterId);
            Assert.AreEqual("crimson", selection.CurrentSkinId);
            Assert.AreEqual("crimson", manager.Current.SkinId);
            Assert.AreEqual("other", LoadStored().SelectedCharacterId, "Capture must not overwrite the user's character setting.");
            Assert.AreEqual("base", LoadStored().SelectedSkinId, "Capture must not overwrite the user's skin setting.");
        }

        [UnityTest]
        public IEnumerator Reload_RestoresPersistedSelection()
        {
            yield return Setup();
            selection.SelectSkin("crimson");
            yield return null;

            var managerObject = new GameObject("Manager2");
            var parent = new GameObject("StageRoot2");
            cleanup.Add(managerObject);
            cleanup.Add(parent);
            var reloaded = managerObject.AddComponent<CharacterManager>();
            reloaded.Catalog = catalog;
            reloaded.Parent = parent.transform;
            var reloadedSelection = managerObject.AddComponent<CharacterSelectionController>();
            reloadedSelection.Initialize(catalog, reloaded, Store);
            yield return null;

            Assert.AreEqual("crimson", reloadedSelection.CurrentSkinId);
            Assert.AreEqual("crimson", reloaded.Current.SkinId);
        }
    }
}
