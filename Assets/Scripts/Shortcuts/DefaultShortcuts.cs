using System;
using System.Collections.Generic;
using System.IO;

namespace PGRDesktop.Shortcuts
{
    /// <summary>
    /// Default shortcut mapping. Paths are resolved from Windows environment folders on the current
    /// machine; no user directory is hard coded.
    /// </summary>
    public static class DefaultShortcuts
    {
        public const string Members = "members";
        public const string Tasks = "tasks";
        public const string Shop = "shop";
        public const string Warehouse = "warehouse";
        public const string Settings = "settings";

        private static readonly Dictionary<string, string> LegacyLabels = new Dictionary<string, string>
        {
            { Members, "成员" }, { Tasks, "任务" }, { Shop, "采购" }, { Warehouse, "仓库" }
        };

        private static readonly Dictionary<string, string> LegacySlots = new Dictionary<string, string>
        {
            { "battle", "战斗" }, { "research", "研发" }, { "dorm", "宿舍" },
            { "guild", "公会" }, { "store", "商店" }, { "assist", "辅助机" }
        };

        public static IReadOnlyList<ShortcutDefinition> Create()
        {
            return new[]
            {
                new ShortcutDefinition(Members, "角色与皮肤", ShortcutActionType.Internal, InternalPage.Characters.ToString()),
                new ShortcutDefinition(Tasks, "任务管理器", ShortcutActionType.Application, TaskManagerPath()),
                new ShortcutDefinition(Shop, "文件资源管理器", ShortcutActionType.Application, ExplorerPath()),
                new ShortcutDefinition(Warehouse, "文档", ShortcutActionType.Folder, MyDocumentsPath()),
                new ShortcutDefinition(Settings, "设置", ShortcutActionType.Internal, InternalPage.Settings.ToString())
            };
        }

        internal static void UpdateLegacyLabels(IReadOnlyList<ShortcutDefinition> shortcuts)
        {
            foreach (var currentDefault in Create())
            {
                if (!LegacyLabels.TryGetValue(currentDefault.Id, out var legacyName))
                {
                    continue;
                }
                foreach (var shortcut in shortcuts)
                {
                    if (shortcut.Id == currentDefault.Id && shortcut.DisplayName == legacyName &&
                        shortcut.ActionType == currentDefault.ActionType && MatchesDefaultTarget(shortcut, currentDefault.Target))
                    {
                        shortcut.DisplayName = currentDefault.DisplayName;
                    }
                }
            }
        }

        internal static void MigrateLegacySlots(List<ShortcutDefinition> shortcuts)
        {
            shortcuts.RemoveAll(shortcut => LegacySlots.ContainsKey(shortcut.Id) && !shortcut.HasTarget());
            foreach (var shortcut in shortcuts)
            {
                if (LegacySlots.TryGetValue(shortcut.Id, out var label) && shortcut.DisplayName == label)
                {
                    shortcut.DisplayName = "自定义快捷方式";
                }
            }
        }

        private static bool MatchesDefaultTarget(ShortcutDefinition shortcut, string defaultTarget)
        {
            var target = (shortcut.Target ?? string.Empty).TrimEnd('\\', '/');
            if (string.Equals(target, defaultTarget.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var name = target.Substring(Math.Max(target.LastIndexOf('\\'), target.LastIndexOf('/')) + 1);
            switch (shortcut.Id)
            {
                case Shop:
                    return string.Equals(name, "explorer.exe", StringComparison.OrdinalIgnoreCase);
                case Tasks:
                    return string.Equals(name, "taskmgr.exe", StringComparison.OrdinalIgnoreCase);
                case Warehouse:
                    return string.Equals(name, "Documents", StringComparison.OrdinalIgnoreCase) || name == "文档";
                default:
                    return false;
            }
        }

        public static string WindowsDirectory()
        {
            var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            return string.IsNullOrEmpty(windows) ? @"C:\Windows" : windows;
        }

        public static string System32Directory()
        {
            return Path.Combine(WindowsDirectory(), "System32");
        }

        public static string ExplorerPath()
        {
            return Path.Combine(WindowsDirectory(), "explorer.exe");
        }

        public static string TaskManagerPath()
        {
            return Path.Combine(System32Directory(), "taskmgr.exe");
        }

        public static string MyDocumentsPath()
        {
            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return string.IsNullOrEmpty(documents) ? string.Empty : documents;
        }
    }
}
