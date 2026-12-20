using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace PGRDesktop.App
{
    // The normal Windows wallpaper and Wallpaper Engine settings are never changed.
    // Only a uniquely named pop-out owned by this session receives commands.
    internal sealed class WallpaperEngineWindow : IDisposable
    {
        internal const string TitlePrefix = "PGR Idle Wallpaper ";
        private string title;
        private string executable;

        internal bool Opened => executable != null;

        public bool Open(string engine, string project)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (string.IsNullOrEmpty(engine) || !File.Exists(engine) || !File.Exists(project)
                || !EngineIsRunning(engine) || project.IndexOf('"') >= 0)
                return false;
            var owner = GetForegroundWindow();
            GetWindowThreadProcessId(owner, out var ownerProcess);
            if (ownerProcess != GetCurrentProcessId() || !GetClientRect(owner, out var rect))
                return false;
            var origin = default(Point);
            if (!ClientToScreen(owner, ref origin)) return false;
            title = TitlePrefix + Guid.NewGuid().ToString("N");
            ClearPointerSample();
            if (!Send(engine, $"-control openWallpaper -file \"{project}\" -playInWindow \"{title}\" " +
                $"-borderless -width {rect.Right} -height {rect.Bottom} -x {origin.X} -y {origin.Y}"))
                return false;
            executable = engine;
            return true;
#else
            return false;
#endif
        }

        internal bool Visible
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                return Opened && FindWindow(null, title) != IntPtr.Zero;
#else
                return false;
#endif
            }
        }

        internal bool PlayerOrPopupFocused
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                var foreground = GetForegroundWindow();
                GetWindowThreadProcessId(foreground, out var owner);
                return owner == GetCurrentProcessId() || foreground != IntPtr.Zero && foreground == FindWindow(null, title);
#else
                return true;
#endif
            }
        }

        internal void KeepAboveDesktop()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var popup = FindWindow(null, title);
            // Keep the Unity click catcher usable without asking Windows to
            // activate the Wallpaper Engine window.
            if (popup != IntPtr.Zero)
                SetWindowPos(popup, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
#endif
        }

        internal static bool WasClicked()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // Read each button; the low bit also catches a short click between rendered frames.
            return ((ushort)GetAsyncKeyState(1) | (ushort)GetAsyncKeyState(2) | (ushort)GetAsyncKeyState(4)) != 0;
#else
            return false;
#endif
        }

        private static void ClearPointerSample() => WasClicked();

        public void Dispose()
        {
            if (!Opened) return;
            Send(executable, $"-control closeWallpaper -location \"{title}\"");
            executable = null;
        }

        private static bool Send(string engine, string args)
        {
            try
            {
                using var process = Process.Start(new ProcessStartInfo(engine, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = Path.GetDirectoryName(engine)
                });
                return process != null;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception ||
                                       ex is IOException || ex is InvalidOperationException) { return false; }
        }

        private static bool EngineIsRunning(string engine)
        {
            foreach (var process in Process.GetProcessesByName("wallpaper32")
                         .Concat(Process.GetProcessesByName("wallpaper64")))
            {
                using (process)
                {
                    try
                    {
                        if (string.Equals(Path.GetDirectoryName(process.MainModule?.FileName),
                                Path.GetDirectoryName(engine), StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                    catch (Exception ex) when (ex is System.ComponentModel.Win32Exception ||
                                               ex is InvalidOperationException || ex is NotSupportedException) { }
                }
            }
            return false;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string name, string title);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rectangle);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr window, ref Point point);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr window, IntPtr after,
            int x, int y, int width, int height, uint flags);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
#endif
    }
}
