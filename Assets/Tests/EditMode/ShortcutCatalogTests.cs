using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PGRDesktop.Shortcuts;

namespace PGRDesktop.Tests
{
    /// <summary>
    /// Task 3: default entry mapping and catalog behaviour.
    /// </summary>
    public class ShortcutCatalogTests
    {
        private static ShortcutCatalog CreateCatalog()
        {
            return new ShortcutCatalog(DefaultShortcuts.Create());
        }

        [Test]
        public void Defaults_ExposeFiveStableDesktopEntries()
        {
            var catalog = CreateCatalog();

            Assert.AreEqual(5, catalog.Count);
            CollectionAssert.AreEquivalent(
                new[]
                {
                    DefaultShortcuts.Members, DefaultShortcuts.Tasks, DefaultShortcuts.Shop, DefaultShortcuts.Warehouse,
                    DefaultShortcuts.Settings
                },
                catalog.GetAll().Select(entry => entry.Id));
        }

        [Test]
        public void Shop_OpensFileExplorer()
        {
            var shop = CreateCatalog().GetById(DefaultShortcuts.Shop);

            Assert.AreEqual(ShortcutActionType.Application, shop.ActionType);
            StringAssert.EndsWith("explorer.exe", shop.Target);
            Assert.IsTrue(Path.IsPathRooted(shop.Target), "The default explorer target must be an absolute Windows path.");
            Assert.IsTrue(shop.Enabled);
        }

        [Test]
        public void Warehouse_OpensTheUserDocumentsFolder()
        {
            var warehouse = CreateCatalog().GetById(DefaultShortcuts.Warehouse);

            Assert.AreEqual(ShortcutActionType.Folder, warehouse.ActionType);
            Assert.AreEqual(DefaultShortcuts.MyDocumentsPath(), warehouse.Target);
            Assert.IsTrue(Directory.Exists(warehouse.Target), "The documents folder must exist on this machine.");
        }

        [Test]
        public void Members_IsAnInternalCharacterPage()
        {
            var members = CreateCatalog().GetById(DefaultShortcuts.Members);

            Assert.AreEqual(ShortcutActionType.Internal, members.ActionType);
            Assert.AreEqual(InternalPage.Characters.ToString(), members.Target);
        }

        [Test]
        public void Tasks_OpensTaskManager()
        {
            var tasks = CreateCatalog().GetById(DefaultShortcuts.Tasks);

            Assert.AreEqual(ShortcutActionType.Application, tasks.ActionType);
            StringAssert.EndsWith("taskmgr.exe", tasks.Target);
        }

        [Test]
        public void GetById_UnknownId_Throws()
        {
            var catalog = CreateCatalog();

            Assert.Throws<KeyNotFoundException>(() => catalog.GetById("not-a-shortcut"));
            Assert.Throws<KeyNotFoundException>(() => catalog.GetById(null));
            Assert.IsFalse(catalog.Contains("not-a-shortcut"));
        }

        [Test]
        public void GetAll_ReturnsCopies()
        {
            var catalog = CreateCatalog();
            var entries = catalog.GetAll();
            entries[0].Target = "mutated-by-caller";

            Assert.AreNotEqual("mutated-by-caller", catalog.GetById(entries[0].Id).Target,
                "The catalog must not expose its internal instances.");
        }

        [Test]
        public void Upsert_ReplacesOnlyTheMatchingId()
        {
            var catalog = CreateCatalog();
            var before = catalog.Count;

            var replacement = catalog.GetById(DefaultShortcuts.Shop);
            replacement.DisplayName = "文件管理";
            replacement.Target = @"C:\Windows";
            replacement.ActionType = ShortcutActionType.Folder;
            catalog.Upsert(replacement);

            Assert.AreEqual(before, catalog.Count, "Upsert must not add a second entry for the same id.");
            Assert.AreEqual("文件管理", catalog.GetById(DefaultShortcuts.Shop).DisplayName);
            Assert.AreEqual(DefaultShortcuts.Members, catalog.GetAll()[0].Id, "Order must be preserved.");
        }

        [Test]
        public void Upsert_NewId_IsAppendedAndRetrievable()
        {
            var catalog = CreateCatalog();

            catalog.Upsert(new ShortcutDefinition("custom-mail", "邮件", ShortcutActionType.Web, "https://example.com"));

            Assert.AreEqual(6, catalog.Count);
            Assert.AreEqual("邮件", catalog.GetById("custom-mail").DisplayName);
            Assert.AreEqual("custom-mail", catalog.GetAll()[5].Id);
        }

        [Test]
        public void Upsert_RejectsMissingId()
        {
            var catalog = CreateCatalog();

            Assert.Throws<System.ArgumentException>(
                () => catalog.Upsert(new ShortcutDefinition(string.Empty, "x", ShortcutActionType.Web, "https://example.com")));
        }

        [Test]
        public void ResetToDefaults_RestoresTheOriginalMapping()
        {
            var catalog = CreateCatalog();
            catalog.Upsert(new ShortcutDefinition(DefaultShortcuts.Shop, "被改掉的采购", ShortcutActionType.Web, "https://example.com"));
            catalog.Upsert(new ShortcutDefinition("extra", "额外", ShortcutActionType.Web, "https://example.com"));

            catalog.ResetToDefaults();

            Assert.AreEqual(5, catalog.Count);
            Assert.AreEqual("文件资源管理器", catalog.GetById(DefaultShortcuts.Shop).DisplayName);
            StringAssert.EndsWith("explorer.exe", catalog.GetById(DefaultShortcuts.Shop).Target);
            Assert.IsFalse(catalog.Contains("extra"));
        }
    }
}
