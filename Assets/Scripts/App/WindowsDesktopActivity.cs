using System;
using System.Runtime.InteropServices;
using System.Text;
using PGRDesktop.Characters;

namespace PGRDesktop.App
{
    internal sealed class WindowsDesktopActivity
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private readonly uint ownProcessId = GetCurrentProcessId();
        private readonly StringBuilder windowClass = new StringBuilder(80);
        private IntPtr foreground;
        private IntPtr externalWindow;
        private uint externalProcess;
        private double nextPoll;
        private double sampledAt;
        private double sampledIdle;
        private bool lobbyFocused;
        private bool externalAppFocused;
        private bool externalCandidate;

        public DesktopActivity Read(double now)
        {
            var appClosed = false;
            if (now >= nextPoll)
            {
                nextPoll = now + 0.25;
                sampledAt = now;
                var input = new LastInputInfo { size = (uint)Marshal.SizeOf<LastInputInfo>() };
                sampledIdle = GetLastInputInfo(ref input)
                    ? unchecked((uint)Environment.TickCount - input.tick) / 1000.0
                    : double.NaN;

                if (externalWindow != IntPtr.Zero &&
                    (!IsWindow(externalWindow) || WindowProcess(externalWindow) != externalProcess))
                {
                    externalWindow = IntPtr.Zero;
                    appClosed = true;
                }

                var window = GetForegroundWindow();
                if (window != foreground)
                {
                    foreground = window;
                    var process = WindowProcess(window);
                    lobbyFocused = process == ownProcessId;
                    externalAppFocused = false;
                    externalCandidate = process != 0 && !lobbyFocused && !IsDesktopSurface(window);
                }
                // A transient menu or dialog must not replace the application
                // whose close starts the lobby's 40-second idle timer.
                if (externalCandidate && !externalAppFocused && GetWindowTextLength(window) > 0 &&
                    Shortcuts.WindowsRunningApps.IsAppWindow(window))
                {
                    externalWindow = window;
                    externalProcess = WindowProcess(window);
                    externalAppFocused = true;
                }
            }

            return new DesktopActivity(lobbyFocused, sampledIdle + now - sampledAt, appClosed, externalAppFocused);
        }

        private bool IsDesktopSurface(IntPtr window)
        {
            windowClass.Clear();
            GetClassName(window, windowClass, windowClass.Capacity);
            if (window != IntPtr.Zero)
            {
                var title = new StringBuilder(80);
                GetWindowText(window, title, title.Capacity);
                if (title.ToString().StartsWith(WallpaperEngineWindow.TitlePrefix, StringComparison.Ordinal)) return true;
            }
            switch (windowClass.ToString())
            {
                case "Progman":
                case "WorkerW":
                case "Shell_TrayWnd":
                case "Shell_SecondaryTrayWnd":
                    return true;
                default:
                    return window == GetShellWindow();
            }
        }

        private static uint WindowProcess(IntPtr window)
        {
            GetWindowThreadProcessId(window, out var process);
            return process;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LastInputInfo
        {
            public uint size;
            public uint tick;
        }

        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int length);
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder value, int length);
        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInputInfo input);
#else
        public DesktopActivity Read(double now) => new DesktopActivity(UnityEngine.Application.isFocused, double.NaN);
#endif
    }
}
