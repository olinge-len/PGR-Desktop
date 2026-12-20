using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PGRDesktop.Settings;
using PGRDesktop.Shortcuts;

namespace PGRDesktop.Tests
{
    /// <summary>
    /// Task 4: versioned settings, atomic persistence, corrupt recovery and clamping.
    /// </summary>
    public class SettingsStoreTests
    {
        private string directory;
        private string filePath;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "pgrdesktop-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            filePath = Path.Combine(directory, "settings.json");
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, recursive: true);
                }
            }
            catch (IOException)
            {
                // Temp cleanup is best effort.
            }
        }

        [Test]
        public void Load_MissingFile_ReturnsCurrentDefaults()
        {
            var store = new SettingsStore(filePath);

            var settings = store.Load();

            Assert.AreEqual(UserSettings.CurrentVersion, settings.Version);
            Assert.AreEqual(5, settings.Shortcuts.Length);
            Assert.IsTrue(settings.FullScreen);
            Assert.AreEqual(1920, settings.Width);
            Assert.AreEqual(1080, settings.Height);
            Assert.AreEqual(1f, settings.AudioVolume);
            Assert.IsFalse(File.Exists(filePath), "Loading must not create a file.");
        }

        [Test]
        public void FramePacing_MigratesLegacySettingsAndRememberedLimitSurvivesReload()
        {
            File.WriteAllText(filePath, "{\"Version\":3,\"AudioVolume\":0.6}");
            var store = new SettingsStore(filePath);
            var settings = store.Load();
            Assert.IsTrue(settings.VerticalSync);
            Assert.AreEqual(60, settings.FrameRateLimit);

            settings.VerticalSync = false;
            settings.FrameRateLimit = 144;
            store.Save(settings);
            settings = store.Load();
            Assert.IsFalse(settings.VerticalSync);
            Assert.AreEqual(144, settings.FrameRateLimit);
            Assert.AreEqual(0.6f, settings.AudioVolume, 0.0001f);

            settings.FrameRateLimit = 1000;
            store.Save(settings);
            Assert.AreEqual(60, store.Load().FrameRateLimit);
        }

        [Test]
        public void DesktopFilter_OlderSettingsAreNeutralAndSavedValuesAreClamped()
        {
            File.WriteAllText(filePath, "{\"Version\":3,\"AudioVolume\":0.6}");
            var store = new SettingsStore(filePath);
            var settings = store.Load();
            Assert.IsTrue(settings.DesktopFilter.IsNeutral);

            settings.DesktopFilter = new DesktopFilterSettings { Exposure = 1.32f, Gamma = -0.2f, BlackPoint = 0.8f, Tint = float.NaN };
            store.Save(settings);
            settings = store.Load();
            Assert.AreEqual(1.32f, settings.DesktopFilter.Exposure, 0.0001f);
            Assert.AreEqual(-0.2f, settings.DesktopFilter.Gamma, 0.0001f);
            Assert.AreEqual(0.15f, settings.DesktopFilter.BlackPoint);
            Assert.AreEqual(0f, settings.DesktopFilter.Tint);
            Assert.AreEqual(0.6f, settings.AudioVolume, 0.0001f);
        }

        [Test]
        public void Load_LegacyDefaultsRenamesStockEntriesAndKeepsCustomEntries()
        {
            var legacy = UserSettings.CreateDefault();
            legacy.Version = 1;
            var explorer = legacy.Shortcuts.First(entry => entry.Id == DefaultShortcuts.Shop);
            explorer.DisplayName = "采购";
            explorer.Target = @"D:\Windows\explorer.exe";
            var tasks = legacy.Shortcuts.First(entry => entry.Id == DefaultShortcuts.Tasks);
            tasks.DisplayName = "任务";
            tasks.Target = @"C:\Tools\Different.exe";
            var documents = legacy.Shortcuts.First(entry => entry.Id == DefaultShortcuts.Warehouse);
            documents.DisplayName = "项目文档";
            File.WriteAllText(filePath, UnityEngine.JsonUtility.ToJson(legacy));

            var loaded = new SettingsStore(filePath).Load();
            Assert.AreEqual(UserSettings.CurrentVersion, loaded.Version);
            Assert.AreEqual("文件资源管理器", loaded.Shortcuts.First(entry => entry.Id == explorer.Id).DisplayName);
            Assert.AreEqual(explorer.Target, loaded.Shortcuts.First(entry => entry.Id == explorer.Id).Target);
            Assert.AreEqual("任务", loaded.Shortcuts.First(entry => entry.Id == tasks.Id).DisplayName);
            Assert.AreEqual(tasks.Target, loaded.Shortcuts.First(entry => entry.Id == tasks.Id).Target);
            Assert.AreEqual("项目文档", loaded.Shortcuts.First(entry => entry.Id == documents.Id).DisplayName);
        }

        [Test]
        public void Load_ObsoleteSlotsDiscardsEmptyEntriesAndKeepsConfiguredTargets()
        {
            var legacy = UserSettings.CreateDefault();
            legacy.Version = 2;
            legacy.Shortcuts = legacy.Shortcuts.Concat(new[]
            {
                new ShortcutDefinition("battle", "自定义快捷方式 1", ShortcutActionType.Application),
                new ShortcutDefinition("dorm", "宿舍", ShortcutActionType.Application, @"C:\Tools\Notes.exe", "--notes")
            }).ToArray();
            File.WriteAllText(filePath, UnityEngine.JsonUtility.ToJson(legacy));

            var store = new SettingsStore(filePath);
            var loaded = store.Load();
            Assert.AreEqual(UserSettings.CurrentVersion, loaded.Version);
            Assert.IsFalse(loaded.Shortcuts.Any(entry => entry.Id == "battle"));
            var configured = loaded.Shortcuts.Single(entry => entry.Id == "dorm");
            Assert.AreEqual("自定义快捷方式", configured.DisplayName);
            Assert.AreEqual(@"C:\Tools\Notes.exe", configured.Target);
            Assert.AreEqual("--notes", configured.Arguments);

            store.Save(loaded);
            Assert.IsFalse(store.Load().Shortcuts.Any(entry => entry.Id == "battle"));
        }

        [Test]
        public void SaveThenLoad_RoundTripsEveryField()
        {
            var store = new SettingsStore(filePath);
            var settings = UserSettings.CreateDefault();
            settings.SelectedCharacterId = "r3luxiyamd010011";
            settings.SelectedSkinId = "default";
            settings.SelectedSceneId = "uimain3d";
            settings.AudioVolume = 0.35f;
            settings.Muted = true;
            settings.InteractionEnabled = false;
            settings.FullScreen = false;
            settings.Width = 1600;
            settings.Height = 900;

            var shortcuts = settings.Shortcuts.ToList();
            var shop = shortcuts.First(entry => entry.Id == DefaultShortcuts.Shop);
            shop.DisplayName = "文件管理";
            shop.ActionType = ShortcutActionType.Folder;
            shop.Target = @"C:\Windows";
            shop.Enabled = false;
            settings.Shortcuts = shortcuts.ToArray();

            store.Save(settings);
            var loaded = new SettingsStore(filePath).Load();

            Assert.AreEqual("r3luxiyamd010011", loaded.SelectedCharacterId);
            Assert.AreEqual("default", loaded.SelectedSkinId);
            Assert.AreEqual("uimain3d", loaded.SelectedSceneId);
            Assert.AreEqual(0.35f, loaded.AudioVolume, 0.0001f);
            Assert.IsTrue(loaded.Muted);
            Assert.IsFalse(loaded.InteractionEnabled);
            Assert.IsFalse(loaded.FullScreen);
            Assert.AreEqual(1600, loaded.Width);
            Assert.AreEqual(900, loaded.Height);
            var loadedShop = loaded.Shortcuts.First(entry => entry.Id == DefaultShortcuts.Shop);
            Assert.AreEqual("文件管理", loadedShop.DisplayName);
            Assert.AreEqual(ShortcutActionType.Folder, loadedShop.ActionType);
            Assert.AreEqual(@"C:\Windows", loadedShop.Target);
            Assert.IsFalse(loadedShop.Enabled);
        }

        [Test]
        public void Load_CorruptJson_MovesFileAsideAndReturnsDefaults()
        {
            File.WriteAllText(filePath, "{ this is not json ");
            var store = new SettingsStore(filePath);

            var settings = store.Load();

            Assert.AreEqual(SettingsLoadIssue.RecoveredFromCorruption, store.LastLoadIssue);
            Assert.AreEqual(UserSettings.CurrentVersion, settings.Version);
            Assert.IsFalse(File.Exists(filePath), "The corrupt file must be moved aside.");
            Assert.IsTrue(File.Exists(filePath + SettingsStore.CorruptSuffix), "A .corrupt copy must be kept for diagnosis.");
        }

        [Test]
        public void Load_NewerVersion_IsNotOverwrittenAndBlocksSave()
        {
            var original = "{\"Version\":99,\"AudioVolume\":0.5}";
            File.WriteAllText(filePath, original);
            var store = new SettingsStore(filePath);

            var settings = store.Load();

            Assert.AreEqual(SettingsLoadIssue.UnsupportedNewerVersion, store.LastLoadIssue);
            Assert.IsTrue(store.HasUnsupportedVersion);
            Assert.AreEqual(UserSettings.CurrentVersion, settings.Version, "Defaults are returned instead of the newer data.");
            Assert.AreEqual(original, File.ReadAllText(filePath), "The newer settings file must stay untouched.");
            Assert.Throws<InvalidOperationException>(() => store.Save(settings));
            Assert.AreEqual(original, File.ReadAllText(filePath));
        }

        [Test]
        public void Volume_IsClampedOnSaveAndLoad()
        {
            var store = new SettingsStore(filePath);
            var settings = UserSettings.CreateDefault();
            settings.AudioVolume = 3.5f;

            store.Save(settings);

            Assert.AreEqual(1f, new SettingsStore(filePath).Load().AudioVolume, 0.0001f);

            settings.AudioVolume = -2f;
            store.Save(settings);

            Assert.AreEqual(0f, new SettingsStore(filePath).Load().AudioVolume, 0.0001f);
        }

        [Test]
        public void Save_ReplacesContentAndKeepsPreviousAsBackup()
        {
            var store = new SettingsStore(filePath);
            var first = UserSettings.CreateDefault();
            first.AudioVolume = 0.25f;
            store.Save(first);

            var second = UserSettings.CreateDefault();
            second.AudioVolume = 0.75f;
            store.Save(second);

            var current = new SettingsStore(filePath).Load();
            var backup = new SettingsStore(store.BackupPath).Load();

            Assert.AreEqual(0.75f, current.AudioVolume, 0.0001f);
            Assert.AreEqual(0.25f, backup.AudioVolume, 0.0001f);
            Assert.IsFalse(File.Exists(filePath + SettingsStore.TempSuffix), "No temp file may be left behind.");
        }

        [Test]
        public void Save_WhenFileIsLocked_KeepsTheExistingFileIntact()
        {
            var store = new SettingsStore(filePath);
            var settings = UserSettings.CreateDefault();
            settings.AudioVolume = 0.4f;
            store.Save(settings);
            var before = File.ReadAllText(filePath);

            using (new FileStream(filePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                settings.AudioVolume = 0.9f;
                Assert.Catch<IOException>(() => store.Save(settings));
            }

            Assert.AreEqual(before, File.ReadAllText(filePath), "A failed save must not truncate the valid file.");
            Assert.IsFalse(File.Exists(filePath + SettingsStore.TempSuffix), "The temp file must be cleaned up on failure.");
            var reloaded = new SettingsStore(filePath).Load();
            Assert.AreEqual(0.4f, reloaded.AudioVolume, 0.0001f);
        }

        [Test]
        public void Save_CreatesMissingDirectory()
        {
            var nestedDirectory = Path.Combine(directory, "nested", "deeper");
            var store = new SettingsStore(Path.Combine(nestedDirectory, "settings.json"));

            store.Save(UserSettings.CreateDefault());

            Assert.IsTrue(File.Exists(store.FilePath));
        }

        [Test]
        public void Load_ClampsInvalidWindowSizeAndFillsMissingShortcuts()
        {
            File.WriteAllText(filePath, "{\"Version\":1,\"Width\":10,\"Height\":99999,\"Shortcuts\":null}");
            var store = new SettingsStore(filePath);

            var settings = store.Load();

            Assert.AreEqual(UserSettings.MinWindowWidth, settings.Width);
            Assert.AreEqual(UserSettings.MaxWindowHeight, settings.Height);
            Assert.AreEqual(5, settings.Shortcuts.Length, "Missing shortcuts fall back to the defaults.");
        }

        [Test]
        public void Save_RejectsNullSettings()
        {
            var store = new SettingsStore(filePath);

            Assert.Throws<ArgumentNullException>(() => store.Save(null));
        }

        [Test]
        public void Constructor_RejectsEmptyPath()
        {
            Assert.Throws<ArgumentException>(() => new SettingsStore(string.Empty));
        }
    }
}
