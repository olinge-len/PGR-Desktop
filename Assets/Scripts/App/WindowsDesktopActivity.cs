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
                    if (process != 0 && !lobbyFocused && !IsDesktopSurface(window))
                    {
                        externalWindow = window;
                        externalProcess = process;
                    }
                }
            }

            return new DesktopActivity(lobbyFocused, sampledIdle + now - sampledAt, appClosed);
        }

        private bool IsDesktopSurface(IntPtr window)
        {
            windowClass.Clear();
            GetClassName(window, windowClass, windowClass.Capacity);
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
