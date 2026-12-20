using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using PGRDesktop.Shortcuts;
using UnityEngine;

namespace PGRDesktop.Settings
{
    /// <summary>Result of the last <see cref="SettingsStore.Load"/> call.</summary>
    public enum SettingsLoadIssue
    {
        None,

        /// <summary>The file was unreadable JSON; it was moved aside and defaults are in use.</summary>
        RecoveredFromCorruption,

        /// <summary>The file was written by a newer version; it must not be overwritten.</summary>
        UnsupportedNewerVersion
    }

    /// <summary>
    /// Loads and saves <see cref="UserSettings"/> with an atomic write (temp file + replace) and a
    /// single backup. The file path is injected so tests never touch the real user profile.
    /// </summary>
    public sealed class SettingsStore
    {
        public const string BackupSuffix = ".bak";
        public const string TempSuffix = ".tmp";
        public const string CorruptSuffix = ".corrupt";

        private readonly string filePath;

        public SettingsStore(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("A settings file path is required.", nameof(filePath));
            }

            this.filePath = filePath;
        }

        public string FilePath => filePath;

        public string BackupPath => filePath + BackupSuffix;

        public SettingsLoadIssue LastLoadIssue { get; private set; } = SettingsLoadIssue.None;

        public bool HasUnsupportedVersion => LastLoadIssue == SettingsLoadIssue.UnsupportedNewerVersion;

        /// <summary>
        /// Loads settings; missing or corrupted files fall back to defaults. A file written by a
        /// newer schema is left untouched and reported through <see cref="LastLoadIssue"/>.
        /// </summary>
        public UserSettings Load()
        {
            LastLoadIssue = SettingsLoadIssue.None;

            if (!File.Exists(filePath))
            {
                return UserSettings.CreateDefault();
            }

            string json;
            try
            {
                json = File.ReadAllText(filePath, Encoding.UTF8);
            }
            catch (IOException)
            {
                return UserSettings.CreateDefault();
            }

            UserSettings settings = null;
            if (!string.IsNullOrWhiteSpace(json))
            {
                try
                {
                    settings = JsonUtility.FromJson<UserSettings>(json);
                }
                catch (Exception)
                {
                    settings = null;
                }
            }

            if (settings == null)
            {
                MoveCorruptFileAside();
                LastLoadIssue = SettingsLoadIssue.RecoveredFromCorruption;
                return UserSettings.CreateDefault();
            }

            if (settings.Version > UserSettings.CurrentVersion)
            {
                LastLoadIssue = SettingsLoadIssue.UnsupportedNewerVersion;
                return UserSettings.CreateDefault();
            }

            settings.Normalize();
            MergeMissingShortcuts(settings);
            return settings;
        }

        /// <summary>
        /// Older settings files only contain the original entries; new default shortcuts are appended
        /// so upgrades do not hide the new configurable buttons.
        /// </summary>
        private static void MergeMissingShortcuts(UserSettings settings)
        {
            var defaults = DefaultShortcuts.Create();
            if (settings.Shortcuts == null || settings.Shortcuts.Length == 0)
            {
                settings.Shortcuts = defaults.Select(definition => definition.Clone()).ToArray();
                return;
            }

            var existing = new HashSet<string>(
                settings.Shortcuts.Where(definition => definition != null).Select(definition => definition.Id),
                StringComparer.OrdinalIgnoreCase);
            var missing = defaults.Where(definition => !existing.Contains(definition.Id)).ToList();
            if (missing.Count == 0)
            {
                return;
            }

            var order = defaults
                .Select((definition, index) => new { definition.Id, index })
                .ToDictionary(pair => pair.Id, pair => pair.index, StringComparer.OrdinalIgnoreCase);
            settings.Shortcuts = settings.Shortcuts
                .Concat(missing.Select(definition => definition.Clone()))
                .OrderBy(definition => order.TryGetValue(definition.Id, out var index) ? index : int.MaxValue)
                .ToArray();
        }

        /// <summary>
        /// Saves settings atomically. The previous file (if any) becomes the <c>.bak</c> copy and a
        /// failure never truncates an existing valid file.
        /// </summary>
        public void Save(UserSettings value)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (HasUnsupportedVersion)
            {
                throw new InvalidOperationException(
                    "Refusing to overwrite a settings file written by a newer application version.");
            }

            value.Normalize();
            value.Version = UserSettings.CurrentVersion;

            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var tempPath = filePath + TempSuffix;
            var json = JsonUtility.ToJson(value, prettyPrint: true);

            try
            {
                File.WriteAllText(tempPath, json, new UTF8Encoding(false));

                if (File.Exists(filePath))
                {
                    File.Copy(filePath, BackupPath, overwrite: true);
                    ReplaceFile(tempPath, filePath);
                }
                else
                {
                    File.Move(tempPath, filePath);
                }
            }
            catch
            {
                TryDelete(tempPath);
                throw;
            }
        }

        internal static void ReplaceFile(string source, string destination)
        {
            // ReplaceFileW fails on this Windows profile's cross-volume directory junction.
            // Resolve both existing files through handles before the atomic replacement.
            File.Replace(PhysicalFilePath(source), PhysicalFilePath(destination), null);
        }

        private static string PhysicalFilePath(string path)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor &&
                Application.platform != RuntimePlatform.WindowsPlayer)
                return path;

            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            var buffer = new StringBuilder(32768);
            var length = GetFinalPathNameByHandleW(stream.SafeFileHandle.DangerousGetHandle(),
                buffer, (uint)buffer.Capacity, 0);
            if (length == 0 || length >= buffer.Capacity)
                throw new IOException("Could not resolve the saved file path.",
                    new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()));
            return buffer.ToString();
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFinalPathNameByHandleW(IntPtr file, StringBuilder path,
            uint capacity, uint flags);

        private void MoveCorruptFileAside()
        {
            var destination = filePath + CorruptSuffix;
            if (File.Exists(destination))
            {
                destination = filePath + "." + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + CorruptSuffix;
            }

            try
            {
                File.Move(filePath, destination);
            }
            catch (IOException)
            {
                // The corrupt file stays in place; defaults are still returned so the app can start.
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
                // Best effort cleanup only.
            }
        }
    }
}
