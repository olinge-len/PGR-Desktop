using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace PGRDesktop.App
{
    /// <summary>Hosts the optional Electron based PGR Panel desktop surface.</summary>
    internal sealed class WindowsPgrPanel : IDisposable
    {
        private readonly Action<string> reportError;
        private Process process;
        private IntPtr window;
        private IntPtr parentWindow;
        private bool embedded;
        private int width;
        private int height;
        private int x;

        public WindowsPgrPanel(Action<string> reportError)
        {
            this.reportError = reportError;
        }

        private static string Executable => Path.Combine(Application.dataPath, "PGRPanel", "PGR Panel.exe");

        public static bool IsInstalled => File.Exists(Executable);

        public void SetEnabled(bool enabled)
        {
            if (enabled)
            {
                Start();
            }
            else
            {
                Stop();
            }
        }

        private void Start()
        {
            if (!IsInstalled || process != null && !process.HasExited)
                return;

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = Executable,
                    Arguments = "--no-sandbox --pgr-desktop-host",
                    WorkingDirectory = Path.GetDirectoryName(Executable),
                    UseShellExecute = false
                };
                startInfo.EnvironmentVariables["PGR_DESKTOP_HOST"] = "1";
                process = Process.Start(startInfo);
                if (process == null)
                    throw new InvalidOperationException("Windows did not create the PGR Panel process.");
                window = IntPtr.Zero;
                parentWindow = IntPtr.Zero;
                embedded = false;
                UnityEngine.Debug.Log($"[PGRDesktop] PGR Panel process started, pid={process.Id}, path={Executable}");
            }
            catch (Exception exception)
            {
                reportError?.Invoke("PGR Panel 启动失败，请检查安装组件");
                UnityEngine.Debug.LogWarning("[PGRDesktop] PGR Panel startup failed: " + exception.Message);
            }
        }

        public void Update()
        {
            if (process == null)
                return;

            try
            {
                if (process.HasExited)
                {
                    ClearProcessState();
                    return;
                }
            }
            catch (InvalidOperationException)
            {
                return;
            }

            if (window == IntPtr.Zero || !IsWindow(window))
                window = FindPanelWindow((uint)process.Id);
            if (window == IntPtr.Zero)
                return;

            var desktopWindow = FindWindow(GetCurrentProcessId(), DesktopWindowClass);
            if (desktopWindow == IntPtr.Zero)
                return;

            EmbedWindow(desktopWindow);
        }

        private void Stop()
        {
            var stopping = process;
            if (stopping == null)
                return;

            try
            {
                if (!stopping.HasExited)
                {
                    if (window != IntPtr.Zero && IsWindow(window))
                        PostMessage(window, CloseWindow, IntPtr.Zero, IntPtr.Zero);
                    if (!stopping.WaitForExit(1500) && !stopping.HasExited)
                    {
                        stopping.Kill();
                        stopping.WaitForExit(1000);
                    }
                }
            }
            catch (Exception exception)
            {
                if (!(exception is InvalidOperationException) && !stopping.HasExited)
                    UnityEngine.Debug.LogWarning("[PGRDesktop] PGR Panel stop failed: " + exception.Message);
            }
            finally
            {
                ClearProcessState();
            }
        }

        public void Dispose() => Stop();

        private void ClearProcessState()
        {
            var stopped = process;
            process = null;
            window = IntPtr.Zero;
            parentWindow = IntPtr.Zero;
            embedded = false;
            width = 0;
            height = 0;
            x = 0;
            stopped?.Dispose();
        }

        private void EmbedWindow(IntPtr desktopWindow)
        {
            var previousDpiContext = SetThreadDpiAwarenessContext(GetWindowDpiAwarenessContext(window));
            try
            {
                EmbedWindowInPanelDpiContext(desktopWindow);
            }
            finally
            {
                if (previousDpiContext != IntPtr.Zero)
                    SetThreadDpiAwarenessContext(previousDpiContext);
            }
        }

        private void EmbedWindowInPanelDpiContext(IntPtr desktopWindow)
        {
            if (!GetClientRect(desktopWindow, out var clientBounds))
                return;
            var clientWidth = clientBounds.Right - clientBounds.Left;
            var clientHeight = clientBounds.Bottom - clientBounds.Top;
            if (clientWidth <= 0 || clientHeight <= 0)
                return;

            var width = clientWidth / 2;
            var height = clientHeight;
            var x = clientWidth - width;
            if (!embedded || parentWindow != desktopWindow || GetParent(window) != desktopWindow)
            {
                var style = GetWindowLongPtr(window, StyleIndex).ToInt64();
                style = (style | ChildStyle | VisibleStyle) & ~PopupStyle;
                SetWindowLongPtr(window, StyleIndex, new IntPtr(style));

                var extendedStyle = GetWindowLongPtr(window, ExtendedStyleIndex).ToInt64();
                extendedStyle &= ~(AppWindowExtendedStyle | TopmostExtendedStyle);
                SetWindowLongPtr(window, ExtendedStyleIndex, new IntPtr(extendedStyle));
                SetParent(window, desktopWindow);
                parentWindow = desktopWindow;
                embedded = GetParent(window) == desktopWindow;
            }

            if (!embedded)
                return;

            var needsLayout = width != this.width || height != this.height || x != this.x;
            if (needsLayout &&
                !SetWindowPos(window, Top, x, 0, width, height, NoActivate | FrameChanged | SwpShowWindow))
            {
                UnityEngine.Debug.LogWarning("[PGRDesktop] PGR Panel child window positioning failed.");
                return;
            }

            if (!IsWindowVisible(window))
                ShowWindow(window, ShowNoActivate);

            GetClientRect(window, out var finalClientBounds);
            GetWindowRect(window, out var finalScreenBounds);
            this.width = width;
            this.height = height;
            this.x = x;
            UnityEngine.Debug.Log($"[PGRDesktop] PGR Panel embedded in Unity window, visible={IsWindowVisible(window)}, panelHwnd=0x{window.ToInt64():X}, parentHwnd=0x{desktopWindow.ToInt64():X}, bounds={finalScreenBounds.Left},{finalScreenBounds.Top},{finalScreenBounds.Right},{finalScreenBounds.Bottom}, client={finalClientBounds.Right - finalClientBounds.Left}x{finalClientBounds.Bottom - finalClientBounds.Top}, host={clientWidth}x{clientHeight}");
        }

        private static IntPtr FindPanelWindow(uint ownerProcessId)
        {
            var result = IntPtr.Zero;
            EnumWindows((candidate, _) =>
            {
                GetWindowThreadProcessId(candidate, out var candidateProcessId);
                var title = new StringBuilder(128);
                GetWindowText(candidate, title, title.Capacity);
                if (candidateProcessId == ownerProcessId &&
                    GetWindow(candidate, Owner) == IntPtr.Zero &&
                    title.ToString().StartsWith($"PGRDesktop.Panel.{ownerProcessId}", StringComparison.Ordinal))
                {
                    result = candidate;
                    return false;
                }

                return true;
            }, IntPtr.Zero);
            return result;
        }

        private static IntPtr FindWindow(uint processId, string windowClass)
        {
            var window = IntPtr.Zero;
            do
            {
                window = FindWindowEx(IntPtr.Zero, window, windowClass, null);
                if (window == IntPtr.Zero)
                    return IntPtr.Zero;

                GetWindowThreadProcessId(window, out var owner);
                if (owner == processId)
                    return window;
            } while (true);
        }

        private delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);

        private const int StyleIndex = -16;
        private const int ExtendedStyleIndex = -20;
        private const long ChildStyle = 0x40000000L;
        private const long PopupStyle = unchecked((long)0x80000000);
        private const long VisibleStyle = 0x10000000L;
        private const long AppWindowExtendedStyle = 0x00040000L;
        private const long TopmostExtendedStyle = 0x00000008L;
        private static readonly IntPtr Top = IntPtr.Zero;
        private const uint Owner = 4;
        private const uint NoActivate = 0x0010;
        private const uint FrameChanged = 0x0020;
        private const uint SwpShowWindow = 0x0040;
        private const int ShowNoActivate = 4;
        private const uint CloseWindow = 0x0010;
        private const string DesktopWindowClass = "UnityWndClass";

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string windowClass, string title);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr window);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int maximumLength);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetParent(IntPtr child, IntPtr parent);
        [DllImport("user32.dll")] private static extern IntPtr GetWindowDpiAwarenessContext(IntPtr window);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool GetClientRect(IntPtr window, out Rect bounds);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool GetWindowRect(IntPtr window, out Rect bounds);
        [DllImport("user32.dll")] private static extern int MapWindowPoints(IntPtr from, IntPtr to, ref Rect points, uint count);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] private static extern IntPtr SetWindowLongPtr(IntPtr window, int index, IntPtr value);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }
    }
}
