using System;
using System.Diagnostics;
using System.IO;

namespace PGRDesktop.Shortcuts
{
    /// <summary>
    /// Turns a <see cref="ShortcutDefinition"/> into a validated Windows launch. Local targets are
    /// checked before launching, web targets must be http/https, and arguments are passed verbatim
    /// through ProcessStartInfo (no command interpreter is involved).
    /// </summary>
    public sealed class WindowsShortcutExecutor : IShortcutExecutor
    {
        private readonly IProcessLauncher launcher;

        public WindowsShortcutExecutor(IProcessLauncher launcher)
        {
            this.launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        }

        public static WindowsShortcutExecutor CreateDefault()
        {
            return new WindowsShortcutExecutor(new ShellProcessLauncher());
        }

        public ShortcutResult Execute(ShortcutDefinition value)
        {
            if (value == null)
            {
                return ShortcutResult.Fail("入口不可用");
            }

            if (!value.Enabled)
            {
                return ShortcutResult.Fail("入口已禁用");
            }

            if (!value.HasTarget())
            {
                return ShortcutResult.Fail("尚未配置目标");
            }

            var target = value.Target.Trim();
            switch (value.ActionType)
            {
                case ShortcutActionType.Application:
                case ShortcutActionType.File:
                case ShortcutActionType.Folder:
                    return LaunchLocal(target, value);

                case ShortcutActionType.Web:
                    if (!Uri.TryCreate(target, UriKind.Absolute, out var uri) ||
                        (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    {
                        return ShortcutResult.Fail("只支持 http/https 链接");
                    }

                    return Launch(uri.AbsoluteUri, string.Empty);

                case ShortcutActionType.Internal:
                    return ShortcutResult.Fail("内部页面由主界面处理");

                default:
                    return ShortcutResult.Fail("未知的入口类型");
            }
        }

        private ShortcutResult LaunchLocal(string target, ShortcutDefinition value)
        {
            if (!TryGetLocalPath(target, out target))
            {
                return ShortcutResult.Fail("目标路径无效");
            }

            var name = Path.GetFileName(target.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            switch (value.ActionType)
            {
                case ShortcutActionType.Application:
                    if (!File.Exists(target))
                    {
                        return ShortcutResult.Fail("找不到应用：" + name);
                    }
                    var isLink = string.Equals(Path.GetExtension(target), ".lnk", StringComparison.OrdinalIgnoreCase);
                    return Launch(target, value.Arguments, isLink ? null : Path.GetDirectoryName(target));
                case ShortcutActionType.Folder:
                    return Directory.Exists(target)
                        ? Launch(target, string.Empty)
                        : ShortcutResult.Fail("找不到文件夹：" + name);
                default:
                    return File.Exists(target) ? Launch(target, string.Empty) : ShortcutResult.Fail("找不到文件：" + name);
            }
        }

        internal static bool TryGetLocalPath(string target, out string path)
        {
            target = target.Trim();
            if (target.Length >= 2 && target[0] == '"' && target[target.Length - 1] == '"')
            {
                target = target.Substring(1, target.Length - 2);
            }
            try
            {
                path = Path.GetFullPath(Environment.ExpandEnvironmentVariables(target));
                return true;
            }
            catch (Exception exception) when (exception is ArgumentException || exception is NotSupportedException ||
                exception is IOException)
            {
                path = null;
                return false;
            }
        }

        private ShortcutResult Launch(string fileName, string arguments, string workingDirectory = null)
        {
            var info = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments ?? string.Empty,
                WorkingDirectory = workingDirectory ?? string.Empty,
                UseShellExecute = true
            };

            try
            {
                if (!launcher.Start(info))
                {
                    return ShortcutResult.Fail("启动失败：" + Path.GetFileName(fileName));
                }

                return ShortcutResult.Ok();
            }
            catch (Exception exception)
            {
                return ShortcutResult.Fail("启动失败：" + exception.Message);
            }
        }
    }
}
