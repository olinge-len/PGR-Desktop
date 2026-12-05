using System;
using System.IO;
using NUnit.Framework;
using PGRDesktop.Settings;
using PGRDesktop.Shortcuts;
using UnityEngine;

namespace PGRDesktop.Tests
{
    public class SettingsTransferTests
    {
        private string directory;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "pgr-transfer-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }

        private string PathFor(string name)
        {
            return Path.Combine(directory, name);
        }

        [Test]
        public void ExportThenImport_RoundTripsShortcuts()
        {
            var settings = UserSettings.CreateDefault();
            settings.Shortcuts[0].Target = @"C:\Windows\System32\notepad.exe";
            settings.SelectedSceneId = "holiday";
            var path = PathFor("settings.json");

            SettingsTransfer.Export(settings, path);
            var imported = SettingsTransfer.Import(path);

            Assert.AreEqual(settings.Shortcuts[0].Target, imported.Shortcuts[0].Target);
            Assert.AreEqual("holiday", imported.SelectedSceneId);
            Assert.AreEqual(settings.Shortcuts.Length, imported.Shortcuts.Length);
        }

        [Test]
        public void Export_CreatesMissingDirectory()
        {
            var path = Path.Combine(directory, "nested", "settings.json");

            SettingsTransfer.Export(UserSettings.CreateDefault(), path);

            Assert.IsTrue(File.Exists(path));
        }

        [Test]
        public void Import_MissingFile_Throws()
        {
            Assert.Throws<InvalidDataException>(() => SettingsTransfer.Import(PathFor("missing.json")));
        }

        [Test]
        public void Import_BrokenJson_Throws()
        {
            var path = PathFor("broken.json");
            File.WriteAllText(path, "{ not json");

            Assert.Throws<InvalidDataException>(() => SettingsTransfer.Import(path));
        }

        [Test]
        public void Import_NewerVersion_Throws()
        {
            var settings = UserSettings.CreateDefault();
            settings.Version = UserSettings.CurrentVersion + 1;
            var path = PathFor("newer.json");
            File.WriteAllText(path, JsonUtility.ToJson(settings));

            var exception = Assert.Throws<InvalidDataException>(() => SettingsTransfer.Import(path));
            StringAssert.Contains("版本", exception.Message);
        }

        [Test]
        public void Import_DuplicateIds_Throws()
        {
            var settings = UserSettings.CreateDefault();
            settings.Shortcuts = new[] { settings.Shortcuts[0], settings.Shortcuts[0] };
            var path = PathFor("duplicate.json");
            File.WriteAllText(path, JsonUtility.ToJson(settings));

            Assert.Throws<InvalidDataException>(() => SettingsTransfer.Import(path));
        }

        [Test]
        public void Import_InvalidWebTarget_Throws()
        {
            var settings = UserSettings.CreateDefault();
            settings.Shortcuts[0].ActionType = ShortcutActionType.Web;
            settings.Shortcuts[0].Target = "ftp://example.com";
            var path = PathFor("web.json");
            File.WriteAllText(path, JsonUtility.ToJson(settings));

            Assert.Throws<InvalidDataException>(() => SettingsTransfer.Import(path));
        }

        [Test]
        public void Import_DoesNotTouchExistingSettingsFile()
        {
            var existing = PathFor("existing.json");
            SettingsTransfer.Export(UserSettings.CreateDefault(), existing);
            var before = File.ReadAllText(existing);

            var broken = PathFor("broken.json");
            File.WriteAllText(broken, "{ nope");

            Assert.Throws<InvalidDataException>(() => SettingsTransfer.Import(broken));
            Assert.AreEqual(before, File.ReadAllText(existing));
        }
    }
}
