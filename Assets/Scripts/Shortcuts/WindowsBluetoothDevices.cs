using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace PGRDesktop.Shortcuts
{
    internal static partial class WindowsQuickSettings
    {
        private const string BluetoothWinRt = @"Add-Type -AssemblyName System.Runtime.WindowsRuntime
$info=[Windows.Devices.Enumeration.DeviceInformation,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
$kind=[Windows.Devices.Enumeration.DeviceInformationKind,Windows.Devices.Enumeration,ContentType=WindowsRuntime]::AssociationEndpoint
$asTask=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Length -eq 1
} | Select-Object -First 1
function Wait-Result($operation,[Type]$type,[int]$timeout) {
    $task=$asTask.MakeGenericMethod($type).Invoke($null,@($operation))
    if (!$task.Wait($timeout)) { throw 'The Bluetooth operation timed out.' }
    $task.Result
}
";
        private const string BluetoothRead = BluetoothWinRt + @"
$watcherType=[Windows.Devices.Enumeration.DeviceWatcher,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
$classic=[Windows.Devices.Bluetooth.BluetoothDevice,Windows.Devices.Bluetooth,ContentType=WindowsRuntime]
$le=[Windows.Devices.Bluetooth.BluetoothLEDevice,Windows.Devices.Bluetooth,ContentType=WindowsRuntime]
[string[]]$properties=@('System.Devices.Aep.IsConnected','System.Devices.Aep.ContainerId','System.Devices.ContainerId')
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
public sealed class PgrDeviceWatcher {
    private readonly Dictionary<string, object> devices = new Dictionary<string, object>();
    private static string IdOf<T>(T device) {
        return (string)typeof(T).GetProperty(""Id"").GetValue(device);
    }
    public void Added<TSender, TDevice>(TSender sender, TDevice device) {
        lock (devices) { devices[IdOf(device)] = device; }
    }
    public void Updated<TSender, TUpdate>(TSender sender, TUpdate update) {
        lock (devices) {
            object device;
            if (devices.TryGetValue(IdOf(update), out device)) {
                var deviceType = typeof(TSender).GetEvent(""Added"").EventHandlerType.GetGenericArguments()[1];
                deviceType.GetMethod(""Update"").Invoke(device, new object[] { update });
            }
        }
    }
    private Action Subscribe(object watcher, EventInfo evt) {
        var callback = GetType().GetMethod(evt.Name).MakeGenericMethod(evt.EventHandlerType.GetGenericArguments());
        var handler = Delegate.CreateDelegate(evt.EventHandlerType, this, callback);
        var token = evt.GetAddMethod().Invoke(watcher, new object[] { handler });
        return () => evt.GetRemoveMethod().Invoke(watcher, new[] { token });
    }
    public object[] Read(Type watcherType, object[] watchers, int milliseconds) {
        var unsubscribe = new List<Action>();
        var started = new List<object>();
        try {
            foreach (var watcher in watchers) {
                unsubscribe.Add(Subscribe(watcher, watcherType.GetEvent(""Added"")));
                unsubscribe.Add(Subscribe(watcher, watcherType.GetEvent(""Updated"")));
                watcherType.GetMethod(""Start"").Invoke(watcher, null);
                started.Add(watcher);
            }
            Thread.Sleep(milliseconds);
        } finally {
            foreach (var watcher in started) { watcherType.GetMethod(""Stop"").Invoke(watcher, null); }
            foreach (var detach in unsubscribe) { detach(); }
        }
        lock (devices) { return new List<object>(devices.Values).ToArray(); }
    }
}
'@
function Encode([string]$value) { [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($value)) }
$selectors=@($classic::GetDeviceSelectorFromPairingState($true),$le::GetDeviceSelectorFromPairingState($true))
$duration=1300
if ($discover) {
    $selectors+=@($classic::GetDeviceSelectorFromPairingState($false),$le::GetDeviceSelectorFromPairingState($false))
    $duration=7500
}
$watchers=@(foreach ($selector in $selectors) { $info::CreateWatcher($selector,$properties,$kind) })
$devices=(New-Object PgrDeviceWatcher).Read($watcherType,$watchers,$duration)
foreach ($device in $devices) {
    if ([string]::IsNullOrWhiteSpace($device.Name)) { continue }
    $values=@{}
    foreach ($property in $device.Properties) { $values[$property.Key]=$property.Value }
    $container=$values['System.Devices.Aep.ContainerId']
    if (!$container) { $container=$values['System.Devices.ContainerId'] }
    $connected=[int][bool]$values['System.Devices.Aep.IsConnected']
    (Encode $device.Id) + '|' + (Encode $device.Name) + '|' + $container + '|' + $connected + '|' +
        [int]$device.Pairing.IsPaired + '|' + [int]$device.Pairing.CanPair
}
";
        private static readonly Guid BluetoothAudioProperty = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");
        private static readonly Guid ContainerProperty = new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C");

        internal sealed class BluetoothDevice
        {
            public string Id, Name, AudioTarget;
            public Guid Container;
            public bool Connected, Paired, CanPair;
        }

        internal static BluetoothDevice[] ReadBluetoothDevices(bool scan = false)
        {
            var output = RunHidden((scan ? "$discover=$true; " : "$discover=$false; ") + BluetoothRead, 17500);
            if (output == null) return null;
            var devices = new List<BluetoothDevice>();
            foreach (var line in output.Split('\n'))
            {
                var fields = line.Trim().Split('|');
                if (fields.Length != 6) continue;
                try
                {
                    Guid.TryParse(fields[2], out var container);
                    devices.Add(new BluetoothDevice
                    {
                        Id = Encoding.UTF8.GetString(Convert.FromBase64String(fields[0])),
                        Name = Encoding.UTF8.GetString(Convert.FromBase64String(fields[1])),
                        Container = container, Connected = fields[3] == "1", Paired = fields[4] == "1", CanPair = fields[5] == "1"
                    });
                }
                catch (FormatException) { continue; }
            }
            var audio = devices.Any(device => device.Paired && device.Container != Guid.Empty) ? AudioTargets() : null;
            foreach (var device in devices)
            {
                if (device.Paired && audio != null && audio.TryGetValue(device.Container, out var target))
                    device.AudioTarget = target;
            }
            return devices.OrderByDescending(device => device.Connected).ThenByDescending(device => device.Paired)
                .ThenByDescending(device => device.AudioTarget != null).ThenByDescending(device => device.CanPair)
                .ThenBy(device => device.Name).GroupBy(device => device.Container == Guid.Empty ? device.Id : device.Container.ToString())
                .Select(group => group.First()).ToArray();
        }

        internal static string ConnectBluetooth(BluetoothDevice device)
        {
            if (device.Paired)
            {
                if (!RequestAudioConnection(device.AudioTarget)) return "Windows 无法从这里连接此设备";
                Thread.Sleep(1400);
                var current = ReadBluetoothDevices();
                return current != null && current.Any(item => item.Container == device.Container && item.Connected)
                    ? "已连接" : "已请求连接，等待设备响应";
            }

            // The ID is encoded as data so even a newly discovered device cannot alter the script.
            var id = Convert.ToBase64String(Encoding.UTF8.GetBytes(device.Id));
            var command = BluetoothWinRt + @"
$id=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + id + @"'))
$device=Wait-Result ($info::CreateFromIdAsync($id,[string[]]@(),$kind)) $info 5000
if (!$device) { exit 1 }
$resultType=[Windows.Devices.Enumeration.DevicePairingResult,Windows.Devices.Enumeration,ContentType=WindowsRuntime]
$result=Wait-Result ($device.Pairing.PairAsync()) $resultType 60000
$result.Status.ToString()
";
            switch (RunHidden(command, 66500))
            {
                case "Paired":
                case "AlreadyPaired": return "已配对";
                case "AuthenticationTimeout": return "配对超时，请让设备重新进入配对模式";
                case "PairingCanceled": return "已取消配对";
                default: return "配对未完成，可重试或在 Windows 中继续";
            }
        }

        private static Dictionary<Guid, string> AudioTargets()
        {
            var targets = new Dictionary<Guid, string>();
            var initialized = CoInitializeEx(IntPtr.Zero, 0) >= 0;
            IDeviceEnumerator enumerator = null;
            IDeviceCollection collection = null;
            try
            {
                enumerator = (IDeviceEnumerator)new DeviceEnumerator();
                enumerator.EnumAudioEndpoints(0, 0xF, out collection);
                collection.GetCount(out var count);
                for (uint index = 0; index < count; index++)
                {
                    IDevice endpoint = null, adapter = null;
                    IPropertyStore properties = null;
                    object topology = null, control = null;
                    IConnector connector = null;
                    try
                    {
                        collection.Item(index, out endpoint);
                        endpoint.OpenPropertyStore(0, out properties);
                        var property = new PropertyKey { Format = ContainerProperty, Id = 2 };
                        properties.GetValue(ref property, out var value);
                        var container = Guid.Empty;
                        try
                        {
                            if (value.Type == 72 && value.Pointer != IntPtr.Zero)
                                container = Marshal.PtrToStructure<Guid>(value.Pointer);
                        }
                        finally { PropVariantClear(ref value); }
                        if (container == Guid.Empty || targets.ContainsKey(container)) continue;
                        var topologyId = typeof(IDeviceTopology).GUID;
                        endpoint.Activate(ref topologyId, 23, IntPtr.Zero, out topology);
                        ((IDeviceTopology)topology).GetConnector(0, out connector);
                        connector.GetDeviceIdConnectedTo(out var adapterId);
                        enumerator.GetDevice(adapterId, out adapter);
                        var controlId = typeof(IKsControl).GUID;
                        adapter.Activate(ref controlId, 23, IntPtr.Zero, out control);
                        if (AudioReconnectSupported((IKsControl)control)) targets.Add(container, adapterId);
                    }
                    catch (COMException) { }
                    finally
                    {
                        ReleaseAudio(control);
                        ReleaseAudio(adapter);
                        ReleaseAudio(connector);
                        ReleaseAudio(topology);
                        ReleaseAudio(properties);
                        ReleaseAudio(endpoint);
                    }
                }
            }
            catch (COMException) { }
            finally
            {
                ReleaseAudio(collection);
                ReleaseAudio(enumerator);
                if (initialized) CoUninitialize();
            }
            return targets;
        }

        private static bool AudioReconnectSupported(IKsControl control)
        {
            var request = new KsProperty { Set = BluetoothAudioProperty, Id = 0, Flags = 0x200 };
            var result = Marshal.AllocCoTaskMem(4);
            try
            {
                return control.KsProperty(ref request, 24, result, 4, out var size) >= 0 && size >= 4 &&
                    (Marshal.ReadInt32(result) & 1) != 0;
            }
            finally { Marshal.FreeCoTaskMem(result); }
        }

        private static bool RequestAudioConnection(string target)
        {
            if (string.IsNullOrEmpty(target)) return false;
            var initialized = CoInitializeEx(IntPtr.Zero, 0) >= 0;
            IDeviceEnumerator enumerator = null;
            IDevice adapter = null;
            object control = null;
            try
            {
                enumerator = (IDeviceEnumerator)new DeviceEnumerator();
                enumerator.GetDevice(target, out adapter);
                var id = typeof(IKsControl).GUID;
                adapter.Activate(ref id, 23, IntPtr.Zero, out control);
                // KSPROPERTY_ONESHOT_RECONNECT uses a GET request with no property data.
                var request = new KsProperty { Set = BluetoothAudioProperty, Id = 0, Flags = 1 };
                return ((IKsControl)control).KsProperty(ref request, 24, IntPtr.Zero, 0, out _) >= 0;
            }
            catch (COMException) { return false; }
            finally
            {
                ReleaseAudio(control);
                ReleaseAudio(adapter);
                ReleaseAudio(enumerator);
                if (initialized) CoUninitialize();
            }
        }

        private static void ReleaseAudio(object value)
        {
            if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
        }

        [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropVariant value);
        [StructLayout(LayoutKind.Sequential)] private struct PropertyKey { public Guid Format; public uint Id; }
        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct PropVariant
        {
            [FieldOffset(0)] public ushort Type;
            [FieldOffset(8)] public IntPtr Pointer;
        }
        [StructLayout(LayoutKind.Sequential)] private struct KsProperty { public Guid Set; public uint Id, Flags; }

        [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDeviceCollection
        {
            void GetCount(out uint count);
            void Item(uint index, out IDevice endpoint);
        }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            void GetCount(out uint count);
            void GetAt(uint index, out PropertyKey key);
            void GetValue(ref PropertyKey key, out PropVariant value);
        }

        [ComImport, Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDeviceTopology
        {
            void GetConnectorCount(out uint count);
            void GetConnector(uint index, out IConnector connector);
        }

        [ComImport, Guid("9C2C4058-23F5-41DE-877A-DF3AF236A09E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IConnector
        {
            void GetType(out int connectorType);
            void GetDataFlow(out int flow);
            void ConnectTo(IConnector other);
            void Disconnect();
            void IsConnected([MarshalAs(UnmanagedType.Bool)] out bool connected);
            void GetConnectedTo(out IConnector other);
            void GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
            void GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)] out string id);
        }

        [ComImport, Guid("28F54685-06FD-11D2-B27A-00A0C9223196"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IKsControl
        {
            [PreserveSig] int KsProperty(ref KsProperty property, uint length, IntPtr data, uint size, out uint returned);
        }
    }
}
