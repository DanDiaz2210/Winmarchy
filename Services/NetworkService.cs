using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;

namespace OmarchyBar.Services
{
    public class WifiNetworkItem
    {
        public Guid InterfaceGuid { get; set; }
        public string Ssid { get; set; }
        public string ProfileName { get; set; }
        public int SignalQuality { get; set; }
        public bool IsSecured { get; set; }
        public bool IsConnected { get; set; }
        public bool HasProfile { get; set; }
    }

    public class NetworkSnapshot
    {
        public bool IsConnected { get; set; }
        public bool IsEthernet { get; set; }
        public bool HasWifiAdapter { get; set; }
        public Guid WifiInterfaceGuid { get; set; }
        public string ActiveConnectionName { get; set; }
        public string IpAddress { get; set; }
        public int ActiveSignalQuality { get; set; }
        public List<WifiNetworkItem> WifiNetworks { get; set; }

        public NetworkSnapshot()
        {
            WifiNetworks = new List<WifiNetworkItem>();
        }
    }

    /// <summary>
    /// Native Windows WLAN & Network controller using wlanapi.dll so Wi-Fi scanning,
    /// connecting, and disconnecting happen directly inside OmarchyBar's top popup.
    /// </summary>
    public class NetworkService
    {
        private const uint WLAN_AVAILABLE_NETWORK_CONNECTED = 0x00000001;
        private const uint WLAN_AVAILABLE_NETWORK_HAS_PROFILE = 0x00000002;
        private const uint WLAN_AVAILABLE_NETWORK_INCLUDE_ALL_MANUAL_HIDDEN_PROFILES = 0x00000002;

        private const int WLAN_CONNECTION_MODE_PROFILE = 0;
        private const int DOT11_BSS_TYPE_ANY = 3;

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

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WLAN_AVAILABLE_NETWORK
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strProfileName;
            public DOT11_SSID dot11Ssid;
            public int dot11BssType;
            public uint uNumberOfBssids;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bNetworkConnectable;
            public uint wlanNotConnectableReason;
            public uint uNumberOfPhyTypes;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public int[] dot11PhyTypes;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bMorePhyTypes;
            public uint wlanSignalQuality;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bSecurityEnabled;
            public int dot11DefaultAuthAlgorithm;
            public int dot11DefaultCipherAlgorithm;
            public uint dwFlags;
            public uint dwReserved;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WLAN_CONNECTION_PARAMETERS
        {
            public int wlanConnectionMode;
            [MarshalAs(UnmanagedType.LPWStr)]
            public string strProfile;
            public IntPtr pDot11Ssid;
            public IntPtr pDesiredBssidList;
            public int dot11BssType;
            public uint dwFlags;
        }

        [DllImport("wlanapi.dll")]
        private static extern uint WlanOpenHandle(uint dwClientVersion, IntPtr pReserved, out uint pdwNegotiatedVersion, out IntPtr phClientHandle);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanCloseHandle(IntPtr hClientHandle, IntPtr pReserved);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanEnumInterfaces(IntPtr hClientHandle, IntPtr pReserved, out IntPtr ppInterfaceList);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanGetAvailableNetworkList(
            IntPtr hClientHandle, ref Guid pInterfaceGuid, uint dwFlags, IntPtr pReserved, out IntPtr ppAvailableNetworkList);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanScan(
            IntPtr hClientHandle, ref Guid pInterfaceGuid, IntPtr pDot11Ssid, IntPtr pIeData, IntPtr pReserved);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanConnect(
            IntPtr hClientHandle, ref Guid pInterfaceGuid, ref WLAN_CONNECTION_PARAMETERS pConnectionParameters, IntPtr pReserved);

        [DllImport("wlanapi.dll")]
        private static extern uint WlanDisconnect(
            IntPtr hClientHandle, ref Guid pInterfaceGuid, IntPtr pReserved);

        [DllImport("wlanapi.dll", CharSet = CharSet.Unicode)]
        private static extern uint WlanSetProfile(
            IntPtr hClientHandle, ref Guid pInterfaceGuid, uint dwFlags,
            [MarshalAs(UnmanagedType.LPWStr)] string strProfileXml,
            [MarshalAs(UnmanagedType.LPWStr)] string strAllUserProfileSecurity,
            [MarshalAs(UnmanagedType.Bool)] bool bOverwrite,
            IntPtr pReserved,
            out uint pdwReasonCode);

        [DllImport("wlanapi.dll")]
        private static extern void WlanFreeMemory(IntPtr pMemory);

