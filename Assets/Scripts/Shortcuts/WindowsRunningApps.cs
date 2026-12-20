using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace PGRDesktop.Shortcuts
{
    internal static class WindowsRunningApps
    {
        private const uint CloseMessage = 0x0010; // WM_CLOSE

        internal readonly struct Window
        {
            public readonly IntPtr Handle;
            public readonly uint ProcessId;
            public readonly string Path;
            public readonly string Title;

            public Window(IntPtr handle, uint processId, string path, string title)
            {
                Handle = handle;
                ProcessId = processId;
                Path = path;
                Title = title;
            }
        }

        internal static bool IsAppWindow(IntPtr handle)
        {
            if (!IsWindowVisible(handle))
                return false;
            var style = GetWindowLong(handle, -20);
            return (style & 0x80) == 0 && (GetWindow(handle, 4) == IntPtr.Zero || (style & 0x40000) != 0) &&
                (DwmGetWindowAttribute(handle, 14, out var cloaked, sizeof(int)) < 0 || cloaked == 0);
        }

        public static Window[] Read()
        {
            var ownProcess = GetCurrentProcessId();
            var desktop = GetShellWindow();
            var result = new List<Window>();
            var paths = new Dictionary<uint, string>();
            var title = new StringBuilder(512);
            EnumWindows((handle, _) =>
            {
                if (handle == desktop || !IsAppWindow(handle) ||
                    GetWindowThreadProcessId(handle, out var pid) == 0 || pid == ownProcess)
                {
                    return true;
                }
                title.Clear();
                if (GetWindowText(handle, title, title.Capacity) == 0)
                {
                    return true;
                }
                if (!paths.TryGetValue(pid, out var path))
                {
                    paths[pid] = path = ReadProcessPath(pid);
                }
                if (string.Equals(System.IO.Path.GetFileName(path), "ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
                {
                    var appPath = string.Empty;
                    EnumChildWindows(handle, (child, unused) =>
                    {
                        GetWindowThreadProcessId(child, out var childPid);
                        if (childPid != 0 && childPid != pid)
                        {
                            appPath = ReadProcessPath(childPid);
                        }
                        return string.IsNullOrEmpty(appPath);
                    }, IntPtr.Zero);
                    path = string.IsNullOrEmpty(appPath) ? null : appPath;
                }
                result.Add(new Window(handle, pid, path, title.ToString()));
                return true;
            }, IntPtr.Zero);
            return result.ToArray();
        }

        public static bool Activate(Window window)
        {
            if (!StillExists(window))
            {
                return false;
            }
            if (IsIconic(window.Handle))
            {
                ShowWindowAsync(window.Handle, 9);
            }
            return SetForegroundWindow(window.Handle);
        }

        public static bool RequestClose(Window window)
        {
            return StillExists(window) && PostMessage(window.Handle, CloseMessage, IntPtr.Zero, IntPtr.Zero);
        }

        private static bool StillExists(Window window)
        {
            return GetWindowThreadProcessId(window.Handle, out var pid) != 0 && pid == window.ProcessId;
        }

        private static string ReadProcessPath(uint pid)
        {
            var process = OpenProcess(0x1000, false, pid);
            if (process == IntPtr.Zero)
            {
                return null;
            }
            try
            {
                var path = new StringBuilder(1024);
                var length = path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref length) ? path.ToString() : null;
            }
            finally
            {
                CloseHandle(process);
            }
        }

        private delegate bool WindowCallback(IntPtr handle, IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr parameter);
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr handle, WindowCallback callback, IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr handle);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr handle);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr handle, int command);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr handle);
        [DllImport("user32.dll", EntryPoint = "PostMessageW", ExactSpelling = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr handle, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr handle, uint command);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr handle, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr handle, StringBuilder text, int count);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr handle, out uint pid);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr handle, int attribute, out int value, int size);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    }
}
