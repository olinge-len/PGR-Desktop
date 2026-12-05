using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace PGRDesktop.Shortcuts
{
    internal sealed class StartMenuApp
    {
        public ShortcutDefinition Shortcut { get; }
        public string Executable { get; }
        public string Arguments { get; }
        public string Group { get; }

        public StartMenuApp(string link, string executable, string arguments, string group)
        {
            Shortcut = new ShortcutDefinition("start:" + link.ToUpperInvariant(), Path.GetFileNameWithoutExtension(link),
                ShortcutActionType.Application, link);
            Executable = executable;
            Arguments = arguments;
            Group = group;
        }
    }

    internal static class WindowsLauncherCatalog
    {
        private static readonly Regex SupportLabel = new Regex(
            @"^(?:uninstall|activate|deactivate|install additional tools|modify or remove|report a problem|reset the|start experimental instance)(?:\b|_)|" +
            @"\b(?:help|manuals?|documentation|release notes|module docs|readme|registration wizard|update service|device installer)\b|" +
            @"^(?:卸载|反激活|激活|取消激活|发送至)|(?:用户手册|自述文件|软件许可|客户体验改善计划|语言首选项)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex SupportExecutable = new Regex(
            @"^(?:(?:.*[-_])?uninstall.*|uninst(?:\d+)?|unins\d+|.*uninstall|msiexec|hh|mathworksproductauthorizer|" +
            @"mathworkslicensedeactivation|(?:de)?activate_matlab|unitybugreporter|registrationwizard|niupdateservice|" +
            @"nierserver|ksomisc|setlang|voicemeeter(?:bus.*|macrobuttons)|vbvoicemeetervaio_controlpanel|vmstreamerview|vban2midi)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex CategoryVersion = new Regex(@"(?:\s+|^)(?:\d{4}|x64|x86|64-bit|32-bit)\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly (LauncherCategory category, string[] terms)[] Categories =
        {
            (LauncherCategory.Accessibility, new[] { "livecaptions", "magnify", "narrator", "osk", "voiceaccess",
                "magnifier", "voice access", "放大镜", "讲述人", "屏幕键盘", "实时字幕", "语音访问" }),
            (LauncherCategory.Games, new[] { "steam", "epic games", "xbox", "solitaire", "战双帕弥什", "鸣潮",
                "鹰角启动器", "明日方舟", "原神", "崩坏", "绝区零", "游戏", "uu加速器" }),
            (LauncherCategory.Creativity, new[] { "adobe", "blender", "clip studio", "davinci", "obs studio",
                "photoshop", "clipchamp", "paint", "voicemeeter", "audacity", "剪映", "画图", "照片" }),
            (LauncherCategory.Developer, new[] { "visual studio", "jetbrains", "pycharm", "intellij idea", "arduino",
                "python", "node.js", "cmake", "git bash", "git cmd", "git gui", "mingw", "esp-idf", "quartus",
                "unity", "unreal engine", "windows kits", "windows sdk", "gnu radio", "matlab", "polyspace",
                "altium", "gowin", "miniforge", "sysconfig", "national instruments", "嘉立创eda" }),
            (LauncherCategory.Productivity, new[] { "word", "excel", "powerpoint", "outlook", "onenote", "office",
                "microsoft edge", "chrome", "firefox", "pdfgear", "onedrive", "notion", "obsidian", "wechat",
                "wemeetapp", "weixin", "qq", "kimi", "deepseek", "夸克", "微信", "腾讯会议", "知网", "文献", "网盘" }),
            (LauncherCategory.Entertainment, new[] { "spotify", "vlc", "splayer", "media player", "kook",
                "netflix", "bilibili", "哔哩哔哩", "网易云音乐", "qq音乐" }),
            (LauncherCategory.Utilities, new[] { "7-zip", "winrar", "task manager", "taskmgr", "explorer", "windows tools",
                "administrative tools", "control panel", "command prompt", "powershell", "terminal", "virtualbox",
                "wireshark", "clash verge", "nvidia", "计算器", "设置", "任务管理器", "资源管理器", "远程" })
        };

        public static StartMenuApp[] SelectLaunchers(IEnumerable<StartMenuApp> candidates, IEnumerable<string> pinnedIds)
        {
            var pins = new HashSet<string>(pinnedIds, StringComparer.Ordinal);
            var selected = new List<StartMenuApp>();
            var launchKeys = new HashSet<(string path, string arguments)>();
            foreach (var app in candidates.OrderByDescending(app => pins.Contains(app.Shortcut.Id)))
            {
                var pinned = pins.Contains(app.Shortcut.Id);
                if (!pinned && !IsAppLauncher(app))
                {
                    continue;
                }
                var key = LaunchKey(app);
                if (launchKeys.Add(key) || pinned)
                {
                    selected.Add(app);
                }
            }
            return selected.ToArray();
        }

        internal static bool IsAppLauncher(StartMenuApp app)
        {
            if (string.IsNullOrEmpty(app.Executable))
            {
                return false;
            }

            var extension = Path.GetExtension(app.Executable);
            if (!extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) &&
                !extension.Equals(".bat", StringComparison.OrdinalIgnoreCase) &&
                !extension.Equals(".cmd", StringComparison.OrdinalIgnoreCase) &&
                !extension.Equals(".com", StringComparison.OrdinalIgnoreCase) &&
                !extension.Equals(".msc", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var name = app.Shortcut.DisplayName.Trim();
            var executable = Path.GetFileNameWithoutExtension(app.Executable);
            return !SupportLabel.IsMatch(name) && !SupportExecutable.IsMatch(executable) &&
                !(executable.Equals("setup", StringComparison.OrdinalIgnoreCase) &&
                    name.EndsWith(" Installer", StringComparison.OrdinalIgnoreCase));
        }

        private static (string path, string arguments) LaunchKey(StartMenuApp app)
        {
            var executable = app.Executable;
            if (string.IsNullOrEmpty(executable))
            {
                return (app.Shortcut.Target.ToUpperInvariant(), string.Empty);
            }

            // The Start menu installs two launchers for the same Voicemeeter application.
            if (Path.GetFileName(executable).Equals("voicemeeter_x64.exe", StringComparison.OrdinalIgnoreCase))
            {
                executable = Path.Combine(Path.GetDirectoryName(executable), "voicemeeter.exe");
            }
            return (executable.ToUpperInvariant(), app.Arguments.Trim());
        }

        public static LauncherCategory Categorize(ShortcutDefinition shortcut, StartMenuApp app)
        {
            if (shortcut.Category != LauncherCategory.Automatic && Enum.IsDefined(typeof(LauncherCategory), shortcut.Category))
            {
                return shortcut.Category;
            }
            if (shortcut.Id == DefaultShortcuts.Shop || shortcut.Id == DefaultShortcuts.Tasks)
            {
                return LauncherCategory.Utilities;
            }
            var displayName = CategoryVersion.Replace(shortcut.DisplayName ?? string.Empty, string.Empty);
            var executable = app == null ? string.Empty : Path.GetFileNameWithoutExtension(app.Executable);
            foreach (var (category, terms) in Categories)
            {
                if (terms.Any(term => MatchesTerm(displayName, term) || MatchesTerm(executable, term) ||
                    (app != null && (MatchesTerm(app.Group, term)))))
                {
                    return category;
                }
            }
            return LauncherCategory.Other;
        }

        private static bool MatchesTerm(string value, string term)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }
            if (term[0] > 127)
            {
                return value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
            }

            for (var start = 0; start < value.Length;)
            {
                var match = value.IndexOf(term, start, StringComparison.OrdinalIgnoreCase);
                if (match < 0)
                {
                    return false;
                }
                var end = match + term.Length;
                if ((match == 0 || !char.IsLetterOrDigit(value[match - 1])) &&
                    (end == value.Length || !char.IsLetterOrDigit(value[end])))
                {
                    return true;
                }
                start = end;
            }
            return false;
        }
    }
}

