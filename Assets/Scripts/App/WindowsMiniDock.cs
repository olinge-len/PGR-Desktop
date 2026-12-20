using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PGRDesktop.App
{
    /// <summary>Hosts MiniDock's native companion and forwards requests to its own Win32 settings window.</summary>
    internal sealed class WindowsMiniDock : IDisposable
    {
        private const uint OpenSettingsMessage = 0x8350;
        private const uint QuitMessage = 0x8351;
        private const int Restore = 9;
        private const string DockWindowClass = "MiniDockWnd";
        private const string DesktopWindowClass = "UnityWndClass";

        private readonly Action<string> reportError;
        private readonly uint hostProcess = GetCurrentProcessId();

        private Process dock;
        private bool enabled;
        private bool stopping;
        private bool pendingSettings;
        private bool started;
        private float startDeadline;

        public WindowsMiniDock(Action<string> reportError)
        {
            this.reportError = reportError;
        }

        private static string Executable => Path.Combine(Application.dataPath, "MiniDock", "MiniDock.exe");
        private static string Profile => Path.Combine(Application.persistentDataPath, "MiniDock");
        public static bool IsInstalled => File.Exists(Executable);

        public void SetEnabled(bool value)
        {
            if (enabled == value)
            {
                return;
            }
            enabled = value;
            pendingSettings = false;
            if (enabled && dock == null)
            {
                Start();
            }
            else if (!enabled)
            {
                stopping = dock != null;
                RequestStop();
            }
        }

        public void OpenSettings()
        {
            if (!enabled)
            {
                return;
            }
            pendingSettings = true;
            if (dock == null)
            {
                Start();
            }
            Update();
        }

        private void Start()
        {
            try
            {
                var executable = Executable;
                if (!File.Exists(executable))
                {
                    throw new FileNotFoundException("MiniDock distribution is missing.", executable);
                }
                var profile = Directory.CreateDirectory(Profile).FullName;
                dock = Process.Start(new ProcessStartInfo(executable, $"--pgr {hostProcess} \"{profile}\"")
                {
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetDirectoryName(executable)
                });
                started = false;
                startDeadline = Time.unscaledTime + 8f;
            }
            catch (Exception exception)
            {
                pendingSettings = false;
                reportError("MiniDock 启动失败，请检查安装文件");
                UnityEngine.Debug.LogWarning("[PGRDesktop] MiniDock startup failed: " + exception.Message);
            }
        }

        public void Update()
        {
            if (dock == null)
            {
                return;
            }
            if (dock.HasExited)
            {
                var exitCode = dock.ExitCode;
                dock.Dispose();
                dock = null;
                if (stopping && enabled)
                {
                    stopping = false;
                    Start();
                }
                else if (enabled && (!started || exitCode != 0))
                {
                    pendingSettings = false;
                    reportError("MiniDock 启动失败，可在设置中重试");
                    UnityEngine.Debug.LogWarning("[PGRDesktop] MiniDock exited with code " + exitCode);
                }
                started = false;
                stopping = false;
                return;
            }
            if (stopping)
            {
                RequestStop();
                return;
            }
            if (started && !pendingSettings)
            {
                return;
            }
            var processId = (uint)dock.Id;
            var window = FindWindow(processId, DockWindowClass);
            if (window != IntPtr.Zero)
            {
                started = true;
                if (pendingSettings)
                {
                    AllowSetForegroundWindow(processId);
                    pendingSettings = !PostMessage(window, OpenSettingsMessage, new UIntPtr(hostProcess), IntPtr.Zero);
                }
            }
            else if (Time.unscaledTime >= startDeadline && !started)
            {
                reportError("MiniDock 窗口尚未就绪，可在设置中重试");
                pendingSettings = false;
                startDeadline = float.PositiveInfinity;
            }
        }

        private void RequestStop()
        {
            if (dock == null || dock.HasExited)
            {
                return;
            }
            var window = FindWindow((uint)dock.Id, DockWindowClass);
            if (window != IntPtr.Zero)
            {
                PostMessage(window, QuitMessage, new UIntPtr(hostProcess), IntPtr.Zero);
            }
        }

        public void Dispose()
        {
            RequestStop();
            dock?.Dispose();
            dock = null;
        }

        internal static void ActivateDesktopWindow()
        {
            var window = FindWindow(GetCurrentProcessId(), DesktopWindowClass);
            if (window != IntPtr.Zero)
            {
                if (IsIconic(window))
                {
                    ShowWindowAsync(window, Restore);
                }
                SetForegroundWindow(window);
            }
        }

        private static IntPtr FindWindow(uint processId, string windowClass)
        {
            var window = IntPtr.Zero;
            do
            {
                window = FindWindowEx(IntPtr.Zero, window, windowClass, null);
                if (window == IntPtr.Zero)
                {
                    return IntPtr.Zero;
                }
                GetWindowThreadProcessId(window, out var owner);
                if (owner == processId)
                {
                    return window;
                }
            } while (true);
        }

        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string windowClass, string title);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int command);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(uint process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessage(IntPtr window, uint message, UIntPtr parameter, IntPtr data);
    }
}