        public NetworkSnapshot GetSnapshot()
        {
            var snap = new NetworkSnapshot();

            // 1. Check active IP & Ethernet via .NET NetworkInterface
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    string desc = (ni.Description ?? string.Empty).ToLowerInvariant();
                    if (desc.Contains("virtual") || desc.Contains("vethernet") || desc.Contains("hyper-v")) continue;

                    string ipv4 = GetIpv4(ni);
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet)
                    {
                        snap.IsConnected = true;
                        snap.IsEthernet = true;
                        snap.ActiveConnectionName = ni.Name;
                        snap.IpAddress = ipv4;
                    }
                    else if (ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && !snap.IsEthernet)
                    {
                        snap.IsConnected = true;
                        snap.ActiveConnectionName = ni.Name;
                        snap.IpAddress = ipv4;
                    }
                }
            }
            catch { }

            // 2. Enumerate Wi-Fi adapter & available networks via wlanapi.dll
            IntPtr client = IntPtr.Zero;
            IntPtr ifaceList = IntPtr.Zero;
            try
            {
                uint neg;
                if (WlanOpenHandle(2, IntPtr.Zero, out neg, out client) != 0)
                    return snap;

                if (WlanEnumInterfaces(client, IntPtr.Zero, out ifaceList) != 0 || ifaceList == IntPtr.Zero)
                    return snap;

                int ifaceCount = Marshal.ReadInt32(ifaceList);
                if (ifaceCount <= 0) return snap;

                IntPtr itemPtr = IntPtr.Add(ifaceList, 8);
                var info = (WLAN_INTERFACE_INFO)Marshal.PtrToStructure(itemPtr, typeof(WLAN_INTERFACE_INFO));
                snap.HasWifiAdapter = true;
                snap.WifiInterfaceGuid = info.InterfaceGuid;

                IntPtr netListPtr = IntPtr.Zero;
                Guid guid = info.InterfaceGuid;
                if (WlanGetAvailableNetworkList(client, ref guid, 0, IntPtr.Zero, out netListPtr) == 0 && netListPtr != IntPtr.Zero)
                {
                    try
                    {
                        int netCount = Marshal.ReadInt32(netListPtr);
                        IntPtr netPtr = IntPtr.Add(netListPtr, 8);
                        int netSize = Marshal.SizeOf(typeof(WLAN_AVAILABLE_NETWORK));

                        var bySsid = new Dictionary<string, WifiNetworkItem>(StringComparer.OrdinalIgnoreCase);

                        for (int i = 0; i < netCount; i++)
                        {
                            var net = (WLAN_AVAILABLE_NETWORK)Marshal.PtrToStructure(netPtr, typeof(WLAN_AVAILABLE_NETWORK));
                            netPtr = IntPtr.Add(netPtr, netSize);

                            int len = (int)Math.Min(net.dot11Ssid.uSSIDLength, 32u);
                            if (len <= 0) continue;

                            string ssid = Encoding.UTF8.GetString(net.dot11Ssid.ucSSID, 0, len).Trim();
                            if (string.IsNullOrEmpty(ssid)) continue;

                            bool isConnected = (net.dwFlags & WLAN_AVAILABLE_NETWORK_CONNECTED) != 0;
                            bool hasProfile = (net.dwFlags & WLAN_AVAILABLE_NETWORK_HAS_PROFILE) != 0;
                            int signal = (int)net.wlanSignalQuality;

                            WifiNetworkItem existing;
                            if (bySsid.TryGetValue(ssid, out existing))
                            {
                                if (isConnected) existing.IsConnected = true;
                                if (hasProfile)
                                {
                                    existing.HasProfile = true;
                                    if (!string.IsNullOrEmpty(net.strProfileName)) existing.ProfileName = net.strProfileName;
                                }
                                if (signal > existing.SignalQuality) existing.SignalQuality = signal;
                            }
                            else
                            {
                                bySsid[ssid] = new WifiNetworkItem
                                {
                                    InterfaceGuid = guid,
                                    Ssid = ssid,
                                    ProfileName = !string.IsNullOrEmpty(net.strProfileName) ? net.strProfileName : ssid,
                                    SignalQuality = signal,
                                    IsSecured = net.bSecurityEnabled,
                                    IsConnected = isConnected,
                                    HasProfile = hasProfile
                                };
                            }
                        }

                        snap.WifiNetworks = bySsid.Values
                            .OrderByDescending(n => n.IsConnected)
                            .ThenByDescending(n => n.HasProfile)
                            .ThenByDescending(n => n.SignalQuality)
                            .ToList();

                        var connectedWifi = snap.WifiNetworks.FirstOrDefault(n => n.IsConnected);
                        if (connectedWifi != null && !snap.IsEthernet)
                        {
                            snap.IsConnected = true;
                            snap.ActiveConnectionName = connectedWifi.Ssid;
                            snap.ActiveSignalQuality = connectedWifi.SignalQuality;
                        }
                    }
                    finally
                    {
                        WlanFreeMemory(netListPtr);
                    }
                }
            }
            catch { }
            finally
            {
                if (ifaceList != IntPtr.Zero) WlanFreeMemory(ifaceList);
                if (client != IntPtr.Zero) WlanCloseHandle(client, IntPtr.Zero);
            }

            return snap;
        }

        public void TriggerScan(Guid interfaceGuid)
        {
            if (interfaceGuid == Guid.Empty) return;
            IntPtr client = IntPtr.Zero;
            try
            {
                uint neg;
                if (WlanOpenHandle(2, IntPtr.Zero, out neg, out client) == 0)
                {
                    Guid g = interfaceGuid;
                    WlanScan(client, ref g, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                }
            }
            catch { }
            finally
            {
                if (client != IntPtr.Zero) WlanCloseHandle(client, IntPtr.Zero);
            }
        }

        public bool ConnectToProfile(Guid interfaceGuid, string profileName)
        {
            if (interfaceGuid == Guid.Empty || string.IsNullOrEmpty(profileName)) return false;
            IntPtr client = IntPtr.Zero;
            try
            {
                uint neg;
                if (WlanOpenHandle(2, IntPtr.Zero, out neg, out client) != 0) return false;

                var p = new WLAN_CONNECTION_PARAMETERS
                {
                    wlanConnectionMode = WLAN_CONNECTION_MODE_PROFILE,
                    strProfile = profileName,
                    pDot11Ssid = IntPtr.Zero,
                    pDesiredBssidList = IntPtr.Zero,
                    dot11BssType = DOT11_BSS_TYPE_ANY,
                    dwFlags = 0
                };
                Guid g = interfaceGuid;
                return WlanConnect(client, ref g, ref p, IntPtr.Zero) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (client != IntPtr.Zero) WlanCloseHandle(client, IntPtr.Zero);
            }
        }

        public bool ConnectWithPassword(Guid interfaceGuid, string ssid, string password, bool isSecured)
        {
            if (interfaceGuid == Guid.Empty || string.IsNullOrEmpty(ssid)) return false;
            IntPtr client = IntPtr.Zero;
            try
            {
                uint neg;
                if (WlanOpenHandle(2, IntPtr.Zero, out neg, out client) != 0) return false;

                string escapedSsid = SecurityElement.Escape(ssid);
                string hexSsid = BitConverter.ToString(Encoding.UTF8.GetBytes(ssid)).Replace("-", "");
                string securityXml;

                if (isSecured && !string.IsNullOrEmpty(password))
                {
                    string escapedPass = SecurityElement.Escape(password);
                    securityXml =
                        "<security><authEncryption><authentication>WPA2PSK</authentication><encryption>AES</encryption><useOneX>false</useOneX></authEncryption>" +
                        "<sharedKey><keyType>passPhrase</keyType><protected>false</protected><keyMaterial>" + escapedPass + "</keyMaterial></sharedKey></security>";
                }
                else
                {
                    securityXml = "<security><authEncryption><authentication>open</authentication><encryption>none</encryption><useOneX>false</useOneX></authEncryption></security>";
                }

                string profileXml =
                    "<?xml version=\"1.0\"?>" +
                    "<WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\">" +
                    "<name>" + escapedSsid + "</name>" +
                    "<SSIDConfig><SSID><hex>" + hexSsid + "</hex><name>" + escapedSsid + "</name></SSID></SSIDConfig>" +
                    "<connectionType>ESS</connectionType>" +
                    "<connectionMode>auto</connectionMode>" +
                    "<MSM>" + securityXml + "</MSM>" +
                    "</WLANProfile>";

                Guid g = interfaceGuid;
                uint reason;
                uint setRes = WlanSetProfile(client, ref g, 0, profileXml, null, true, IntPtr.Zero, out reason);
                if (setRes != 0) return false;

                var p = new WLAN_CONNECTION_PARAMETERS
                {
                    wlanConnectionMode = WLAN_CONNECTION_MODE_PROFILE,
                    strProfile = ssid,
                    pDot11Ssid = IntPtr.Zero,
                    pDesiredBssidList = IntPtr.Zero,
                    dot11BssType = DOT11_BSS_TYPE_ANY,
                    dwFlags = 0
                };
                return WlanConnect(client, ref g, ref p, IntPtr.Zero) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (client != IntPtr.Zero) WlanCloseHandle(client, IntPtr.Zero);
            }
        }

        public bool DisconnectWifi(Guid interfaceGuid)
        {
            if (interfaceGuid == Guid.Empty) return false;
            IntPtr client = IntPtr.Zero;
            try
            {
                uint neg;
                if (WlanOpenHandle(2, IntPtr.Zero, out neg, out client) != 0) return false;
                Guid g = interfaceGuid;
                return WlanDisconnect(client, ref g, IntPtr.Zero) == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (client != IntPtr.Zero) WlanCloseHandle(client, IntPtr.Zero);
            }
        }

        private string GetIpv4(NetworkInterface ni)
        {
            try
            {
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        return ua.Address.ToString();
                }
            }
            catch { }
            return string.Empty;
        }
    }
}
