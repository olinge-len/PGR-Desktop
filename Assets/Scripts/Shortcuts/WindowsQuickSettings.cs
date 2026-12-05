using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace PGRDesktop.Shortcuts
{
    internal static partial class WindowsQuickSettings
    {
        internal enum RadioKind { WiFi, Bluetooth }

        public static int? Volume(int? value = null)
        {
            return WithOutput(volume =>
            {
                if (value.HasValue)
                {
                    volume.SetMasterVolumeLevelScalar(value.Value / 100f, IntPtr.Zero);
                    if (value.Value > 0)
                    {
                        volume.SetMute(false, IntPtr.Zero);
                    }
                }
                volume.GetMasterVolumeLevelScalar(out var scalar);
                return (int)Math.Round(scalar * 100f);
            });
        }

        public static bool? Mute(bool? value)
        {
            return WithOutput(volume =>
            {
                if (value.HasValue)
                {
                    volume.SetMute(value.Value, IntPtr.Zero);
                }
                volume.GetMute(out var muted);
                return muted;
            });
        }

        private static T? WithOutput<T>(Func<IEndpointVolume, T> action) where T : struct
        {
            var initialized = CoInitializeEx(IntPtr.Zero, 0) >= 0;
            IDeviceEnumerator enumerator = null;
            IDevice device = null;
            object endpoint = null;
            try
            {
                enumerator = (IDeviceEnumerator)new DeviceEnumerator();
                enumerator.GetDefaultAudioEndpoint(0, 1, out device);
                if (device == null) return null;
                var id = typeof(IEndpointVolume).GUID;
                device.Activate(ref id, 23, IntPtr.Zero, out endpoint);
                return action((IEndpointVolume)endpoint);
            }
            catch (COMException)
            {
                return null;
            }
            finally
            {
                if (endpoint != null) Marshal.ReleaseComObject(endpoint);
                if (device != null) Marshal.ReleaseComObject(device);
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
                if (initialized) CoUninitialize();
            }
        }

        public static bool? Radio(RadioKind kind, bool? enabled = null)
        {
            var command = @"Add-Type -AssemblyName System.Runtime.WindowsRuntime
$radio=[Windows.Devices.Radios.Radio,Windows.System.Devices,ContentType=WindowsRuntime]
$asTask=[System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Length -eq 1
} | Select-Object -First 1
function Wait-Result($operation,[Type]$type) {
    $task=$asTask.MakeGenericMethod($type).Invoke($null,@($operation))
    if (!$task.Wait(3200)) { throw 'The radio operation timed out.' }
    $task.Result
}
$devices=Wait-Result ($radio::GetRadiosAsync()) ([System.Collections.Generic.IReadOnlyList[Windows.Devices.Radios.Radio]])
$device=$devices | Where-Object Kind -eq '" + kind + @"' | Select-Object -First 1
if (!$device) { exit 1 }
";
            if (enabled.HasValue)
            {
                command += @"$accessType=[Windows.Devices.Radios.RadioAccessStatus,Windows.System.Devices,ContentType=WindowsRuntime]
if ((Wait-Result ($radio::RequestAccessAsync()) $accessType) -ne 'Allowed') { exit 1 }
$target=[Windows.Devices.Radios.RadioState,Windows.System.Devices,ContentType=WindowsRuntime]::" +
                    (enabled.Value ? "On" : "Off") + @"
if ($device.State -ne $target) {
    if ((Wait-Result ($device.SetStateAsync($target)) $accessType) -ne 'Allowed') { exit 1 }
    for ($i=0; $i -lt 12 -and $device.State -ne $target; $i++) { Start-Sleep -Milliseconds 80 }
}
";
            }
            command += "$device.State.ToString()";
            var state = RunHidden(command, 10000);
            return state == "On" ? true : state == "Off" ? false : (bool?)null;
        }

        public static int? Brightness(int? value = null)
        {
            var command = string.Empty;
            if (value.HasValue)
            {
                var level = value.Value.ToString(CultureInfo.InvariantCulture);
                command += "$m=Get-CimInstance -Namespace root/WMI -ClassName WmiMonitorBrightnessMethods | " +
                    "Where-Object Active; if (!$m) { exit 1 }; $m | ForEach-Object { " +
                    "Invoke-CimMethod -InputObject $_ -MethodName WmiSetBrightness " +
                    "-Arguments @{Timeout=[uint32]0;Brightness=[byte]" + level + "} | Out-Null }; ";
            }
            command += "(Get-CimInstance -Namespace root/WMI -ClassName WmiMonitorBrightness | " +
                "Where-Object Active | Select-Object -First 1).CurrentBrightness";
            return int.TryParse(RunHidden(command, 3000), out var brightness) ? brightness : (int?)null;
        }

        public static int? BatteryPercent()
        {
            return GetSystemPowerStatus(out var status) && status.BatteryPercent <= 100
                ? status.BatteryPercent : (int?)null;
        }

        private static string RunHidden(string command, int timeout)
        {
            command = "$ErrorActionPreference='Stop'; $ProgressPreference='SilentlyContinue'; " + command;
            try
            {
                using (var process = Process.Start(new ProcessStartInfo
                {
                    FileName = System.IO.Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                    Arguments = "-NoLogo -NoProfile -NonInteractive -EncodedCommand " +
                        Convert.ToBase64String(Encoding.Unicode.GetBytes(command)),
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                }))
                {
                    process.BeginErrorReadLine();
                    var output = process.StandardOutput.ReadToEndAsync();
                    if (!process.WaitForExit(timeout))
                    {
                        process.Kill();
                        return null;
                    }
                    return process.ExitCode == 0 && output.Wait(500) ? output.Result.Trim() : null;
                }
            }
            catch (Win32Exception)
            {
                return null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
            catch (AggregateException)
            {
                return null;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PowerStatus
        {
            public byte AcLineStatus;
            public byte BatteryFlag;
            public byte BatteryPercent;
            public byte SystemStatusFlag;
            public uint BatteryLifeTime;
            public uint BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);
        [DllImport("ole32.dll")] private static extern int CoInitializeEx(IntPtr reserved, uint apartment);
        [DllImport("ole32.dll")] private static extern void CoUninitialize();

        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class DeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDeviceEnumerator
        {
            void EnumAudioEndpoints(int flow, uint mask, out IDeviceCollection devices);
            void GetDefaultAudioEndpoint(int flow, int role, out IDevice device);
            void GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IDevice device);
        }

        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDevice
        {
            void Activate(ref Guid iid, uint context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
            void OpenPropertyStore(uint access, out IPropertyStore store);
        }

        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEndpointVolume
        {
            void RegisterControlChangeNotify(IntPtr callback);
            void UnregisterControlChangeNotify(IntPtr callback);
            void GetChannelCount(out uint channels);
            void SetMasterVolumeLevel(float level, IntPtr context);
            void SetMasterVolumeLevelScalar(float level, IntPtr context);
            void GetMasterVolumeLevel(out float level);
            void GetMasterVolumeLevelScalar(out float level);
            void SetChannelVolumeLevel(uint channel, float level, IntPtr context);
            void SetChannelVolumeLevelScalar(uint channel, float level, IntPtr context);
            void GetChannelVolumeLevel(uint channel, out float level);
            void GetChannelVolumeLevelScalar(uint channel, out float level);
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, IntPtr context);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
        }
    }
}
