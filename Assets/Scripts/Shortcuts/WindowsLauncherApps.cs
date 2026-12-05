using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using UnityEngine;

namespace PGRDesktop.Shortcuts
{
    internal static class WindowsLauncherApps
    {
        public const int IconSize = 48;

        public static StartMenuApp[] Discover(string[] pinnedIds)
        {
            var initialized = CoInitializeEx(IntPtr.Zero, 2) >= 0;
            try
            {
                var candidates = new List<StartMenuApp>();
                var pinned = new HashSet<string>(pinnedIds, StringComparer.Ordinal);
                var target = new StringBuilder(32768);
                var arguments = new StringBuilder(32768);
                foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
                {
                    var root = Environment.GetFolderPath(folder);
                    if (!string.IsNullOrEmpty(root))
                    {
                        ReadFolder(root, string.Empty, candidates, pinned, target, arguments);
                    }
                }
                return WindowsLauncherCatalog.SelectLaunchers(candidates, pinned);
            }
            finally
            {
                if (initialized)
                {
                    CoUninitialize();
                }
            }
        }

        private static void ReadFolder(string folder, string group, List<StartMenuApp> candidates, HashSet<string> pinned,
            StringBuilder target, StringBuilder arguments)
        {
            try
            {
                foreach (var path in Directory.EnumerateFiles(folder, "*.lnk"))
                {
                    var app = ReadLink(path, group, target, arguments);
                    if (app != null && File.Exists(app.Executable))
                    {
                        candidates.Add(app);
                    }
                    else if (pinned.Contains("start:" + path.ToUpperInvariant()))
                    {
                        candidates.Add(app ?? new StartMenuApp(path, string.Empty, string.Empty, group));
                    }
                }

                foreach (var child in Directory.EnumerateDirectories(folder))
                {
                    if ((File.GetAttributes(child) & FileAttributes.ReparsePoint) == 0)
                    {
                        ReadFolder(child, Path.Combine(group, Path.GetFileName(child)), candidates, pinned, target, arguments);
                    }
                }
            }
            catch (IOException)
            {
                // A Start menu folder may disappear during an install or uninstall.
            }
            catch (UnauthorizedAccessException)
            {
                // Continue with the other readable folders.
            }
        }

