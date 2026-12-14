using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace OmarchyBar.Services
{
    public struct AudioStatus
    {
        public int VolumePercent;
        public bool IsMuted;
        public bool IsAvailable;
    }

    public class AudioDeviceInfo
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool IsDefault { get; set; }
        public bool IsInput { get; set; }
    }

    /// <summary>
    /// Full Windows Core Audio controller: output & input volume/mute, active device enumeration,
    /// and instant default device switching via IPolicyConfig (zero external dependencies).
    /// </summary>
    public class AudioService
    {
        private static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IID_IAudioEndpointVolume = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        private static readonly Guid CLSID_PolicyConfigClient = new Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");

        private const int eRender = 0;
        private const int eCapture = 1;
        private const int eConsole = 0;
        private const int eMultimedia = 1;
        private const int eCommunications = 2;
        private const uint DEVICE_STATE_ACTIVE = 0x00000001;
        private const uint CLSCTX_ALL = 23;
        private const uint STGM_READ = 0;

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        private static readonly PROPERTYKEY PKEY_Device_FriendlyName = new PROPERTYKEY
        {
            fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
            pid = 14
        };

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct PROPVARIANT
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public IntPtr pwszVal;
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IMMDeviceCollection ppDevices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport]
        [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceCollection
        {
            int GetCount(out uint pcDevices);
            int Item(uint nDevice, out IMMDevice ppDevice);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
            int OpenPropertyStore(uint stgmAccess, out IPropertyStore ppProperties);
            int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
            int GetState(out uint pdwState);
        }

        [ComImport]
        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            int GetCount(out uint cProps);
            int GetAt(uint iProp, out PROPERTYKEY pkey);
            int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        }

        [ComImport]
        [Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr pNotify);
            int UnregisterControlChangeNotify(IntPtr pNotify);
            int GetChannelCount(out uint pnChannelCount);
            int SetMasterVolumeLevel(float fLevelDB, ref Guid pguidEventContext);
            int SetMasterVolumeLevelScalar(float fLevel, ref Guid pguidEventContext);
            int GetMasterVolumeLevel(out float pfLevelDB);
            int GetMasterVolumeLevelScalar(out float pfLevel);
            int SetChannelVolumeLevel(uint nChannel, float fLevelDB, ref Guid pguidEventContext);
            int SetChannelVolumeLevelScalar(uint nChannel, float fLevel, ref Guid pguidEventContext);
            int GetChannelVolumeLevel(uint nChannel, out float pfLevelDB);
            int GetChannelVolumeLevelScalar(uint nChannel, out float pfLevel);
            int SetMute([MarshalAs(UnmanagedType.Bool)] bool bMute, ref Guid pguidEventContext);
            int GetMute([MarshalAs(UnmanagedType.Bool)] out bool pbMute);
        }

        [ComImport]
        [Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPolicyConfig
        {
            [PreserveSig] int GetMixFormat();
            [PreserveSig] int GetDeviceFormat();
            [PreserveSig] int SetDeviceFormat();
            [PreserveSig] int GetProcessingPeriod();
            [PreserveSig] int SetProcessingPeriod();
            [PreserveSig] int GetShareMode();
            [PreserveSig] int SetShareMode();
            [PreserveSig] int GetPropertyValue();
            [PreserveSig] int SetPropertyValue();
            [PreserveSig] int SetDefaultEndpoint([In, MarshalAs(UnmanagedType.LPWStr)] string wszDeviceId, [In] int eRole);
            [PreserveSig] int SetEndpointVisibility();
        }

        private IAudioEndpointVolume GetEndpointVolume(int dataFlow)
        {
            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            try
            {
                var type = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(type);
                int hr = enumerator.GetDefaultAudioEndpoint(dataFlow, eMultimedia, out device);
                if (hr != 0 || device == null)
                {
                    hr = enumerator.GetDefaultAudioEndpoint(dataFlow, eConsole, out device);
                    if (hr != 0 || device == null) return null;
                }

                Guid iid = IID_IAudioEndpointVolume;
                object obj;
                hr = device.Activate(ref iid, CLSCTX_ALL, IntPtr.Zero, out obj);
                if (hr != 0) return null;

                return obj as IAudioEndpointVolume;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (device != null) Marshal.ReleaseComObject(device);
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
            }
        }

        public AudioStatus GetStatus()
        {
            return GetFlowStatus(eRender);
        }

        public AudioStatus GetInputStatus()
        {
            return GetFlowStatus(eCapture);
        }

        private AudioStatus GetFlowStatus(int dataFlow)
        {
            IAudioEndpointVolume vol = null;
            try
            {
                vol = GetEndpointVolume(dataFlow);
                if (vol == null) return new AudioStatus { IsAvailable = false };

                float scalar;
                bool muted;
                vol.GetMasterVolumeLevelScalar(out scalar);
                vol.GetMute(out muted);

                return new AudioStatus
                {
                    VolumePercent = Math.Max(0, Math.Min(100, (int)Math.Round(scalar * 100f))),
                    IsMuted = muted,
                    IsAvailable = true
                };
            }
            catch
            {
                return new AudioStatus { IsAvailable = false };
            }
            finally
            {
                if (vol != null) Marshal.ReleaseComObject(vol);
            }
        }

        public void SetOutputVolume(int percent)
        {
            SetFlowVolume(eRender, percent);
        }

        public void SetInputVolume(int percent)
        {
            SetFlowVolume(eCapture, percent);
        }

        private void SetFlowVolume(int dataFlow, int percent)
        {
            IAudioEndpointVolume vol = null;
            try
            {
                vol = GetEndpointVolume(dataFlow);
                if (vol == null) return;

                float clamped = Math.Max(0f, Math.Min(1f, percent / 100f));
                Guid ctx = Guid.Empty;
                vol.SetMasterVolumeLevelScalar(clamped, ref ctx);
                if (percent > 0)
                {
                    bool muted;
                    vol.GetMute(out muted);
                    if (muted) vol.SetMute(false, ref ctx);
                }
            }
            catch { }
            finally
            {
                if (vol != null) Marshal.ReleaseComObject(vol);
            }
        }

        public void ToggleMute()
        {
            ToggleFlowMute(eRender);
        }

        public void ToggleInputMute()
        {
            ToggleFlowMute(eCapture);
        }

        private void ToggleFlowMute(int dataFlow)
        {
            IAudioEndpointVolume vol = null;
            try
            {
                vol = GetEndpointVolume(dataFlow);
                if (vol == null) return;

                bool muted;
                vol.GetMute(out muted);
                Guid ctx = Guid.Empty;
                vol.SetMute(!muted, ref ctx);
            }
            catch { }
            finally
            {
                if (vol != null) Marshal.ReleaseComObject(vol);
            }
        }

        public void AdjustVolume(int deltaPercent)
        {
            var cur = GetStatus();
            if (!cur.IsAvailable) return;
            SetOutputVolume(cur.VolumePercent + deltaPercent);
        }

        public List<AudioDeviceInfo> GetOutputDevices()
        {
            return EnumerateDevices(eRender, false);
        }

        public List<AudioDeviceInfo> GetInputDevices()
        {
            return EnumerateDevices(eCapture, true);
        }

        private List<AudioDeviceInfo> EnumerateDevices(int dataFlow, bool isInput)
        {
            var list = new List<AudioDeviceInfo>();
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection collection = null;
            IMMDevice defaultDev = null;

            try
            {
                var type = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(type);

                string defaultId = null;
                if (enumerator.GetDefaultAudioEndpoint(dataFlow, eMultimedia, out defaultDev) == 0 && defaultDev != null)
                {
                    defaultDev.GetId(out defaultId);
                    Marshal.ReleaseComObject(defaultDev);
                    defaultDev = null;
                }

                if (enumerator.EnumAudioEndpoints(dataFlow, DEVICE_STATE_ACTIVE, out collection) != 0 || collection == null)
                    return list;

                uint count;
                collection.GetCount(out count);
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice dev = null;
                    IPropertyStore props = null;
                    try
                    {
                        if (collection.Item(i, out dev) != 0 || dev == null) continue;
                        string id;
                        dev.GetId(out id);
                        string friendly = "Dispositivo de audio";

                        if (dev.OpenPropertyStore(STGM_READ, out props) == 0 && props != null)
                        {
                            PROPERTYKEY key = PKEY_Device_FriendlyName;
                            PROPVARIANT pv;
                            if (props.GetValue(ref key, out pv) == 0)
                            {
                                try
                                {
                                    if (pv.vt == 31 && pv.pwszVal != IntPtr.Zero) // VT_LPWSTR
                                    {
                                        friendly = Marshal.PtrToStringUni(pv.pwszVal) ?? friendly;
                                    }
                                }
                                finally
                                {
                                    PropVariantClear(ref pv);
                                }
                            }
                        }

                        list.Add(new AudioDeviceInfo
                        {
                            Id = id,
                            Name = friendly,
                            IsDefault = string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase),
                            IsInput = isInput
                        });
                    }
                    catch { }
                    finally
                    {
                        if (props != null) Marshal.ReleaseComObject(props);
                        if (dev != null) Marshal.ReleaseComObject(dev);
                    }
                }
            }
            catch { }
            finally
            {
                if (defaultDev != null) Marshal.ReleaseComObject(defaultDev);
                if (collection != null) Marshal.ReleaseComObject(collection);
                if (enumerator != null) Marshal.ReleaseComObject(enumerator);
            }

            return list;
        }

        public bool SetDefaultDevice(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return false;
            IPolicyConfig policy = null;
            try
            {
                var type = Type.GetTypeFromCLSID(CLSID_PolicyConfigClient);
                policy = (IPolicyConfig)Activator.CreateInstance(type);
                policy.SetDefaultEndpoint(deviceId, eConsole);
                policy.SetDefaultEndpoint(deviceId, eMultimedia);
                policy.SetDefaultEndpoint(deviceId, eCommunications);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (policy != null) Marshal.ReleaseComObject(policy);
            }
        }
    }
}
