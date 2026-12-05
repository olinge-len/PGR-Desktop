using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PGRDesktop.App
{
    /// <summary>
    /// Minimal Win32 open/save dialog. Only used in the standalone player: in the editor (and in
    /// tests) it returns null so batch runs never block on a native dialog.
    /// </summary>
    public static class WindowsFileDialog
    {
        public static bool IsSupported => !Application.isEditor && !Application.isBatchMode &&
            Application.platform == RuntimePlatform.WindowsPlayer;

        public static string OpenFile(string title, string filter, string initialDirectory = null, bool preserveShortcut = false)
        {
            if (!IsSupported)
            {
                return null;
            }

            try
            {
                return Show(title, filter, initialDirectory, save: false, preserveShortcut: preserveShortcut);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] open dialog failed: " + exception.Message);
                return null;
            }
        }

        public static string SaveFile(string title, string filter, string defaultFileName = "settings.json", string initialDirectory = null)
        {
            if (!IsSupported)
            {
                return null;
            }

            try
            {
                return Show(title, filter, initialDirectory, save: true, defaultFileName);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[PGRDesktop] save dialog failed: " + exception.Message);
                return null;
            }
        }

        private static string Show(string title, string filter, string initialDirectory, bool save,
            string defaultFileName = null, bool preserveShortcut = false)
        {
            const int maxPath = 4096;
            const int overwritePrompt = 0x00000002;
            const int hideReadOnly = 0x00000004;
            const int keepWorkingDirectory = 0x00000008;
            const int pathMustExist = 0x00000800;
            const int fileMustExist = 0x00001000;
            const int explorerStyle = 0x00080000;
            const int noDereferenceLinks = 0x00100000;
            var buffer = Marshal.AllocHGlobal(maxPath * sizeof(char));
            var filterBuffer = IntPtr.Zero;
            try
            {
                var initialLength = Math.Min(defaultFileName?.Length ?? 0, maxPath - 1);
                if (initialLength > 0)
                {
                    Marshal.Copy(defaultFileName.ToCharArray(), 0, buffer, initialLength);
                }
                Marshal.WriteInt16(buffer, initialLength * sizeof(char), 0);
                filterBuffer = Marshal.StringToHGlobalUni(filter);

                var ofn = new OpenFileName
                {
                    lStructSize = Marshal.SizeOf(typeof(OpenFileName)),
                    hwndOwner = GetActiveWindow(),
                    lpstrFile = buffer,
                    nMaxFile = maxPath,
                    lpstrFilter = filterBuffer,
                    nFilterIndex = 1,
                    lpstrTitle = title,
                    lpstrInitialDir = initialDirectory,
                    Flags = explorerStyle | keepWorkingDirectory | hideReadOnly | pathMustExist |
                        (save ? overwritePrompt : fileMustExist) | (preserveShortcut ? noDereferenceLinks : 0)
                };

                var ok = save ? GetSaveFileName(ref ofn) : GetOpenFileName(ref ofn);
                return ok ? Marshal.PtrToStringUni(buffer) : null;
            }
            finally
            {
                Marshal.FreeHGlobal(filterBuffer);
                Marshal.FreeHGlobal(buffer);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFileName
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public IntPtr lpstrFilter;
            public string lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public string lpstrFileTitle;
            public int nMaxFileTitle;
            public string lpstrInitialDir;
            public string lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public string lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public string lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetOpenFileName(ref OpenFileName ofn);

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetSaveFileName(ref OpenFileName ofn);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();
    }
}
