using System;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;

namespace OmarchyBar.Services
{
    public struct SystemMetrics
    {
        public int CpuPercent;
        public int RamPercent;
        public double RamUsedGb;
        public double RamTotalGb;

        public bool HasBattery;
        public int BatteryPercent;
        public bool IsCharging;
        public bool IsPluggedIn;

        public bool IsNetworkConnected;
        public bool IsWifi;
        public string NetworkName;
        public int WifiSignalQuality;
    }

    /// <summary>
    /// Collects lightweight real-time CPU, RAM, Battery, and Network/Wi-Fi telemetry via Win32 APIs.
    /// </summary>
    public class SystemMetricsService
    {
        private ulong _prevIdle;
        private ulong _prevKernel;
        private ulong _prevUser;
        private bool _hasCpuSample;

        // Native Wi-Fi API (wlanapi.dll) for SSID & signal strength
        private const int WLAN_INTF_OPCODE_CURRENT_CONNECTION = 7;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WLAN_INTERFACE_INFO
        {
            public Guid InterfaceGuid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strInterfaceDescription;
            public int isState;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DOT11_SSID
        {
            public uint uSSIDLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public byte[] ucSSID;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WLAN_ASSOCIATION_ATTRIBUTES
        {
            public DOT11_SSID dot11Ssid;
            public int dot11BssType;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)]
            public byte[] dot11Bssid;
            public int dot11PhyType;
            public uint uDot11PhyIndex;
            public uint wlanSignalQuality;
            public uint ulRxRate;
            public uint ulTxRate;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WLAN_SECURITY_ATTRIBUTES
        {
            [MarshalAs(UnmanagedType.Bool)]
            public bool bSecurityEnabled;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bOneXEnabled;
            public int dot11AuthAlgorithm;
            public int dot11CipherAlgorithm;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WLAN_CONNECTION_ATTRIBUTES
        {
            public int isState;
            public int wlanConnectionMode;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strProfileName;
            public WLAN_ASSOCIATION_ATTRIBUTES wlanAssociationAttributes;
            public WLAN_SECURITY_ATTRIBUTES wlanSecurityAttributes;
        }

        [DllImport("wlanapi.dll")]
        private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanQueryInterface(
            IntPtr hClientHandle, ref Guid pInterfaceGuid, int OpCode, IntPtr pReserved,
            out uint pdwDataSize, out IntPtr ppData, out int pWlanOpcodeValueType);

        [DllImport("wlanapi.dll")]
        private static extern void WlanFreeMemory(IntPtr pMemory);

        public SystemMetrics ReadMetrics()
        {
            var m = new SystemMetrics();
            ReadCpu(ref m);
            ReadRam(ref m);
            ReadBattery(ref m);
            ReadNetwork(ref m);
            return m;
        }

        private void ReadCpu(ref SystemMetrics m)
        {
            try
            {
                NativeMethods.FILETIME idleFt, kernelFt, userFt;
                if (!NativeMethods.GetSystemTimes(out idleFt, out kernelFt, out userFt)) return;

                ulong idle = idleFt.ToUInt64();
                ulong kernel = kernelFt.ToUInt64();
                ulong user = userFt.ToUInt64();

                if (_hasCpuSample)
                {
                    ulong idleDiff = idle - _prevIdle;
                    ulong kernelDiff = kernel - _prevKernel;
                    ulong userDiff = user - _prevUser;
                    ulong total = kernelDiff + userDiff;

                    if (total > 0)
                    {
                        double usage = (1.0 - ((double)idleDiff / total)) * 100.0;
                        m.CpuPercent = Math.Max(0, Math.Min(100, (int)Math.Round(usage)));
                    }
                }

                _prevIdle = idle;
                _prevKernel = kernel;
                _prevUser = user;
                _hasCpuSample = true;
            }
            catch { }
        }

        private void ReadRam(ref SystemMetrics m)
        {
            try
            {
                var mem = new NativeMethods.MEMORYSTATUSEX
                {
                    dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX))
                };
                if (NativeMethods.GlobalMemoryStatusEx(ref mem))
                {
                    m.RamPercent = (int)mem.dwMemoryLoad;
                    m.RamTotalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                    m.RamUsedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
                }
            }
            catch { }
        }

