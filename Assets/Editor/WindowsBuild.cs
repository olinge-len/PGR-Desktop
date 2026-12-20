using System;
using System.IO;
using System.Linq;
using PGRDesktop.App;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PGRDesktop
{
    /// <summary>
    /// Command line entry point for the Windows x64 player build:
    ///   -executeMethod PGRDesktop.Build.Windows -quit
    /// (Unity resolves the last segment as the method name, so the class is <c>Build</c>
    /// and the method is <c>Windows</c>.)
    /// </summary>
    public static partial class Build
    {
        public const string OutputDirectory = "artifacts/win64";
        public const string ExecutableName = "PGRDesktop.exe";
        private const string IconPath = "Assets/Content/Branding/PGRDesktopIcon.png";

        private static readonly string[] BuildScenes =
        {
            "Assets/Scenes/Home.unity"
        };

        public static void Windows() => BuildWindowsPlayer(Path.GetFullPath(OutputDirectory), BuildOptions.None);

        private static BuildReport BuildWindowsPlayer(string buildOutputDirectory, BuildOptions buildOptions)
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null)
                throw new BuildFailedException("Windows application icon is missing: " + IconPath);
            var sizes = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application);
            PlayerSettings.SetIcons(NamedBuildTarget.Standalone, sizes.Select(_ => icon).ToArray(), IconKind.Application);

            Directory.CreateDirectory(buildOutputDirectory);
            var miniDockFiles = new[] { "MiniDock.exe", "minidock_tap.dll", "LICENSE" };
            var miniDockSource = Path.GetFullPath("tools/PGRDesktop/MiniDock/bin");
            foreach (var file in miniDockFiles)
            {
                if (!File.Exists(Path.Combine(miniDockSource, file)))
                {
                    throw new UnityEditor.Build.BuildFailedException("MiniDock distribution is missing: " + file);
                }
            }

            foreach (var scene in BuildScenes)
            {
                if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), scene)))
                {
                    throw new UnityEditor.Build.BuildFailedException($"Required build scene is missing: {scene}");
                }
            }

            // lilToon restores the scene that was open before it scanned the build scenes.
            if (Application.isBatchMode && string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
            {
                EditorSceneManager.OpenScene(BuildScenes[0]);
            }

            var options = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = Path.Combine(buildOutputDirectory, ExecutableName),
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = buildOptions
            };

            Debug.Log($"[PGRDesktop] Building Windows x64 player to {options.locationPathName}");
            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;

            Debug.Log(
                $"[PGRDesktop] Build result={summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings} " +
                $"size={summary.totalSize} bytes duration={summary.totalTime}");

            if (summary.result != BuildResult.Succeeded)
            {
                throw new UnityEditor.Build.BuildFailedException(
                    $"Windows build failed: {summary.result} ({summary.totalErrors} errors)");
            }

            var executable = Path.Combine(buildOutputDirectory, ExecutableName);
            if (!File.Exists(executable))
            {
                throw new UnityEditor.Build.BuildFailedException(
                    $"Build reported success but {executable} does not exist.");
            }

            var miniDockDestination = Path.Combine(buildOutputDirectory, "PGRDesktop_Data", "MiniDock");
            Directory.CreateDirectory(miniDockDestination);
            foreach (var file in miniDockFiles)
            {
                File.Copy(Path.Combine(miniDockSource, file), Path.Combine(miniDockDestination, file), overwrite: true);
            }

            var panelSource = Path.GetFullPath("PGRPanel-修复版-20261209/PGRPanel-portable-20261122-2202");
            if (Directory.Exists(panelSource))
            {
                var panelDestination = Path.Combine(buildOutputDirectory, "PGRDesktop_Data", "PGRPanel");
                foreach (var sourceFile in Directory.GetFiles(panelSource, "*", SearchOption.AllDirectories))
                {
                    var relativePath = Path.GetRelativePath(panelSource, sourceFile);
                    var destinationFile = Path.Combine(panelDestination, relativePath);
                    Directory.CreateDirectory(Path.GetDirectoryName(destinationFile));
                    File.Copy(sourceFile, destinationFile, overwrite: true);
                }
            }

            WriteBuildInfo(executable, buildOutputDirectory, summary);
            return report;
        }

        private static void WriteBuildInfo(string executable, string outputDirectory, BuildSummary summary)
        {
            var size = new FileInfo(executable).Length;
            var info = new BuildInfo
            {
                product = PlayerSettings.productName,
                version = PlayerSettings.bundleVersion,
                channel = ReleaseInfo.Channel,
                author = ReleaseInfo.Author,
                target = "StandaloneWindows64",
                unityVersion = Application.unityVersion,
                builtAtUtc = DateTime.UtcNow.ToString("o"),
                result = summary.result.ToString(),
                executable = ExecutableName,
                executableBytes = size,
                totalTimeSeconds = Math.Round(summary.totalTime.TotalSeconds, 2)
            };

            File.WriteAllText(
                Path.Combine(outputDirectory, "build-info.json"),
                JsonUtility.ToJson(info, prettyPrint: true));
        }

        [Serializable]
        private sealed class BuildInfo
        {
            public string product;
            public string version;
            public string channel;
            public string author;
            public string target;
            public string unityVersion;
            public string builtAtUtc;
            public string result;
            public string executable;
            public long executableBytes;
            public double totalTimeSeconds;
        }
    }
}
