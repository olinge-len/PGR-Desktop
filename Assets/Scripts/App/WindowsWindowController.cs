using System;
using UnityEngine;

namespace PGRDesktop.App
{
    /// <summary>
    /// Windows player window controller. The native calls are compiled out of editor builds so that
    /// tests never touch the editor window; the editor gets <see cref="NoopWindowController"/>.
    /// </summary>
    public sealed class WindowsWindowController : IWindowController
    {
        public static IWindowController Create()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            return new WindowsWindowController();
#else
            return new NoopWindowController();
#endif
        }

        public void SetFullScreen(bool value)
        {
            Screen.fullScreenMode = value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        public void Minimize()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            var hwnd = NativeMethods.GetActiveWindow();
            if (hwnd != IntPtr.Zero)
            {
                NativeMethods.ShowWindow(hwnd, NativeMethods.SwMinimize);
            }
#endif
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        private static class NativeMethods
        {
            internal const int SwMinimize = 6;

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            internal static extern IntPtr GetActiveWindow();

            [System.Runtime.InteropServices.DllImport("user32.dll")]
            [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
            internal static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        }
#endif
    }
}
