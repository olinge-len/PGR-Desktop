using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Xml.Linq;

namespace PGRDesktop.Shortcuts
{
    internal static class WindowsWifiNetworks
    {
        private const uint AccessDenied = 5;
        private const uint RadioOff = 2150899714; // ERROR_NDIS_DOT11_POWER_STATE_INVALID
        private const uint Infrastructure = 1;
        private const uint AnyBss = 3;
        private static readonly XNamespace ProfileNamespace = "http://www.microsoft.com/networking/WLAN/profile/v1";

        internal sealed class Network
        {
            public Guid Adapter;
            public string Name;
            public string Profile;
            public byte[] Ssid;
            public bool Connected;
            public bool Connectable;
            public bool Secured;
            public uint Auth;
            public uint Cipher;
            public uint BssType;
            public int? Signal;

            public bool CanConnect => Connected || !string.IsNullOrEmpty(Profile) ||
                (Connectable && BssType == Infrastructure && Ssid.Length != 0 && Authentication(this) != null);
            public bool NeedsPassword => string.IsNullOrEmpty(Profile) && Secured;
        }

        internal sealed class NetworkList
        {
            public Network[] Items = Array.Empty<Network>();
            public bool NeedsLocation;
            public string Status;
        }

        internal static NetworkList Read(bool scan)
        {
            if (WlanOpenHandle(2, IntPtr.Zero, out _, out var handle) != 0)
                return new NetworkList { Status = "Windows 无线网络服务不可用" };
            try
            {
                var adapters = ReadAdapters(handle);
                if (adapters.Length == 0) return new NetworkList { Status = "未找到 Wi-Fi 适配器" };
                var requested = false;
                if (scan)
                {
                    foreach (var id in adapters)
                    {
                        var adapter = id;
                        requested |= WlanScan(handle, ref adapter, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) == 0;
                    }
                    if (requested) Thread.Sleep(1800);
                }
                var result = new NetworkList();
                var networks = new List<Network>();
                var ready = false;
                var off = false;
                foreach (var id in adapters)
                {
                    var adapter = id;
                    var code = WlanGetAvailableNetworkList(handle, ref adapter, 0, IntPtr.Zero, out var list);
                    if (code == 0)
                    {
                        ready = true;
                        try
                        {
                            foreach (var item in ReadList<AvailableNetwork>(list))
                            {
                                var bytes = item.Ssid.Bytes.Take((int)Math.Min(item.Ssid.Length, 32u)).ToArray();
                                if (bytes.Length == 0 && string.IsNullOrEmpty(item.Profile)) continue;
                                var name = bytes.Length > 0 ? Encoding.UTF8.GetString(bytes) : item.Profile;
                                networks.Add(new Network
                                {
                                    Adapter = adapter, Name = name, Profile = item.Profile, Ssid = bytes,
                                    Connected = (item.Flags & 1) != 0, Connectable = item.Connectable != 0,
                                    Secured = item.Secured != 0, Auth = item.Auth, Cipher = item.Cipher,
                                    BssType = item.BssType, Signal = (int)item.Signal
                                });
                            }
                        }
                        finally { WlanFreeMemory(list); }
                    }
                    else
                    {
                        result.NeedsLocation |= code == AccessDenied;
                        off |= code == RadioOff;
                        if (code == AccessDenied)
                        {
                            networks.AddRange(ReadProfiles(handle, adapter));
                        }
                    }
                }
                result.Items = networks.OrderByDescending(item => item.Connected)
                    .ThenByDescending(item => item.Signal ?? -1).ThenBy(item => item.Name)
                    .GroupBy(item => (item.Name, item.Secured, item.Auth))
                    .Select(group => group.FirstOrDefault(item => item.Connected) ??
                        group.FirstOrDefault(item => !string.IsNullOrEmpty(item.Profile)) ?? group.First())
                    .ToArray();
                if (result.NeedsLocation) result.Status = "Windows 需要位置权限才能显示附近网络";
                else if (!ready) result.Status = off ? "Wi-Fi 已关闭，请先开启" : "无法读取附近的 Wi-Fi";
                else if (result.Items.Length == 0) result.Status = "未找到附近网络";
                return result;
            }
            finally { WlanCloseHandle(handle, IntPtr.Zero); }
        }

        private static IEnumerable<Network> ReadProfiles(IntPtr handle, Guid adapter)
        {
            if (WlanGetProfileList(handle, ref adapter, IntPtr.Zero, out var list) != 0)
                return Array.Empty<Network>();
            try
            {
                return ReadList<ProfileInfo>(list).Where(item => !string.IsNullOrEmpty(item.Name))
                    .Select(item => new Network { Adapter = adapter, Name = item.Name, Profile = item.Name }).ToArray();
            }
            finally { WlanFreeMemory(list); }
        }

        internal static bool IsValidPassword(Network network, string password)
        {
            if (!network.NeedsPassword) return true;
            return (password.Length >= 8 && password.Length <= 63 && password.All(c => c >= ' ' && c <= '~')) ||
                (network.Auth != 9 && password.Length == 64 && password.All(Uri.IsHexDigit));
        }

