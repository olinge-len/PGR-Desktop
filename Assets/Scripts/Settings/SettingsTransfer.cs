using System;
using System.Collections.Generic;
using System.IO;
using PGRDesktop.Shortcuts;
using UnityEngine;

namespace PGRDesktop.Settings
{
    /// <summary>
    /// Imports and exports <see cref="UserSettings"/> as JSON. Import validates the payload before
    /// returning it so a broken file can never replace a working configuration.
    /// </summary>
    public static class SettingsTransfer
    {
        public static void Export(UserSettings value, string destinationPath)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            if (string.IsNullOrWhiteSpace(destinationPath))
            {
                throw new ArgumentException("导出路径不能为空", nameof(destinationPath));
            }

            var copy = value;
            copy.Normalize();
            var json = JsonUtility.ToJson(copy, true);
            var directory = Path.GetDirectoryName(Path.GetFullPath(destinationPath));
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(destinationPath, json);
        }

        /// <summary>Reads and validates settings; throws <see cref="InvalidDataException"/> when unusable.</summary>
        public static UserSettings Import(string sourcePath)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                throw new ArgumentException("导入路径不能为空", nameof(sourcePath));
            }

            if (!File.Exists(sourcePath))
            {
                throw new InvalidDataException("找不到配置文件");
            }

            var json = File.ReadAllText(sourcePath);
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new InvalidDataException("配置文件为空");
            }

            UserSettings settings;
            try
            {
                settings = JsonUtility.FromJson<UserSettings>(json);
            }
            catch (Exception exception)
            {
                throw new InvalidDataException("配置文件不是有效 JSON：" + exception.Message);
            }

            if (settings == null)
            {
                throw new InvalidDataException("配置文件不是有效 JSON");
            }

            if (settings.Version > UserSettings.CurrentVersion)
            {
                throw new InvalidDataException($"配置版本 {settings.Version} 高于支持的版本 {UserSettings.CurrentVersion}");
            }

            Validate(settings);
            settings.Normalize();
            return settings;
        }

        private static void Validate(UserSettings settings)
        {
            if (settings.Shortcuts == null || settings.Shortcuts.Length == 0)
            {
                throw new InvalidDataException("配置文件没有入口");
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var shortcut in settings.Shortcuts)
            {
                if (shortcut == null || string.IsNullOrWhiteSpace(shortcut.Id))
                {
                    throw new InvalidDataException("入口缺少 id");
                }

                if (!seen.Add(shortcut.Id))
                {
                    throw new InvalidDataException("入口 id 重复：" + shortcut.Id);
                }

                if (!Enum.IsDefined(typeof(ShortcutActionType), shortcut.ActionType))
                {
                    throw new InvalidDataException("入口类型非法：" + shortcut.Id);
                }

                if (shortcut.ActionType == ShortcutActionType.Web &&
                    !string.IsNullOrWhiteSpace(shortcut.Target) &&
                    (!Uri.TryCreate(shortcut.Target, UriKind.Absolute, out var uri) ||
                     (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)))
                {
                    throw new InvalidDataException("入口链接非法：" + shortcut.Id);
                }
            }
        }
    }
}
