using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace OmarchyBar.Services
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
    /// Keeps all Bluetooth UI inside OmarchyBar's top popup without triggering the bottom taskbar.
    /// </summary>
    public class BluetoothService
    {
        private static readonly Guid AudioSinkServiceGuid = new Guid("0000110B-0000-1000-8000-00805F9B34FB");
        private static readonly Guid HandsfreeServiceGuid = new Guid("0000111E-0000-1000-8000-00805F9B34FB");
        private static readonly Guid HidServiceGuid = new Guid("00001124-0000-1000-8000-00805F9B34FB");

        private const uint BLUETOOTH_SERVICE_DISABLE = 0x00;
        private const uint BLUETOOTH_SERVICE_ENABLE = 0x01;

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
                            ClassifyDevice(devInfo.ulClassofDevice, out glyph, out typeLabel);

                            snap.Devices.Add(new BluetoothDeviceItem
                            {
                                Address = devInfo.Address,
                                Name = name,
                                IsConnected = devInfo.fConnected,
                                IsRemembered = devInfo.fRemembered,
                                ClassOfDevice = devInfo.ulClassofDevice,
                                IconGlyph = glyph,
                                TypeLabel = typeLabel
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

                snap.Devices = snap.Devices
                    .OrderByDescending(d => d.IsConnected)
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

        private void ClassifyDevice(uint cod, out string glyph, out string label)
        {
            uint major = (cod >> 8) & 0x1F;
            uint minor = (cod >> 2) & 0x3F;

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
