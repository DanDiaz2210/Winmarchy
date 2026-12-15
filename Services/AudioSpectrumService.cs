using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Winmarchy.Services
{
    /// <summary>
    /// Real-time 20-bar audio spectrum analyzer powered by native Windows WASAPI Loopback Capture
    /// + 1024-point Radix-2 FFT (zero external dependencies, 0% CPU when paused/inactive).
    /// Falls back smoothly to a gentle wave animation if loopback audio is unavailable or silent.
    /// </summary>
    public class AudioSpectrumService : IDisposable
    {
        private static readonly Guid CLSID_MMDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly Guid IID_IAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
        private static readonly Guid IID_IAudioCaptureClient = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
        private static readonly Guid KSDATAFORMAT_SUBTYPE_IEEE_FLOAT = new Guid("00000003-0000-0010-8000-00aa00389b71");
        private static readonly Guid KSDATAFORMAT_SUBTYPE_PCM = new Guid("00000001-0000-0010-8000-00aa00389b71");

        private const int eRender = 0;
        private const int eConsole = 0;
        private const int eMultimedia = 1;
        private const uint CLSCTX_ALL = 23;
        private const int AUDCLNT_SHAREMODE_SHARED = 0;
        private const uint AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000;
        private const uint AUDCLNT_BUFFERFLAGS_SILENT = 0x00000002;
        private const int AUDCLNT_E_DEVICE_INVALIDATED = unchecked((int)0x88890004);
        private const ushort WAVE_FORMAT_PCM = 1;
        private const ushort WAVE_FORMAT_IEEE_FLOAT = 3;
        private const ushort WAVE_FORMAT_EXTENSIBLE = 0xFFFE;

        private const int FftSize = 1024;
        private const int BarCount = 20;

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IntPtr ppDevices);
            [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
            [PreserveSig] int OpenPropertyStore(uint stgmAccess, out IntPtr ppProperties);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
            [PreserveSig] int GetState(out uint pdwState);
        }

        [ComImport]
        [Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioClient
        {
            [PreserveSig] int Initialize(int shareMode, uint streamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, ref Guid audioSessionGuid);
            [PreserveSig] int GetBufferSize(out uint pNumBufferFrames);
            [PreserveSig] int GetStreamLatency(out long phnsLatency);
            [PreserveSig] int GetCurrentPadding(out uint pNumPaddingFrames);
            [PreserveSig] int IsFormatSupported(int shareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
            [PreserveSig] int GetMixFormat(out IntPtr ppDeviceFormat);
            [PreserveSig] int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
            [PreserveSig] int Start();
            [PreserveSig] int Stop();
            [PreserveSig] int Reset();
            [PreserveSig] int SetEventHandle(IntPtr eventHandle);
            [PreserveSig] int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        }

        [ComImport]
        [Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioCaptureClient
        {
            [PreserveSig] int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
            [PreserveSig] int ReleaseBuffer(uint numFramesRead);
            [PreserveSig] int GetNextPacketSize(out uint pNumFramesInNextPacket);
        }

        private readonly object _lock = new object();
        private readonly double[] _levels20 = new double[BarCount]
        {
            0.16, 0.22, 0.30, 0.38, 0.48, 0.56, 0.65, 0.74, 0.80, 0.78,
            0.76, 0.72, 0.64, 0.56, 0.48, 0.40, 0.34, 0.28, 0.22, 0.16
        };
        private readonly double[] _hannWindow = new double[FftSize];

        private Thread _workerThread;
        private volatile bool _active;
        private volatile bool _disposed;

        public event Action<double[]> LevelsUpdated;

        public AudioSpectrumService()
        {
            for (int i = 0; i < FftSize; i++)
            {
                _hannWindow[i] = 0.5 * (1.0 - Math.Cos((2.0 * Math.PI * i) / (FftSize - 1)));
            }
        }

        public double[] GetLevels20()
        {
            var copy = new double[BarCount];
            lock (_lock)
            {
                Array.Copy(_levels20, copy, BarCount);
            }
            return copy;
        }

        public static double[] CollapseTo5Bars(double[] levels20)
        {
            var bars5 = new double[5];
            if (levels20 == null || levels20.Length < 20)
            {
                bars5[0] = 0.16; bars5[1] = 0.24; bars5[2] = 0.34; bars5[3] = 0.24; bars5[4] = 0.16;
                return bars5;
            }

            for (int g = 0; g < 5; g++)
            {
                int b = g * 4;
                bars5[g] = (levels20[b] + levels20[b + 1] + levels20[b + 2] + levels20[b + 3]) * 0.25;
            }
            return bars5;
        }

        public void SetActive(bool active)
        {
            if (_disposed) return;

            lock (_lock)
            {
                if (_active == active) return;
                _active = active;

                if (active)
                {
                    if (_workerThread == null || !_workerThread.IsAlive)
                    {
                        StartWorkerLocked();
                    }
                }
            }
        }

        private void StartWorkerLocked()
        {
            _workerThread = new Thread(CaptureLoop);
            _workerThread.IsBackground = true;
            _workerThread.Priority = ThreadPriority.BelowNormal;
            _workerThread.SetApartmentState(ApartmentState.MTA);
            _workerThread.Start();
        }

        public void Dispose()
        {
            _disposed = true;
            _active = false;
        }

        private void CaptureLoop()
        {
            var ring = new float[FftSize];
            int ringPos = 0;
            var fftReal = new double[FftSize];
            var fftImag = new double[FftSize];
            var smoothed = new double[BarCount];
            for (int i = 0; i < BarCount; i++) smoothed[i] = 0.12;

            double autoGain = 1.0;
            double fallbackPhase = 0.0;
            DateTime lastRealAudioUtc = DateTime.MinValue;
            DateTime lastDeviceCheckUtc = DateTime.UtcNow;

            IMMDeviceEnumerator enumerator = null;
            IMMDevice device = null;
            IAudioClient audioClient = null;
            IAudioCaptureClient captureClient = null;
            string currentDeviceId = null;

            int channels = 2;
            int sampleRate = 48000;
            int bitsPerSample = 32;
            bool isFloat = true;
            int blockAlign = 8;

            try
            {
                while (_active && !_disposed)
                {
                    // Initialize WASAPI loopback if not ready
                    if (captureClient == null)
                    {
                        ReleaseWasapi(ref captureClient, ref audioClient, ref device, ref enumerator);
                        TryOpenLoopback(
                            out enumerator, out device, out audioClient, out captureClient, out currentDeviceId,
                            out channels, out sampleRate, out bitsPerSample, out isFloat, out blockAlign);
                        lastDeviceCheckUtc = DateTime.UtcNow;
                    }

                    bool gotRealSignal = false;

                    if (captureClient != null)
                    {
                        try
                        {
                            // Periodically verify default render endpoint didn't change
                            if ((DateTime.UtcNow - lastDeviceCheckUtc).TotalMilliseconds > 2500)
                            {
                                lastDeviceCheckUtc = DateTime.UtcNow;
                                string activeId = GetDefaultRenderDeviceId(enumerator);
                                if (!string.IsNullOrEmpty(activeId) &&
                                    !string.Equals(activeId, currentDeviceId, StringComparison.OrdinalIgnoreCase))
                                {
                                    ReleaseWasapi(ref captureClient, ref audioClient, ref device, ref enumerator);
                                    continue;
                                }
                            }

                            uint packetLength = 0;
                            int hr = captureClient.GetNextPacketSize(out packetLength);
                            if (hr == AUDCLNT_E_DEVICE_INVALIDATED)
                            {
                                ReleaseWasapi(ref captureClient, ref audioClient, ref device, ref enumerator);
                                continue;
                            }

                            double peakSample = 0.0;
                            int totalFramesRead = 0;

                            while (hr == 0 && packetLength > 0 && totalFramesRead < FftSize * 4)
                            {
                                IntPtr dataPtr;
                                uint framesAvailable;
                                uint flags;
                                ulong devPos;
                                ulong qpcPos;

                                hr = captureClient.GetBuffer(out dataPtr, out framesAvailable, out flags, out devPos, out qpcPos);
                                if (hr != 0)
                                {
                                    if (hr == AUDCLNT_E_DEVICE_INVALIDATED)
                                    {
                                        ReleaseWasapi(ref captureClient, ref audioClient, ref device, ref enumerator);
                                    }
                                    break;
                                }

                                try
                                {
                                    bool silent = (flags & AUDCLNT_BUFFERFLAGS_SILENT) != 0 || dataPtr == IntPtr.Zero;
                                    int count = (int)framesAvailable;
                                    totalFramesRead += count;

                                    if (silent)
                                    {
                                        for (int f = 0; f < count; f++)
                                        {
                                            ring[ringPos] = 0f;
                                            ringPos = (ringPos + 1) & (FftSize - 1);
                                        }
                                    }
                                    else
                                    {
                                        int byteCount = count * blockAlign;
                                        var rawBytes = new byte[byteCount];
                                        Marshal.Copy(dataPtr, rawBytes, 0, byteCount);

                                        int chCount = Math.Max(1, channels);
                                        for (int f = 0; f < count; f++)
                                        {
                                            int frameOffset = f * blockAlign;
                                            float mono = 0f;

                                            if (isFloat && bitsPerSample == 32)
                                            {
                                                for (int c = 0; c < chCount; c++)
                                                {
                                                    int off = frameOffset + c * 4;
                                                    if (off + 4 <= byteCount)
                                                        mono += BitConverter.ToSingle(rawBytes, off);
                                                }
                                                mono /= chCount;
                                            }
                                            else if (!isFloat && bitsPerSample == 16)
                                            {
                                                for (int c = 0; c < chCount; c++)
                                                {
                                                    int off = frameOffset + c * 2;
                                                    if (off + 2 <= byteCount)
                                                        mono += BitConverter.ToInt16(rawBytes, off) / 32768f;
                                                }
                                                mono /= chCount;
                                            }

                                            double absM = Math.Abs(mono);
                                            if (absM > peakSample) peakSample = absM;

                                            ring[ringPos] = mono;
                                            ringPos = (ringPos + 1) & (FftSize - 1);
                                        }
                                    }
                                }
                                finally
                                {
                                    try { captureClient.ReleaseBuffer(framesAvailable); } catch { }
                                }

                                if (captureClient == null) break;
                                hr = captureClient.GetNextPacketSize(out packetLength);
                            }

                            if (peakSample > 0.0008)
                            {
                                gotRealSignal = true;
                                lastRealAudioUtc = DateTime.UtcNow;

                                // Prepare Hann-windowed FFT input
                                for (int i = 0; i < FftSize; i++)
                                {
                                    int idx = (ringPos + i) & (FftSize - 1);
                                    fftReal[i] = ring[idx] * _hannWindow[i];
                                    fftImag[i] = 0.0;
                                }

                                RunFft(fftReal, fftImag);

                                // 20 log-spaced bands from 50 Hz to 14 kHz (mirrors cava)
                                double minFreq = 50.0;
                                double maxFreq = Math.Min(14000.0, sampleRate * 0.45);
                                double logRatio = Math.Pow(maxFreq / minFreq, 1.0 / BarCount);
                                double binHz = (double)sampleRate / FftSize;

                                double frameMax = 0.0;
                                var rawBands = new double[BarCount];

                                for (int b = 0; b < BarCount; b++)
                                {
                                    double fLo = minFreq * Math.Pow(logRatio, b);
                                    double fHi = minFreq * Math.Pow(logRatio, b + 1);
                                    int kLo = Math.Max(1, (int)Math.Floor(fLo / binHz));
                                    int kHi = Math.Min((FftSize / 2) - 1, Math.Max(kLo, (int)Math.Ceiling(fHi / binHz)));

                                    double sumSq = 0.0;
                                    int bins = 0;
                                    for (int k = kLo; k <= kHi; k++)
                                    {
                                        double mag = Math.Sqrt(fftReal[k] * fftReal[k] + fftImag[k] * fftImag[k]) / (FftSize * 0.5);
                                        sumSq += mag * mag;
                                        bins++;
                                    }

                                    // Slight high-frequency tilt compensation so highs dance evenly with bass
                                    double tilt = 1.0 + (b / (double)BarCount) * 1.45;
                                    double rms = bins > 0 ? Math.Sqrt(sumSq / bins) * tilt : 0.0;
                                    rawBands[b] = rms;
                                    if (rms > frameMax) frameMax = rms;
                                }

                                // Auto-sensitivity (similar to cava autosens = 1)
                                if (frameMax > 0.0005)
                                {
                                    double targetGain = 0.85 / frameMax;
                                    targetGain = Math.Max(0.8, Math.Min(65.0, targetGain));
                                    double alpha = targetGain < autoGain ? 0.25 : 0.03;
                                    autoGain = autoGain + (targetGain - autoGain) * alpha;
                                }

                                for (int b = 0; b < BarCount; b++)
                                {
                                    double scaled = Math.Max(0.0, Math.Min(1.0, rawBands[b] * autoGain));
                                    double curved = Math.Max(0.08, Math.Min(1.0, Math.Pow(scaled, 0.85)));

                                    // Fast attack, smooth decay (VU feel)
                                    if (curved >= smoothed[b])
                                        smoothed[b] = smoothed[b] + (curved - smoothed[b]) * 0.65;
                                    else
                                        smoothed[b] = smoothed[b] + (curved - smoothed[b]) * 0.26;
                                }

                                PublishLevels(smoothed);
                            }
                        }
                        catch
                        {
                            ReleaseWasapi(ref captureClient, ref audioClient, ref device, ref enumerator);
                        }
                    }

                    // Smooth fallback wave animation if no loopback signal for > 1200ms (identical to omarchy-bar-music)
                    if (!gotRealSignal)
                    {
                        double sinceRealMs = (DateTime.UtcNow - lastRealAudioUtc).TotalMilliseconds;
                        if (sinceRealMs >= 1200.0)
                        {
                            fallbackPhase += 0.13;
                            for (int i = 0; i < BarCount; i++)
                            {
                                double wave = 0.18 + 0.74 * Math.Abs(Math.Sin(fallbackPhase * (0.88 + (i % 4) * 0.13) + i * 0.42));
                                smoothed[i] = smoothed[i] + (Math.Min(1.0, wave) - smoothed[i]) * 0.35;
                            }
                            PublishLevels(smoothed);
                        }
                        else
                        {
                            // Smoothly decay down between brief silences
                            for (int i = 0; i < BarCount; i++)
                            {
                                smoothed[i] = Math.Max(0.08, smoothed[i] * 0.86);
                            }
                            PublishLevels(smoothed);
                        }
                    }

                    Thread.Sleep(33); // ~30 FPS
                }
            }
            finally
            {
                ReleaseWasapi(ref captureClient, ref audioClient, ref device, ref enumerator);
                lock (_lock)
                {
                    _workerThread = null;
                    if (_active && !_disposed)
                    {
                        StartWorkerLocked();
                    }
                }
            }
        }

        private void PublishLevels(double[] levels)
        {
            var snapshot = new double[BarCount];
            lock (_lock)
            {
                Array.Copy(levels, _levels20, BarCount);
                Array.Copy(levels, snapshot, BarCount);
            }

            var handler = LevelsUpdated;
            if (handler != null)
            {
                try { handler(snapshot); } catch { }
            }
        }

        private static bool TryOpenLoopback(
            out IMMDeviceEnumerator enumerator,
            out IMMDevice device,
            out IAudioClient audioClient,
            out IAudioCaptureClient captureClient,
            out string deviceId,
            out int channels,
            out int sampleRate,
            out int bitsPerSample,
            out bool isFloat,
            out int blockAlign)
        {
            enumerator = null;
            device = null;
            audioClient = null;
            captureClient = null;
            deviceId = null;
            channels = 2;
            sampleRate = 48000;
            bitsPerSample = 32;
            isFloat = true;
            blockAlign = 8;

            IntPtr formatPtr = IntPtr.Zero;
            try
            {
                var enumType = Type.GetTypeFromCLSID(CLSID_MMDeviceEnumerator);
                enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(enumType);
                int hr = enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out device);
                if (hr != 0 || device == null)
                {
                    hr = enumerator.GetDefaultAudioEndpoint(eRender, eConsole, out device);
                    if (hr != 0 || device == null) return false;
                }

                device.GetId(out deviceId);

                Guid iidClient = IID_IAudioClient;
                object clientObj;
                hr = device.Activate(ref iidClient, CLSCTX_ALL, IntPtr.Zero, out clientObj);
                if (hr != 0 || clientObj == null) return false;
                audioClient = (IAudioClient)clientObj;

                hr = audioClient.GetMixFormat(out formatPtr);
                if (hr != 0 || formatPtr == IntPtr.Zero) return false;

                ushort formatTag = (ushort)Marshal.ReadInt16(formatPtr, 0);
                channels = (ushort)Marshal.ReadInt16(formatPtr, 2);
                sampleRate = Marshal.ReadInt32(formatPtr, 4);
                blockAlign = (ushort)Marshal.ReadInt16(formatPtr, 12);
                bitsPerSample = (ushort)Marshal.ReadInt16(formatPtr, 14);
                ushort cbSize = (ushort)Marshal.ReadInt16(formatPtr, 16);

                if (formatTag == WAVE_FORMAT_IEEE_FLOAT)
                {
                    isFloat = true;
                }
                else if (formatTag == WAVE_FORMAT_PCM)
                {
                    isFloat = false;
                }
                else if (formatTag == WAVE_FORMAT_EXTENSIBLE && cbSize >= 22)
                {
                    var guidBytes = new byte[16];
                    Marshal.Copy(new IntPtr(formatPtr.ToInt64() + 24), guidBytes, 0, 16);
                    var subFormat = new Guid(guidBytes);
                    if (subFormat == KSDATAFORMAT_SUBTYPE_IEEE_FLOAT)
                        isFloat = true;
                    else if (subFormat == KSDATAFORMAT_SUBTYPE_PCM)
                        isFloat = false;
                    else
                        return false;
                }
                else
                {
                    return false;
                }

                Guid sessionGuid = Guid.Empty;
                long bufferDuration = 500000; // 50 ms in 100-ns units
                hr = audioClient.Initialize(
                    AUDCLNT_SHAREMODE_SHARED,
                    AUDCLNT_STREAMFLAGS_LOOPBACK,
                    bufferDuration,
                    0,
                    formatPtr,
                    ref sessionGuid);
                if (hr != 0) return false;

                Guid iidCapture = IID_IAudioCaptureClient;
                object captureObj;
                hr = audioClient.GetService(ref iidCapture, out captureObj);
                if (hr != 0 || captureObj == null) return false;
                captureClient = (IAudioCaptureClient)captureObj;

                hr = audioClient.Start();
                if (hr != 0) return false;

                return true;
            }
            catch
            {
                ReleaseWasapi(ref captureClient, ref audioClient, ref device, ref enumerator);
                return false;
            }
            finally
            {
                if (formatPtr != IntPtr.Zero)
                {
                    try { Marshal.FreeCoTaskMem(formatPtr); } catch { }
                }
            }
        }

        private static string GetDefaultRenderDeviceId(IMMDeviceEnumerator enumerator)
        {
            if (enumerator == null) return null;
            IMMDevice dev = null;
            try
            {
                int hr = enumerator.GetDefaultAudioEndpoint(eRender, eMultimedia, out dev);
                if (hr != 0 || dev == null) return null;
                string id;
                dev.GetId(out id);
                return id;
            }
            catch
            {
                return null;
            }
            finally
            {
                if (dev != null)
                {
                    try { Marshal.ReleaseComObject(dev); } catch { }
                }
            }
        }

        private static void ReleaseWasapi(
            ref IAudioCaptureClient captureClient,
            ref IAudioClient audioClient,
            ref IMMDevice device,
            ref IMMDeviceEnumerator enumerator)
        {
            if (audioClient != null)
            {
                try { audioClient.Stop(); } catch { }
            }
            if (captureClient != null)
            {
                try { Marshal.ReleaseComObject(captureClient); } catch { }
                captureClient = null;
            }
            if (audioClient != null)
            {
                try { Marshal.ReleaseComObject(audioClient); } catch { }
                audioClient = null;
            }
            if (device != null)
            {
                try { Marshal.ReleaseComObject(device); } catch { }
                device = null;
            }
            if (enumerator != null)
            {
                try { Marshal.ReleaseComObject(enumerator); } catch { }
                enumerator = null;
            }
        }

        private static void RunFft(double[] real, double[] imag)
        {
            int n = real.Length;
            int j = 0;
            for (int i = 0; i < n; i++)
            {
                if (i < j)
                {
                    double tr = real[i]; real[i] = real[j]; real[j] = tr;
                    double ti = imag[i]; imag[i] = imag[j]; imag[j] = ti;
                }
                int bit = n >> 1;
                while (bit > 0 && (j & bit) != 0)
                {
                    j ^= bit;
                    bit >>= 1;
                }
                j |= bit;
            }

            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2.0 * Math.PI / len;
                double wLenR = Math.Cos(ang);
                double wLenI = Math.Sin(ang);
                int half = len >> 1;

                for (int i = 0; i < n; i += len)
                {
                    double wr = 1.0;
                    double wi = 0.0;
                    for (int k = 0; k < half; k++)
                    {
                        int u = i + k;
                        int v = u + half;
                        double vr = real[v] * wr - imag[v] * wi;
                        double vi = real[v] * wi + imag[v] * wr;

                        real[v] = real[u] - vr;
                        imag[v] = imag[u] - vi;
                        real[u] += vr;
                        imag[u] += vi;

                        double nextWr = wr * wLenR - wi * wLenI;
                        wi = wr * wLenI + wi * wLenR;
                        wr = nextWr;
                    }
                }
            }
        }
    }
}