        internal static string Connect(Network network, string password)
        {
            if (!network.CanConnect || !IsValidPassword(network, password)) return "网络或密码格式不受支持";
            if (WlanOpenHandle(2, IntPtr.Zero, out _, out var handle) != 0) return "Windows 无线网络服务不可用";
            try
            {
                var saved = !string.IsNullOrEmpty(network.Profile);
                var profileName = saved ? network.Profile : "PGR-" + BitConverter.ToString(network.Ssid).Replace("-", string.Empty);
                var adapter = network.Adapter;
                var parameters = new ConnectionParameters
                {
                    Mode = saved ? 0u : 1u,
                    Profile = saved ? network.Profile : BuildProfile(network, profileName, password),
                    BssType = saved ? AnyBss : Infrastructure
                };
                var code = WlanConnect(handle, ref adapter, ref parameters, IntPtr.Zero);
                if (code == AccessDenied) return "Windows 拒绝了连接请求，请检查权限或在系统面板连接";
                if (code != 0) return "Windows 无法启动连接";
                for (var attempt = 0; attempt < 12; attempt++)
                {
                    Thread.Sleep(500);
                    var query = WlanQueryInterface(handle, ref adapter, 7, IntPtr.Zero, out _, out var connection, out _);
                    if (query == AccessDenied) break;
                    if (query != 0) continue;
                    try
                    {
                        var current = Marshal.PtrToStructure<ConnectionInfo>(connection);
                        if (current.State == 1 && current.Profile == profileName)
                            return "已连接";
                    }
                    finally { WlanFreeMemory(connection); }
                }
                return "已请求连接，等待 Windows 确认";
            }
            finally { WlanCloseHandle(handle, IntPtr.Zero); }
        }

        private static string Authentication(Network network)
        {
            if (!network.Secured) return "open";
            if (network.Cipher != 2 && network.Cipher != 4) return null;
            switch (network.Auth)
            {
                case 4: return "WPAPSK";
                case 7: return "WPA2PSK";
                case 9: return network.Cipher == 4 ? "WPA3SAE" : null;
                default: return null;
            }
        }

        private static string BuildProfile(Network network, string profileName, string password)
        {
            var ns = ProfileNamespace;
            var security = new XElement(ns + "security",
                new XElement(ns + "authEncryption",
                    new XElement(ns + "authentication", Authentication(network)),
                    new XElement(ns + "encryption", !network.Secured ? "none" : network.Cipher == 2 ? "TKIP" : "AES"),
                    new XElement(ns + "useOneX", "false")));
            if (network.Secured)
            {
                security.Add(new XElement(ns + "sharedKey",
                    new XElement(ns + "keyType", password.Length == 64 ? "networkKey" : "passPhrase"),
                    new XElement(ns + "protected", "false"),
                    new XElement(ns + "keyMaterial", password)));
            }
            // The native API receives a temporary profile. Credentials never go through the shell or disk.
            return new XElement(ns + "WLANProfile",
                new XElement(ns + "name", profileName),
                new XElement(ns + "SSIDConfig", new XElement(ns + "SSID",
                    new XElement(ns + "hex", BitConverter.ToString(network.Ssid).Replace("-", string.Empty)))),
                new XElement(ns + "connectionType", "ESS"),
                new XElement(ns + "connectionMode", "manual"),
                new XElement(ns + "MSM", security)).ToString(SaveOptions.DisableFormatting);
        }

        private static Guid[] ReadAdapters(IntPtr handle)
        {
            if (WlanEnumInterfaces(handle, IntPtr.Zero, out var list) != 0) return Array.Empty<Guid>();
            try { return ReadList<InterfaceInfo>(list).Select(item => item.Id).ToArray(); }
            finally { WlanFreeMemory(list); }
        }

        private static IEnumerable<T> ReadList<T>(IntPtr list) where T : struct
        {
            var count = Marshal.ReadInt32(list);
            var stride = Marshal.SizeOf<T>();
            var item = IntPtr.Add(list, 8);
            for (var i = 0; i < count; i++, item = IntPtr.Add(item, stride))
                yield return Marshal.PtrToStructure<T>(item);
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct InterfaceInfo
        {
            public Guid Id;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Description;
            public uint State;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Dot11Ssid
        {
            public uint Length;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Bytes;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct AvailableNetwork
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Profile;
            public Dot11Ssid Ssid;
            public uint BssType, BssidCount, Connectable, Reason, PhyCount;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)] public uint[] PhyTypes;
            public uint MorePhyTypes, Signal, Secured, Auth, Cipher, Flags, Reserved;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProfileInfo
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Name;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ConnectionParameters
        {
            public uint Mode;
            [MarshalAs(UnmanagedType.LPWStr)] public string Profile;
            public IntPtr Ssid, BssidList;
            public uint BssType, Flags;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ConnectionInfo
        {
            public uint State, Mode;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Profile;
        }

        [DllImport("wlanapi.dll")] private static extern uint WlanOpenHandle(uint version, IntPtr reserved, out uint negotiated, out IntPtr handle);
        [DllImport("wlanapi.dll")] private static extern uint WlanCloseHandle(IntPtr handle, IntPtr reserved);
        [DllImport("wlanapi.dll")] private static extern void WlanFreeMemory(IntPtr buffer);
        [DllImport("wlanapi.dll")] private static extern uint WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);
        [DllImport("wlanapi.dll")] private static extern uint WlanScan(IntPtr handle, ref Guid adapter, IntPtr ssid, IntPtr information, IntPtr reserved);
        [DllImport("wlanapi.dll")] private static extern uint WlanGetAvailableNetworkList(IntPtr handle, ref Guid adapter, uint flags, IntPtr reserved, out IntPtr list);
        [DllImport("wlanapi.dll")] private static extern uint WlanGetProfileList(IntPtr handle, ref Guid adapter, IntPtr reserved, out IntPtr list);
        [DllImport("wlanapi.dll")] private static extern uint WlanConnect(IntPtr handle, ref Guid adapter, ref ConnectionParameters parameters, IntPtr reserved);
        [DllImport("wlanapi.dll")] private static extern uint WlanQueryInterface(IntPtr handle, ref Guid adapter, uint opcode, IntPtr reserved, out uint size, out IntPtr data, out uint valueType);
    }
}
