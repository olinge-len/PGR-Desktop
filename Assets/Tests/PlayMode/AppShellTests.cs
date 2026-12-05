using System.Collections;
using NUnit.Framework;
using PGRDesktop.App;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PGRDesktop.Tests
{
    /// <summary>
    /// Task 1 lifecycle smoke tests. These must fail before the Home scene and the
    /// application shell exist, and pass afterwards.
    /// </summary>
    public class AppShellTests
    {
        private sealed class RecordingWindowController : IWindowController
        {
            public int MinimizeCalls;
            public bool? LastFullScreen;

            public void SetFullScreen(bool value)
            {
                LastFullScreen = value;
            }

            public void Minimize()
            {
                MinimizeCalls++;
            }
        }

        [UnityTest]
        public IEnumerator HomeScene_ContainsExactlyOneAppShell()
        {
            yield return LoadHomeScene();

            var shells = Object.FindObjectsOfType<AppShell>();
            Assert.AreEqual(1, shells.Length, "Home scene must contain exactly one AppShell.");
            Assert.AreSame(shells[0], AppShell.Instance, "AppShell.Instance must point at the scene component.");
        }

        [UnityTest]
        public IEnumerator AppShell_SetFullScreen_TogglesState()
        {
            yield return LoadHomeScene();

            var shell = AppShell.Instance;
            Assert.IsNotNull(shell, "AppShell must exist in the Home scene.");

            shell.SetFullScreen(false);
            Assert.IsFalse(shell.IsFullScreen, "Windowed mode must be reflected in IsFullScreen.");

            shell.SetFullScreen(true);
            Assert.IsTrue(shell.IsFullScreen, "Full screen mode must be reflected in IsFullScreen.");
        }

        [UnityTest]
        public IEnumerator AppShell_Minimize_DoesNotThrowOnEditor()
        {
            yield return LoadHomeScene();

            var shell = AppShell.Instance;
            Assert.IsNotNull(shell, "AppShell must exist in the Home scene.");
            Assert.DoesNotThrow(() => shell.Minimize(), "Minimize must be a safe no-op outside Windows players.");
        }

        [UnityTest]
        public IEnumerator AppShell_ForwardsWindowCommandsToController()
        {
            yield return LoadHomeScene();

            var shell = AppShell.Instance;
            var recorder = new RecordingWindowController();
            shell.WindowController = recorder;

            shell.Minimize();
            Assert.AreEqual(1, recorder.MinimizeCalls, "Minimize must be forwarded to the window controller.");

            shell.SetFullScreen(false);
            Assert.IsFalse(recorder.LastFullScreen ?? true, "SetFullScreen(false) must be forwarded.");

            shell.SetFullScreen(true);
            Assert.IsTrue(recorder.LastFullScreen ?? false, "SetFullScreen(true) must be forwarded.");
        }

        [UnityTest]
        public IEnumerator AppShell_ToggleFullScreen_SwitchesBetweenModes()
        {
            yield return LoadHomeScene();

            var shell = AppShell.Instance;
            var recorder = new RecordingWindowController();
            shell.WindowController = recorder;

            shell.SetFullScreen(true);
            shell.ToggleFullScreen();
            Assert.IsFalse(shell.IsFullScreen, "Toggling from full screen must switch to windowed mode.");
            Assert.IsFalse(recorder.LastFullScreen ?? true, "The windowed mode must be forwarded.");

            shell.ToggleFullScreen();
            Assert.IsTrue(shell.IsFullScreen, "Toggling again must return to full screen.");
            Assert.IsTrue(recorder.LastFullScreen ?? false, "Full screen must be forwarded.");
        }

        [UnityTest]
        public IEnumerator SecondAppShellInScene_IsRejected()
        {
            yield return LoadHomeScene();

            var duplicate = new GameObject("Duplicate App");
            duplicate.AddComponent<AppShell>();
            yield return null;

            var shells = Object.FindObjectsOfType<AppShell>();
            Assert.AreEqual(1, shells.Length, "A second AppShell must destroy itself instead of running twice.");
        }

        private static IEnumerator LoadHomeScene()
        {
            var loadOperation = SceneManager.LoadSceneAsync("Home");
            Assert.IsNotNull(loadOperation, "Home scene must be registered in the build settings.");
            yield return loadOperation;
        }
    }
}
