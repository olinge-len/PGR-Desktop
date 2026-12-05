using NUnit.Framework;
using PGRDesktop.Shortcuts;

namespace PGRDesktop.Tests
{
    public class WindowsLauncherCatalogTests
    {
        [TestCase("7-Zip Help", "7-zip.chm")]
        [TestCase("Activate MATLAB R2026a", "MathWorksProductAuthorizer.exe")]
        [TestCase("15 Bands Graphic EQ", "VoicemeeterBUSGEQ15.exe")]
        [TestCase("8x8 Output Matrix", "VoicemeeterBUSMatrix8.exe")]
        [TestCase("卸载剪映专业版", "uninst.exe")]
        [TestCase("Visual Studio Installer", "setup.exe")]
        [TestCase("Python 3.9 Module Docs", "python.exe")]
        public void AutomaticCatalogSkipsAncillaryEntries(string name, string target)
        {
            Assert.IsFalse(WindowsLauncherCatalog.IsAppLauncher(App(name, target)));
        }

        [TestCase("7-Zip File Manager", "7zFM.exe", "", (int)LauncherCategory.Utilities)]
        [TestCase("Visual Studio Code", "Code.exe", "", (int)LauncherCategory.Developer)]
        [TestCase("MATLAB R2026a", "matlab.exe", "", (int)LauncherCategory.Developer)]
        [TestCase("Word", "WINWORD.EXE", "", (int)LauncherCategory.Productivity)]
        [TestCase("Microscope Studio", "studio.exe", "", (int)LauncherCategory.Other)]
        [TestCase("Component Services", "comexp.msc", "Administrative Tools", (int)LauncherCategory.Utilities)]
        [TestCase("Magnify", "magnify.exe", "", (int)LauncherCategory.Accessibility)]
        [TestCase("战双帕弥什", "launcher.exe", "", (int)LauncherCategory.Games)]
        public void KeepsLaunchableEntriesAndCategorizesThem(string name, string executable, string group, int expected)
        {
            var app = App(name, executable, group: group);
            Assert.IsTrue(WindowsLauncherCatalog.IsAppLauncher(app));
            Assert.AreEqual(expected, (int)WindowsLauncherCatalog.Categorize(app.Shortcut, app));
        }

        [Test]
        public void SameLaunchDeduplicatesButDistinctArgumentsAndPinsAreKept()
        {
            var original = App("OneNote", "onenote.exe");
            var duplicate = App("Notes", "ONENOTE.EXE");
            var distinct = App("Sticky Notes", "ONENOTE.EXE", "/memoryWindow start");
            var pinned = App("7-Zip Help", "7-zip.chm");

            var selected = WindowsLauncherCatalog.SelectLaunchers(
                new[] { original, duplicate, distinct, pinned },
                new[] { duplicate.Shortcut.Id, pinned.Shortcut.Id });

            CollectionAssert.AreEquivalent(new[] { duplicate, distinct, pinned }, selected);
        }

        private static StartMenuApp App(string name, string executable, string arguments = "", string group = "")
        {
            return new StartMenuApp(name + ".lnk", "test/" + executable, arguments, group);
        }
    }
}