        private void ReadBattery(ref SystemMetrics m)
        {
            try
            {
                NativeMethods.SYSTEM_POWER_STATUS sps;
                if (NativeMethods.GetSystemPowerStatus(out sps))
                {
                    // 128 = No system battery, 255 = Unknown
                    m.HasBattery = (sps.BatteryFlag & 128) == 0 && sps.BatteryLifePercent <= 100;
                    m.BatteryPercent = sps.BatteryLifePercent <= 100 ? sps.BatteryLifePercent : 100;
                    m.IsPluggedIn = sps.ACLineStatus == 1;
                    m.IsCharging = (sps.BatteryFlag & 8) != 0 || (m.IsPluggedIn && m.BatteryPercent < 100);
                }
            }
            catch { }
        }

        private void ReadNetwork(ref SystemMetrics m)
        {
            try
            {
                string activeEthernet = null;
                bool hasWifiUp = false;

                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                        continue;

                    string desc = (ni.Description ?? string.Empty).ToLowerInvariant();
                    if (desc.Contains("virtual") || desc.Contains("vethernet") || desc.Contains("hyper-v") || desc.Contains("loopback"))
                        continue;

                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                    {
                        hasWifiUp = true;
                        m.IsNetworkConnected = true;
                        m.IsWifi = true;
                        m.NetworkName = ni.Name;
                    }
                    else if (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                             ni.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet)
                    {
                        activeEthernet = ni.Name;
                    }
                }

                if (activeEthernet != null)
                {
                    m.IsNetworkConnected = true;
                    m.IsWifi = false;
                    m.NetworkName = activeEthernet;
                    return;
                }

                if (hasWifiUp)
                {
                    string ssid;
                    int signal;
                    if (TryGetWifiInfo(out ssid, out signal))
                    {
                        if (!string.IsNullOrEmpty(ssid)) m.NetworkName = ssid;
                        m.WifiSignalQuality = signal;
                    }
                }
            }
            catch { }
        }

        private bool TryGetWifiInfo(out string ssid, out int signalQuality)
        {
            ssid = null;
            signalQuality = 100;
            IntPtr clientHandle = IntPtr.Zero;
            IntPtr listPtr = IntPtr.Zero;

            try
            {
                uint negotiated;
                if (WlanOpenHandle(2, IntPtr.Zero, out negotiated, out clientHandle) != 0)
                    return false;

                if (WlanEnumInterfaces(clientHandle, IntPtr.Zero, out listPtr) != 0 || listPtr == IntPtr.Zero)
                    return false;

                int count = Marshal.ReadInt32(listPtr);
                IntPtr itemPtr = IntPtr.Add(listPtr, 8);
                int itemSize = Marshal.SizeOf(typeof(WLAN_INTERFACE_INFO));

                for (int i = 0; i < count; i++)
                {
                    var info = (WLAN_INTERFACE_INFO)Marshal.PtrToStructure(itemPtr, typeof(WLAN_INTERFACE_INFO));
                    if (info.isState == 1) // wlan_interface_state_connected
                    {
                        uint dataSize;
                        IntPtr dataPtr;
                        int opcodeType;
                        Guid guid = info.InterfaceGuid;

                        if (WlanQueryInterface(clientHandle, ref guid, WLAN_INTF_OPCODE_CURRENT_CONNECTION,
                                IntPtr.Zero, out dataSize, out dataPtr, out opcodeType) == 0 && dataPtr != IntPtr.Zero)
                        {
                            try
                            {
                                var conn = (WLAN_CONNECTION_ATTRIBUTES)Marshal.PtrToStructure(dataPtr, typeof(WLAN_CONNECTION_ATTRIBUTES));
                                int len = (int)Math.Min(conn.wlanAssociationAttributes.dot11Ssid.uSSIDLength, 32u);
                                if (len > 0)
                                {
                                    ssid = Encoding.UTF8.GetString(conn.wlanAssociationAttributes.dot11Ssid.ucSSID, 0, len);
                                }
                                else if (!string.IsNullOrEmpty(conn.strProfileName))
                                {
                                    ssid = conn.strProfileName;
                                }
                                signalQuality = (int)conn.wlanAssociationAttributes.wlanSignalQuality;
                                return true;
                            }
                            finally
                            {
                                WlanFreeMemory(dataPtr);
                            }
                        }
                    }
                    itemPtr = IntPtr.Add(itemPtr, itemSize);
                }
            }
            catch { }
            finally
            {
                if (listPtr != IntPtr.Zero) WlanFreeMemory(listPtr);
                if (clientHandle != IntPtr.Zero) WlanCloseHandle(clientHandle, IntPtr.Zero);
            }

            return false;
        }
    }
}
