using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class SetupLauncher
{
    [STAThread]
    private static int Main(string[] arguments)
    {
        string scratch = null;
        string installer = null;
        try
        {
            scratch = CreateWorkingDirectory();
            installer = Path.Combine(scratch, "PGR_Desktop_Setup.exe");
            using (var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("PGRDesktop.Setup"))
            using (var output = new FileStream(installer, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                payload.CopyTo(output);

            string forwardedArguments = OriginalArguments();
            forwardedArguments += " /SETUPFOLDER=\"" + Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) + "\"";
            var start = new ProcessStartInfo(installer, forwardedArguments)
            {
                UseShellExecute = false,
                WorkingDirectory = Environment.CurrentDirectory
            };
            start.EnvironmentVariables["TEMP"] = scratch;
            start.EnvironmentVariables["TMP"] = scratch;
            using (var setup = Process.Start(start))
            {
                setup.WaitForExit();
                return setup.ExitCode;
            }
        }
        catch (Exception error)
        {
            if (!(error is IOException || error is UnauthorizedAccessException || error is Win32Exception)) throw;
            if (!Array.Exists(arguments, option => string.Equals(option, "/SILENT", StringComparison.OrdinalIgnoreCase) ||
                                                    string.Equals(option, "/VERYSILENT", StringComparison.OrdinalIgnoreCase)))
                MessageBox.Show("无法启动 PGR Desktop 安装程序。请检查当前账户是否有可写的目录及足够的磁盘空间。\n\n" + error.Message,
                    "PGR Desktop 安装", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        finally
        {
            try
            {
                if (installer != null) File.Delete(installer);
                if (scratch != null) Directory.Delete(scratch);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static string CreateWorkingDirectory()
    {
        var candidates = new[] { Path.GetTempPath(), AppDomain.CurrentDomain.BaseDirectory,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) };
        Exception lastError = null;
        var tried = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string root in candidates)
        {
            if (String.IsNullOrEmpty(root) || !tried.Add(root.TrimEnd(Path.DirectorySeparatorChar))) continue;
            try
            {
                if (Directory.Exists(root))
                    return Directory.CreateDirectory(Path.Combine(root, "PGRSetup-" + Guid.NewGuid().ToString("N"))).FullName;
            }
            catch (Exception error)
            {
                if (!(error is IOException || error is UnauthorizedAccessException)) throw;
                lastError = error;
            }
        }
        throw new IOException("无法为安装程序建立临时目录。", lastError);
    }

    private static string OriginalArguments()
    {
        string commandLine = Environment.CommandLine.TrimStart();
        int end = commandLine.StartsWith("\"", StringComparison.Ordinal)
            ? commandLine.IndexOf('"', 1) : commandLine.IndexOfAny(new[] { ' ', '\t' });
        return end < 0 ? String.Empty : commandLine.Substring(end + 1).TrimStart();
    }
}
