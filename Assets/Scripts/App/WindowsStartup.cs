using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PGRDesktop.App
{
    internal static class WindowsStartup
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "PGR Desktop Community";
        private const int FileNotFound = 2;
        private const uint ReadString = 0x00000002;
        private const uint RegistryString = 1;
        private static readonly IntPtr CurrentUser = new IntPtr(unchecked((int)0x80000001));

        internal static bool IsSupported => !Application.isEditor && Application.platform == RuntimePlatform.WindowsPlayer;

        internal static bool IsEnabled(string keyPath = RunKeyPath)
        {
            uint size = 0;
            var result = RegGetValueW(CurrentUser, keyPath, ValueName, ReadString, IntPtr.Zero, IntPtr.Zero, ref size);
            if (result == FileNotFound)
                return false;
            if (result != 0)
                throw new Win32Exception(result);
            return size > sizeof(char);
        }

        internal static void SetEnabled(bool enabled, string keyPath = RunKeyPath)
        {
            if (!enabled)
            {
                var result = RegDeleteKeyValueW(CurrentUser, keyPath, ValueName);
                if (result != 0 && result != FileNotFound)
                    throw new Win32Exception(result);
                return;
            }

            using var process = Process.GetCurrentProcess();
            var executable = process.MainModule?.FileName;
            if (!File.Exists(executable))
                throw new InvalidOperationException("Could not locate the desktop executable.");

            var command = '"' + executable + '"';
            var status = RegSetKeyValueW(CurrentUser, keyPath, ValueName, RegistryString,
                command, (uint)((command.Length + 1) * sizeof(char)));
            if (status != 0)
                throw new Win32Exception(status);
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegGetValueW(IntPtr key, string subKey, string valueName, uint flags,
            IntPtr type, IntPtr data, ref uint size);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegSetKeyValueW(IntPtr key, string subKey, string valueName, uint type,
            string data, uint size);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int RegDeleteKeyValueW(IntPtr key, string subKey, string valueName);
    }
}