        private static StartMenuApp ReadLink(string path, string group, StringBuilder target, StringBuilder arguments)
        {
            object shellLink = null;
            try
            {
                shellLink = new ShellLink();
                ((IPersistFile)shellLink).Load(path, 0);
                var link = (IShellLinkW)shellLink;
                target.Clear();
                arguments.Clear();
                link.GetPath(target, target.Capacity, IntPtr.Zero, 0);
                if (target.Length == 0 || !WindowsShortcutExecutor.TryGetLocalPath(target.ToString(), out var executable))
                {
                    return null;
                }
                link.GetArguments(arguments, arguments.Capacity);
                return new StartMenuApp(path, executable, arguments.ToString(), group);
            }
            catch (COMException)
            {
                // Ignore unreadable links and continue scanning.
                return null;
            }
            finally
            {
                if (shellLink != null)
                {
                    Marshal.ReleaseComObject(shellLink);
                }
            }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        private class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int capacity, IntPtr findData, uint flags);
            void GetIDList(out IntPtr item);
            void SetIDList(IntPtr item);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder description, int capacity);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int capacity);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int capacity);
        }

        public static Color32[] ReadIcon(string path)
        {
            var initialized = CoInitializeEx(IntPtr.Zero, 2) >= 0;
            try
            {
                return ReadShellIcon(path);
            }
            finally
            {
                if (initialized)
                {
                    CoUninitialize();
                }
            }
        }

        private static Color32[] ReadShellIcon(string path)
        {
            const uint systemIconIndex = 0x4000;
            var imageList = SHGetFileInfo(path, 0, out var info, (uint)Marshal.SizeOf<ShellFileInfo>(), systemIconIndex);
            if (imageList == IntPtr.Zero)
            {
                return null;
            }
            const int iconIndexMask = 0x00ffffff;
            var index = info.IconIndex & iconIndexMask;
            var icon = IntPtr.Zero;
            var listId = typeof(IShellImageList).GUID;
            if (SHGetImageList(2, ref listId, out var large) >= 0 && large != null)
            {
                try
                {
                    large.GetIcon(index, 0, out icon);
                }
                finally
                {
                    Marshal.ReleaseComObject(large);
                }
            }
            if (icon == IntPtr.Zero)
            {
                icon = ImageList_GetIcon(imageList, index, 0);
            }
            if (icon == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                return RasterizeIcon(icon);
            }
            finally
            {
                DestroyIcon(icon);
            }
        }

        private static Color32[] RasterizeIcon(IntPtr icon)
        {
            const int bytesPerPixel = 4;
            var byteCount = IconSize * IconSize * bytesPerPixel;
            var header = new BitmapHeader
            {
                Size = (uint)Marshal.SizeOf<BitmapHeader>(),
                Width = IconSize,
                Height = IconSize,
                Planes = 1,
                BitCount = 32
            };
            var dc = CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero)
            {
                return null;
            }
            var bitmap = CreateDIBSection(dc, ref header, 0, out var bits, IntPtr.Zero, 0);
            if (bitmap == IntPtr.Zero)
            {
                DeleteDC(dc);
                return null;
            }
            var previous = SelectObject(dc, bitmap);
            try
            {
                const uint drawIcon = 3;
                var black = new byte[byteCount];
                Marshal.Copy(black, 0, bits, byteCount);
                if (!DrawIconEx(dc, 0, 0, icon, IconSize, IconSize, 0, IntPtr.Zero, drawIcon))
                {
                    return null;
                }
                GdiFlush();
                Marshal.Copy(bits, black, 0, byteCount);

                // Drawing on black and white also recovers the alpha of older mask-based icons.
                var white = new byte[byteCount];
                Array.Fill(white, (byte)255);
                Marshal.Copy(white, 0, bits, byteCount);
                DrawIconEx(dc, 0, 0, icon, IconSize, IconSize, 0, IntPtr.Zero, drawIcon);
                GdiFlush();
                Marshal.Copy(bits, white, 0, byteCount);

                var pixels = new Color32[IconSize * IconSize];
                for (var index = 0; index < pixels.Length; index++)
                {
                    var offset = index * bytesPerPixel;
                    var alpha = 255 - Math.Max(0, white[offset + 2] - black[offset + 2]);
                    if (alpha > 0)
                    {
                        pixels[index] = new Color32(
                            (byte)Math.Min(255, black[offset + 2] * 255 / alpha),
                            (byte)Math.Min(255, black[offset + 1] * 255 / alpha),
                            (byte)Math.Min(255, black[offset] * 255 / alpha), (byte)alpha);
                    }
                }
                return pixels;
            }
            finally
            {
                SelectObject(dc, previous);
                DeleteObject(bitmap);
                DeleteDC(dc);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShellFileInfo
        {
            public IntPtr Icon;
            public int IconIndex;
            public uint Attributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapHeader
        {
            public uint Size;
            public int Width;
            public int Height;
            public ushort Planes;
            public ushort BitCount;
            public uint Compression;
            public uint SizeImage;
            public int XPelsPerMeter;
            public int YPelsPerMeter;
            public uint ColorsUsed;
            public uint ColorsImportant;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string path, uint attributes, out ShellFileInfo info, uint size, uint flags);

        [DllImport("shell32.dll")]
        private static extern int SHGetImageList(int size, ref Guid id, out IShellImageList list);

        [ComImport, Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellImageList
        {
            void Add(IntPtr image, IntPtr mask, out int index);
            void ReplaceIcon(int index, IntPtr icon, out int result);
            void SetOverlayImage(int image, int overlay);
            void Replace(int index, IntPtr image, IntPtr mask);
            void AddMasked(IntPtr image, uint mask, out int index);
            void Draw(IntPtr parameters);
            void Remove(int index);
            [PreserveSig] int GetIcon(int index, uint flags, out IntPtr icon);
        }

        [DllImport("comctl32.dll")]
        private static extern IntPtr ImageList_GetIcon(IntPtr imageList, int index, uint flags);

        [DllImport("ole32.dll")]
        private static extern int CoInitializeEx(IntPtr reserved, uint apartment);

        [DllImport("ole32.dll")]
        private static extern void CoUninitialize();

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr dc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader header, uint usage, out IntPtr bits,
            IntPtr section, uint offset);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr dc, IntPtr value);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr value);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr dc);

        [DllImport("gdi32.dll")]
        private static extern bool GdiFlush();

        [DllImport("user32.dll")]
        private static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int width, int height,
            uint frame, IntPtr background, uint flags);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr icon);
    }
}

