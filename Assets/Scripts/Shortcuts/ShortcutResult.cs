using System;

namespace PGRDesktop.Shortcuts
{
    /// <summary>Outcome of activating a shortcut. Failures carry a message that is safe to show.</summary>
    public readonly struct ShortcutResult
    {
        public readonly bool Success;
        public readonly string Message;

        private ShortcutResult(bool success, string message)
        {
            Success = success;
            Message = message ?? string.Empty;
        }

        public static ShortcutResult Ok(string message = "")
        {
            return new ShortcutResult(true, message);
        }

        public static ShortcutResult Fail(string message)
        {
            return new ShortcutResult(false, message);
        }

        public override string ToString()
        {
            return Success ? "ok: " + Message : "failed: " + Message;
        }
    }

    /// <summary>Executes a home shortcut using Windows shell semantics.</summary>
    public interface IShortcutExecutor
    {
        ShortcutResult Execute(ShortcutDefinition value);
    }

    /// <summary>Seam over Process.Start so tests can assert the exact launch arguments.</summary>
    public interface IProcessLauncher
    {
        bool Start(System.Diagnostics.ProcessStartInfo startInfo);
    }
}
