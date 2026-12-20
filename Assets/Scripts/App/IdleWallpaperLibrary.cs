using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using PGRDesktop.Settings;
using UnityEngine;

namespace PGRDesktop.App
{
    internal enum IdleWallpaperKind { BuiltIn, Image, Video, Scene }

    internal sealed class IdleWallpaperItem
    {
        public string Id { get; }
        public string Title { get; }
        public string Path { get; }
        public IdleWallpaperKind Kind { get; }
        public bool Workshop { get; }
        public string Preview { get; }

        public IdleWallpaperItem(string id, string title, string path, IdleWallpaperKind kind,
            bool workshop = false, string preview = null)
        {
            Id = id;
            Title = title;
            Path = path;
            Kind = kind;
            Workshop = workshop;
            Preview = preview;
        }

        public bool Selected(IdleWallpaperSettings settings) => Workshop
            ? settings.WorkshopSelection.Contains(Id, StringComparer.OrdinalIgnoreCase)
            : !settings.DisabledImages.Contains(Id, StringComparer.OrdinalIgnoreCase);
    }

    internal sealed class IdleWallpaperLibrary
    {
        internal static readonly IdleWallpaperItem[] BuiltIns =
        {
            new IdleWallpaperItem("art:chaos", "混沌", "IdleWallpapers/chaos", IdleWallpaperKind.BuiltIn),
            new IdleWallpaperItem("art:evernight", "永夜曙光", "IdleWallpapers/evernight", IdleWallpaperKind.BuiltIn),
            new IdleWallpaperItem("art:yearning", "向往", "IdleWallpapers/yearning", IdleWallpaperKind.BuiltIn),
            new IdleWallpaperItem("art:daybreak", "辉晓", "IdleWallpapers/daybreak", IdleWallpaperKind.BuiltIn),
            new IdleWallpaperItem("art:smile", "笑脸", "IdleWallpapers/smile", IdleWallpaperKind.BuiltIn)
        };

        public string EngineExecutable { get; private set; }
        public List<IdleWallpaperItem> Workshop { get; } = new List<IdleWallpaperItem>();

        public IEnumerable<IdleWallpaperItem> Entries(IdleWallpaperSettings settings) => BuiltIns
            .Concat(settings.LocalFiles.Where(path => TryLocal(path, out _))
                .Select(path => new IdleWallpaperItem("local:" + path, System.IO.Path.GetFileNameWithoutExtension(path),
                    path, TryLocal(path, out var kind) ? kind : IdleWallpaperKind.Image)))
            .Concat(Workshop);

        public static bool TryLocal(string file, out IdleWallpaperKind kind)
        {
            kind = IdleWallpaperKind.Image;
            try
            {
                switch (Path.GetExtension(file)?.ToLowerInvariant())
                {
                    case ".mp4":
                    case ".webm":
                        kind = IdleWallpaperKind.Video;
                        return true;
                    case ".png":
                    case ".jpg":
                    case ".jpeg":
                        return true;
                    default:
                        return false;
                }
            }
            catch (ArgumentException) { return false; }
        }

