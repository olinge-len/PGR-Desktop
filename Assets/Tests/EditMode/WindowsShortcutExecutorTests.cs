using System.Collections.Generic;
using NUnit.Framework;
using PGRDesktop.Shortcuts;

namespace PGRDesktop.Tests
{
    public class WindowsShortcutExecutorTests
    {
        private sealed class FakeLauncher : IProcessLauncher
        {
            public readonly List<System.Diagnostics.ProcessStartInfo> Started = new List<System.Diagnostics.ProcessStartInfo>();

            public bool Start(System.Diagnostics.ProcessStartInfo startInfo)
            {
                Started.Add(startInfo);
                return true;
            }
        }

        private static WindowsShortcutExecutor Create(FakeLauncher launcher)
        {
            return new WindowsShortcutExecutor(launcher);
        }

        [Test]
        public void Folder_ExistingDirectory_LaunchesWithoutInterpreter()
        {
            var launcher = new FakeLauncher();
            var folder = UnityEngine.Application.dataPath;
            var definition = new ShortcutDefinition("shop", "采购", ShortcutActionType.Folder, folder, "", "", true);

            var result = Create(launcher).Execute(definition);

            Assert.IsTrue(result.Success, result.Message);
            Assert.AreEqual(1, launcher.Started.Count);
            Assert.AreEqual(System.IO.Path.GetFullPath(folder), launcher.Started[0].FileName);
            Assert.AreEqual(string.Empty, launcher.Started[0].Arguments);
        }

        [Test]
        public void Application_ArgumentsArePassedVerbatim()
        {
            var launcher = new FakeLauncher();
            var exe = System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", "PGRDesktop.exe");
            exe = System.IO.Path.GetFullPath(exe);
            System.IO.File.WriteAllText(exe, "stub");
            try
            {
                var definition = new ShortcutDefinition("tasks", "任务", ShortcutActionType.Application,
                    "\"" + exe + "\"", "a & b | c > d", "", true);

                var result = Create(launcher).Execute(definition);

                Assert.IsTrue(result.Success, result.Message);
                Assert.AreEqual(exe, launcher.Started[0].FileName);
                Assert.AreEqual(System.IO.Path.GetDirectoryName(exe), launcher.Started[0].WorkingDirectory);
                Assert.AreEqual("a & b | c > d", launcher.Started[0].Arguments);
                Assert.IsFalse(launcher.Started[0].FileName.Contains("cmd.exe"));
            }
            finally
            {
                System.IO.File.Delete(exe);
            }
        }

        [Test]
        public void Application_InvalidPath_ReturnsFailureWithoutThrowing()
        {
            var launcher = new FakeLauncher();
            var definition = new ShortcutDefinition("app", "应用", ShortcutActionType.Application, "app\".exe");

            var result = Create(launcher).Execute(definition);

            Assert.IsFalse(result.Success);
            Assert.IsEmpty(launcher.Started);
        }

        [Test]
        public void Web_HttpUri_Launches()
        {
            var launcher = new FakeLauncher();
            var definition = new ShortcutDefinition("web", "官网", ShortcutActionType.Web, "https://pgr.kurogame.com/", "", "", true);

            var result = Create(launcher).Execute(definition);

            Assert.IsTrue(result.Success, result.Message);
            Assert.AreEqual("https://pgr.kurogame.com/", launcher.Started[0].FileName);
        }

        [TestCase("ftp://example.com/file")]
        [TestCase("file:///C:/Windows")]
        [TestCase("not a uri")]
        public void Web_InvalidScheme_FailsWithoutLaunching(string target)
        {
            var launcher = new FakeLauncher();
            var definition = new ShortcutDefinition("web", "官网", ShortcutActionType.Web, target, "", "", true);

            var result = Create(launcher).Execute(definition);

            Assert.IsFalse(result.Success);
            Assert.AreEqual(0, launcher.Started.Count);
        }

        [Test]
        public void EmptyTarget_FailsWithoutLaunching()
        {
            var launcher = new FakeLauncher();
            var definition = new ShortcutDefinition("battle", "战斗", ShortcutActionType.Application, "", "", "", true);

            var result = Create(launcher).Execute(definition);

            Assert.IsFalse(result.Success);
            Assert.AreEqual(0, launcher.Started.Count);
        }

        [Test]
        public void DisabledEntry_FailsWithoutLaunching()
        {
            var launcher = new FakeLauncher();
            var definition = new ShortcutDefinition("research", "研发", ShortcutActionType.Folder, UnityEngine.Application.dataPath, "", "", false);

            var result = Create(launcher).Execute(definition);

            Assert.IsFalse(result.Success);
            Assert.AreEqual(0, launcher.Started.Count);
        }

        [Test]
        public void MissingLocalPath_FailsWithoutLaunching()
        {
            var launcher = new FakeLauncher();
            var definition = new ShortcutDefinition("shop", "采购", ShortcutActionType.Folder, "C:\\definitely-missing-pgr-folder", "", "", true);

            var result = Create(launcher).Execute(definition);

            Assert.IsFalse(result.Success);
            Assert.AreEqual(0, launcher.Started.Count);
            Assert.IsFalse(result.Message.Contains("C:\\definitely-missing-pgr-folder"), "失败信息不应包含完整路径");
        }

        [Test]
        public void InternalAction_IsHandledByTheShell()
        {
            var launcher = new FakeLauncher();
            var definition = new ShortcutDefinition("members", "成员", ShortcutActionType.Internal, "Characters", "", "", true);

            var result = Create(launcher).Execute(definition);

            Assert.IsFalse(result.Success);
            Assert.AreEqual(0, launcher.Started.Count);
        }
    }
}
