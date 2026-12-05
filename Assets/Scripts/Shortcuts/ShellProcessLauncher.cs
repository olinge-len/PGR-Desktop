using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PGRDesktop.Shortcuts
{
    /// <summary>
    /// Starts processes through the Windows shell. Never builds a command line through cmd.exe, so
    /// characters such as &amp;, | and &gt; stay ordinary arguments.
    /// </summary>
    public sealed class ShellProcessLauncher : IProcessLauncher
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private const uint NoAsync = 0x00000100;
        private const uint NoErrorDialog = 0x00000400;
        private const uint ApartmentThreaded = 2;
        private const int ShowNormal = 1;
#endif

        public bool Start(ProcessStartInfo startInfo)
        {
            if (startInfo == null)
            {
                throw new ArgumentNullException(nameof(startInfo));
            }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            // Shell extensions can need an STA, and an existing process may handle the
            // request without creating a new process handle.
            var apartment = CoInitializeEx(IntPtr.Zero, ApartmentThreaded);
            try
            {
                var request = new ShellExecuteInfo
                {
                    Size = Marshal.SizeOf<ShellExecuteInfo>(),
                    Mask = NoAsync | NoErrorDialog,
                    Owner = GetActiveWindow(),
                    Target = startInfo.FileName,
                    Arguments = startInfo.Arguments,
                    Directory = string.IsNullOrEmpty(startInfo.WorkingDirectory) ? null : startInfo.WorkingDirectory,
                    Show = ShowNormal
                };
                if (!ShellExecuteEx(ref request))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }
                return true;
            }
            finally
            {
                if (apartment >= 0)
                {
                    CoUninitialize();
                }
            }
#else
            Process.Start(startInfo)?.Dispose();
            return true;
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShellExecuteInfo
        {
            internal int Size;
            internal uint Mask;
            internal IntPtr Owner;
            internal string Verb;
            internal string Target;
            internal string Arguments;
            internal string Directory;
            internal int Show;
            internal IntPtr Instance;
            internal IntPtr ItemIdList;
            internal string ClassName;
            internal IntPtr ClassKey;
            internal uint HotKey;
            internal IntPtr IconOrMonitor;
            internal IntPtr Process;
        }

        [DllImport("shell32.dll", EntryPoint = "ShellExecuteExW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShellExecuteEx(ref ShellExecuteInfo request);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("ole32.dll")]
        private static extern int CoInitializeEx(IntPtr reserved, uint options);

        [DllImport("ole32.dll")]
        private static extern void CoUninitialize();
#endif
    }
}