        public static string[] SteamLibraries(string steamRoot, string vdf)
        {
            var paths = new[] { steamRoot }.Concat(Regex.Matches(vdf ?? string.Empty,
                "\"path\"\\s*\"((?:\\\\.|[^\"\\\\])*)\"", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1))
                .Cast<Match>().Select(match => match.Groups[1].Value.Replace("\\\\", "\\")));
            return paths.Where(path => !string.IsNullOrWhiteSpace(path) && Path.IsPathRooted(path))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        public static IdleWallpaperLibrary Discover()
        {
            var result = new IdleWallpaperLibrary();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            var steam = RegistryString(unchecked((int)0x80000001), @"Software\Valve\Steam", "SteamPath");
            steam ??= RegistryString(unchecked((int)0x80000002), @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath");
            if (string.IsNullOrEmpty(steam)) return result;
            steam = Path.GetFullPath(steam);
            var index = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            var roots = SteamLibraries(steam, File.Exists(index) ? File.ReadAllText(index) : null);
            foreach (var root in roots)
            {
                var install = Path.Combine(root, "steamapps", "common", "wallpaper_engine");
                foreach (var exe in new[] { "wallpaper64.exe", "wallpaper32.exe" })
                {
                    var path = Path.Combine(install, exe);
                    if (result.EngineExecutable == null && File.Exists(path))
                        result.EngineExecutable = path;
                }
                result.ReadProjects(Path.Combine(root, "steamapps", "workshop", "content", "431960"));
                result.ReadProjects(Path.Combine(install, "projects", "myprojects"), "project:");
                result.ReadProjects(Path.Combine(install, "projects", "defaultprojects"), "default:");
                result.ReadProjects(Path.Combine(install, "projects", "431960"));
                result.ReadProjects(Path.Combine(install, "projects", "backup"), "backup:");
            }
#endif
            result.Workshop.Sort((a, b) => StringComparer.CurrentCultureIgnoreCase.Compare(a.Title, b.Title));
            return result;
        }

        internal void ReadProjects(string directory, string prefix = "")
        {
            if (!Directory.Exists(directory)) return;
            foreach (var folder in Directory.EnumerateDirectories(directory))
            {
                try
                {
                    var project = Path.Combine(folder, "project.json");
                    if (!File.Exists(project) || new FileInfo(project).Length > 1024 * 1024) continue;
                    var meta = JsonUtility.FromJson<Project>(File.ReadAllText(project));
                    if (meta == null) continue;
                    var media = ChildFile(folder, meta.file);
                    if (media == null && string.Equals(meta.type, "scene", StringComparison.OrdinalIgnoreCase))
                        media = ChildFile(folder, "scene.pkg");
                    if (media == null) continue;
                    var preview = ChildFile(folder, meta.preview);
                    var kind = IdleWallpaperKind.Scene;
                    if (string.Equals(meta.type, "video", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryLocal(media, out kind) || kind != IdleWallpaperKind.Video) continue;
                    }
                    else if (!string.Equals(meta.type, "scene", StringComparison.OrdinalIgnoreCase) ||
                             !Path.GetExtension(media).Equals(".pkg", StringComparison.OrdinalIgnoreCase) &&
                             !Path.GetFileName(media).Equals("scene.json", StringComparison.OrdinalIgnoreCase))
                    {
                        // Never launch Workshop executables or HTML projects as an idle screen.
                        continue;
                    }
                    var key = "steam:" + prefix + Path.GetFileName(folder);
                    if (Workshop.Any(item => item.Id == key)) continue;
                    var title = string.IsNullOrWhiteSpace(meta.title) ? Path.GetFileName(folder)
                        : meta.title.Replace("\r", " ").Replace("\n", " ").Trim();
                    Workshop.Add(new IdleWallpaperItem(key, title, kind == IdleWallpaperKind.Video ? media : project,
                        kind, workshop: true, preview));
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
                {
                    // Broken/unsubscribed entries are optional and must not stop wallpaper discovery.
                }
            }
        }

        private static string ChildFile(string folder, string relative)
        {
            if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative)) return null;
            var root = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;
            var candidate = Path.GetFullPath(Path.Combine(root, relative));
            return candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(candidate) ? candidate : null;
        }

        [Serializable]
        private sealed class Project
        {
            public string file = null;
            public string preview = null;
            public string title = null;
            public string type = null;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private static string RegistryString(int hive, string subKey, string name)
        {
            var value = new StringBuilder(2048);
            var bytes = (uint)value.Capacity * 2;
            return RegGetValue(new IntPtr(hive), subKey, name, 2, IntPtr.Zero, value, ref bytes) == 0
                ? value.ToString() : null;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegGetValue(IntPtr key, string subKey, string value, uint flags,
            IntPtr type, StringBuilder data, ref uint bytes);
#endif
    }
}
