using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Winmarchy.Services
{
    public class BluetoothDeviceItem
    {
        public ulong Address { get; set; }
        public string Name { get; set; }
        public bool IsConnected { get; set; }
        public bool IsRemembered { get; set; }
        public uint ClassOfDevice { get; set; }
        public string IconGlyph { get; set; }
        public string TypeLabel { get; set; }
        public bool IsAudioDevice { get; set; }
        public int? BatteryPercent { get; set; }
    }

    public class BluetoothSnapshot
    {
        public bool HasRadio { get; set; }
        public string RadioName { get; set; }
        public List<BluetoothDeviceItem> Devices { get; set; }

        public BluetoothSnapshot()
        {
            Devices = new List<BluetoothDeviceItem>();
        }
    }

    /// <summary>
    /// Native Windows Bluetooth reader & audio/HID toggle via BluetoothAPIs.dll.
    /// Keeps all Bluetooth UI inside Winmarchy's top popup without triggering the bottom taskbar.
    /// </summary>
    public class BluetoothService
    {
        private static readonly Guid AudioSinkServiceGuid = new Guid("0000110B-0000-1000-8000-00805F9B34FB");
        private static readonly Guid HandsfreeServiceGuid = new Guid("0000111E-0000-1000-8000-00805F9B34FB");
        private static readonly Guid HidServiceGuid = new Guid("00001124-0000-1000-8000-00805F9B34FB");

        private const uint BLUETOOTH_SERVICE_DISABLE = 0x00;
        private const uint BLUETOOTH_SERVICE_ENABLE = 0x01;

        private const uint DIGCF_PRESENT = 0x00000002;
        private const uint DIGCF_ALLCLASSES = 0x00000004;
        private const uint DEVPROP_TYPE_BYTE = 0x00000003;
        private const uint DEVPROP_TYPE_UINT32 = 0x00000007;
        private const uint DEVPROP_TYPE_GUID = 0x0000000D;
        private const uint DEVPROP_TYPE_STRING = 0x00000012;

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA
        {
            public uint cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DEVPROPKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        private static readonly DEVPROPKEY DEVPKEY_Bluetooth_Battery = new DEVPROPKEY
        {
            fmtid = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"),
            pid = 2
        };

        private static readonly DEVPROPKEY DEVPKEY_Bluetooth_DeviceAddress = new DEVPROPKEY
        {
            fmtid = new Guid("2BD67D8B-8BEB-48D5-87E0-6CDA3428040A"),
            pid = 1
        };

        private static readonly DEVPROPKEY DEVPKEY_Device_ContainerId = new DEVPROPKEY
        {
            fmtid = new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"),
            pid = 2
        };

        [StructLayout(LayoutKind.Sequential)]
        private struct BLUETOOTH_FIND_RADIO_PARAMS
        {
            public uint dwSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEMTIME
        {
            public ushort wYear;
            public ushort wMonth;
            public ushort wDayOfWeek;
            public ushort wDay;
            public ushort wHour;
            public ushort wMinute;
            public ushort wSecond;
            public ushort wMilliseconds;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct BLUETOOTH_RADIO_INFO
        {
            public uint dwSize;
            public ulong address;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
            public string szName;
            public uint ulClassofDevice;
            public ushort lmpSubversion;
            public ushort manufacturer;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BLUETOOTH_DEVICE_SEARCH_PARAMS
        {
            public uint dwSize;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnAuthenticated;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnUnknown;
            [MarshalAs(UnmanagedType.Bool)] public bool fReturnConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool fIssueInquiry;
            public byte cTimeoutMultiplier;
            public IntPtr hRadio;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct BLUETOOTH_DEVICE_INFO
        {
            public uint dwSize;
            public ulong Address;
            public uint ulClassofDevice;
            [MarshalAs(UnmanagedType.Bool)] public bool fConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool fRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool fAuthenticated;
            public SYSTEMTIME stLastSeen;
            public SYSTEMTIME stLastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)]
            public string szName;
        }

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        private static extern IntPtr BluetoothFindFirstRadio(ref BLUETOOTH_FIND_RADIO_PARAMS pbtfrp, out IntPtr phRadio);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        private static extern bool BluetoothFindRadioClose(IntPtr hFind);

        [DllImport("BluetoothAPIs.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern uint BluetoothGetRadioInfo(IntPtr hRadio, ref BLUETOOTH_RADIO_INFO pRadioInfo);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        private static extern IntPtr BluetoothFindFirstDevice(ref BLUETOOTH_DEVICE_SEARCH_PARAMS pbtsp, ref BLUETOOTH_DEVICE_INFO pbtdi);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        private static extern bool BluetoothFindNextDevice(IntPtr hFind, ref BLUETOOTH_DEVICE_INFO pbtdi);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        private static extern bool BluetoothFindDeviceClose(IntPtr hFind);

        [DllImport("BluetoothAPIs.dll", SetLastError = true)]
        private static extern uint BluetoothSetServiceState(
            IntPtr hRadio, ref BLUETOOTH_DEVICE_INFO pbtdi, ref Guid pGuidService, uint dwServiceFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SetupDiGetClassDevs(IntPtr ClassGuid, string Enumerator, IntPtr hwndParent, uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(IntPtr DeviceInfoSet, uint MemberIndex, ref SP_DEVINFO_DATA DeviceInfoData);

        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetupDiGetDeviceProperty(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            ref DEVPROPKEY PropertyKey,
            out uint PropertyType,
            byte[] PropertyBuffer,
            uint PropertyBufferSize,
            out uint RequiredSize,
            uint Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        public BluetoothSnapshot GetSnapshot()
        {
            var snap = new BluetoothSnapshot();
            IntPtr hRadio = IntPtr.Zero;
            IntPtr hFindRadio = IntPtr.Zero;

            try
            {
                var radioParams = new BLUETOOTH_FIND_RADIO_PARAMS
                {
                    dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_FIND_RADIO_PARAMS))
                };

                hFindRadio = BluetoothFindFirstRadio(ref radioParams, out hRadio);
                if (hFindRadio == IntPtr.Zero || hRadio == IntPtr.Zero)
                {
                    snap.HasRadio = false;
                    return snap;
                }

                snap.HasRadio = true;
                var radioInfo = new BLUETOOTH_RADIO_INFO
                {
                    dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_RADIO_INFO))
                };
                if (BluetoothGetRadioInfo(hRadio, ref radioInfo) == 0 && !string.IsNullOrWhiteSpace(radioInfo.szName))
                {
                    snap.RadioName = radioInfo.szName;
                }
                else
                {
                    snap.RadioName = "Bluetooth activo";
                }

                var searchParams = new BLUETOOTH_DEVICE_SEARCH_PARAMS
                {
                    dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_SEARCH_PARAMS)),
                    fReturnAuthenticated = true,
                    fReturnRemembered = true,
                    fReturnConnected = true,
                    fReturnUnknown = false,
                    fIssueInquiry = false,
                    cTimeoutMultiplier = 1,
                    hRadio = hRadio
                };

                var devInfo = new BLUETOOTH_DEVICE_INFO
                {
                    dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO))
                };

                IntPtr hFindDev = BluetoothFindFirstDevice(ref searchParams, ref devInfo);
                if (hFindDev != IntPtr.Zero)
                {
                    try
                    {
                        var seen = new HashSet<ulong>();
                        do
                        {
                            if (seen.Contains(devInfo.Address)) continue;
                            seen.Add(devInfo.Address);

                            string name = string.IsNullOrWhiteSpace(devInfo.szName) ? "Dispositivo Bluetooth" : devInfo.szName.Trim();
                            string glyph, typeLabel;
                            bool isAudio;
                            ClassifyDevice(devInfo.ulClassofDevice, out glyph, out typeLabel, out isAudio);

                            snap.Devices.Add(new BluetoothDeviceItem
                            {
                                Address = devInfo.Address,
                                Name = name,
                                IsConnected = devInfo.fConnected,
                                IsRemembered = devInfo.fRemembered,
                                ClassOfDevice = devInfo.ulClassofDevice,
                                IconGlyph = glyph,
                                TypeLabel = typeLabel,
                                IsAudioDevice = isAudio
                            });

                            devInfo = new BLUETOOTH_DEVICE_INFO
                            {
                                dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO))
                            };
                        }
                        while (BluetoothFindNextDevice(hFindDev, ref devInfo));
                    }
                    finally
                    {
                        BluetoothFindDeviceClose(hFindDev);
                    }
                }

                if (snap.Devices.Any(d => d.IsConnected))
                {
                    var batteryMap = ReadBluetoothBatteryLevels();
                    foreach (var dev in snap.Devices)
                    {
                        if (!dev.IsConnected) continue;
                        string mac = dev.Address.ToString("X12");
                        int pct;
                        if (batteryMap.TryGetValue(mac, out pct))
                        {
                            dev.BatteryPercent = pct;
                        }
                    }
                }

                snap.Devices = snap.Devices
                    .OrderByDescending(d => d.IsConnected)
                    .ThenByDescending(d => d.BatteryPercent.HasValue)
                    .ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
            }
            catch { }
            finally
            {
                if (hFindRadio != IntPtr.Zero) BluetoothFindRadioClose(hFindRadio);
                if (hRadio != IntPtr.Zero) CloseHandle(hRadio);
            }

            return snap;
        }

        public bool ToggleDeviceAudioService(BluetoothDeviceItem item)
        {
            if (item == null) return false;
            IntPtr hRadio = IntPtr.Zero;
            IntPtr hFindRadio = IntPtr.Zero;
            try
            {
                var radioParams = new BLUETOOTH_FIND_RADIO_PARAMS
                {
                    dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_FIND_RADIO_PARAMS))
                };
                hFindRadio = BluetoothFindFirstRadio(ref radioParams, out hRadio);
                if (hFindRadio == IntPtr.Zero || hRadio == IntPtr.Zero) return false;

                var dev = new BLUETOOTH_DEVICE_INFO
                {
                    dwSize = (uint)Marshal.SizeOf(typeof(BLUETOOTH_DEVICE_INFO)),
                    Address = item.Address,
                    szName = item.Name
                };

                uint flag = item.IsConnected ? BLUETOOTH_SERVICE_DISABLE : BLUETOOTH_SERVICE_ENABLE;
                Guid a2dp = AudioSinkServiceGuid;
                Guid hfp = HandsfreeServiceGuid;
                Guid hid = HidServiceGuid;

                uint r1 = BluetoothSetServiceState(hRadio, ref dev, ref a2dp, flag);
                uint r2 = BluetoothSetServiceState(hRadio, ref dev, ref hfp, flag);
                if (r1 == 0 || r2 == 0) return true;

                uint r3 = BluetoothSetServiceState(hRadio, ref dev, ref hid, flag);
                return r3 == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (hFindRadio != IntPtr.Zero) BluetoothFindRadioClose(hFindRadio);
                if (hRadio != IntPtr.Zero) CloseHandle(hRadio);
            }
        }

        public static string GetBatteryGlyph(int percent)
        {
            if (percent >= 95) return "󰁹";
            if (percent >= 85) return "󰂂";
            if (percent >= 75) return "󰂁";
            if (percent >= 65) return "󰂀";
            if (percent >= 55) return "󰁿";
            if (percent >= 45) return "󰁾";
            if (percent >= 35) return "󰁽";
            if (percent >= 25) return "󰁼";
            if (percent >= 15) return "󰁻";
            if (percent >= 5) return "󰁺";
            return "󰂎";
        }

        private static Dictionary<string, int> ReadBluetoothBatteryLevels()
        {
            var addrToBattery = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var containerToAddr = new Dictionary<Guid, string>();
            var containerToBattery = new Dictionary<Guid, int>();

            string[] enumerators = { "BTHENUM", "BTHLE", "BTHLEDEVICE" };
            byte[] propBuf = new byte[512];

            for (int e = 0; e < enumerators.Length; e++)
            {
                IntPtr hDevInfo = SetupDiGetClassDevs(IntPtr.Zero, enumerators[e], IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
                if (hDevInfo == IntPtr.Zero || hDevInfo.ToInt64() == -1) continue;

                try
                {
                    uint idx = 0;
                    var devData = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };

                    while (SetupDiEnumDeviceInfo(hDevInfo, idx++, ref devData))
                    {
                        string addr = ReadDeviceAddress(hDevInfo, ref devData, propBuf);
                        Guid? containerId = ReadContainerId(hDevInfo, ref devData, propBuf);
                        int? battery = ReadBatteryPercent(hDevInfo, ref devData, propBuf);

                        if (!string.IsNullOrEmpty(addr))
                        {
                            if (containerId.HasValue && !containerToAddr.ContainsKey(containerId.Value))
                                containerToAddr[containerId.Value] = addr;

                            if (battery.HasValue)
                                addrToBattery[addr] = battery.Value;
                        }
                        else if (containerId.HasValue && battery.HasValue)
                        {
                            containerToBattery[containerId.Value] = battery.Value;
                        }

                        devData = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf(typeof(SP_DEVINFO_DATA)) };
                    }
                }
                catch { }
                finally
                {
                    SetupDiDestroyDeviceInfoList(hDevInfo);
                }
            }

            foreach (var kv in containerToBattery)
            {
                string addr;
                if (containerToAddr.TryGetValue(kv.Key, out addr) && !addrToBattery.ContainsKey(addr))
                {
                    addrToBattery[addr] = kv.Value;
                }
            }

            return addrToBattery;
        }

        private static string ReadDeviceAddress(IntPtr hDevInfo, ref SP_DEVINFO_DATA devData, byte[] buf)
        {
            uint propType, reqSize;
            var key = DEVPKEY_Bluetooth_DeviceAddress;
            if (!SetupDiGetDeviceProperty(hDevInfo, ref devData, ref key, out propType, buf, (uint)buf.Length, out reqSize, 0))
                return null;
            if (propType != DEVPROP_TYPE_STRING || reqSize < 2)
                return null;

            string raw = Encoding.Unicode.GetString(buf, 0, (int)reqSize - 2).Trim();
            if (string.IsNullOrEmpty(raw)) return null;

            var clean = new StringBuilder(12);
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if ((ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'F') || (ch >= 'a' && ch <= 'f'))
                    clean.Append(char.ToUpperInvariant(ch));
            }
            return clean.Length == 12 ? clean.ToString() : null;
        }

        private static Guid? ReadContainerId(IntPtr hDevInfo, ref SP_DEVINFO_DATA devData, byte[] buf)
        {
            uint propType, reqSize;
            var key = DEVPKEY_Device_ContainerId;
            if (!SetupDiGetDeviceProperty(hDevInfo, ref devData, ref key, out propType, buf, 16, out reqSize, 0))
                return null;
            if (propType != DEVPROP_TYPE_GUID || reqSize != 16)
                return null;

            var gBytes = new byte[16];
            Buffer.BlockCopy(buf, 0, gBytes, 0, 16);
            var g = new Guid(gBytes);
            return g == Guid.Empty ? (Guid?)null : g;
        }

        private static int? ReadBatteryPercent(IntPtr hDevInfo, ref SP_DEVINFO_DATA devData, byte[] buf)
        {
            uint propType, reqSize;
            var key = DEVPKEY_Bluetooth_Battery;
            if (!SetupDiGetDeviceProperty(hDevInfo, ref devData, ref key, out propType, buf, 16, out reqSize, 0))
                return null;

            int value = -1;
            if (propType == DEVPROP_TYPE_BYTE && reqSize >= 1)
                value = buf[0];
            else if (propType == DEVPROP_TYPE_UINT32 && reqSize >= 4)
                value = (int)BitConverter.ToUInt32(buf, 0);

            if (value < 0 || value > 100) return null;
            return value;
        }

        private void ClassifyDevice(uint cod, out string glyph, out string label, out bool isAudio)
        {
            uint major = (cod >> 8) & 0x1F;
            uint minor = (cod >> 2) & 0x3F;
            isAudio = (major == 4);

            if (major == 4) // Audio/Video
            {
                if (minor == 1 || minor == 2 || minor == 6)
                {
                    glyph = "󰋋";
                    label = "Audífonos";
                }
                else
                {
                    glyph = "󰓃";
                    label = "Audio";
                }
            }
            else if (major == 5) // Peripheral
            {
                if ((minor & 0x20) != 0)
                {
                    glyph = "󰍽";
                    label = "Mouse";
                }
                else if ((minor & 0x10) != 0)
                {
                    glyph = "󰌌";
                    label = "Teclado";
                }
                else
                {
                    glyph = "󰊴";
                    label = "Periférico";
                }
            }
            else if (major == 2) // Phone
            {
                glyph = "󰏲";
                label = "Teléfono";
            }
            else if (major == 1) // Computer
            {
                glyph = "󰌢";
                label = "PC";
            }
            else
            {
                glyph = "󰂯";
                label = "Bluetooth";
            }
        }
    }
}
