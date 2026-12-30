using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Winmarchy.Services
{
    public class WhatsAppState
    {
        public bool Installed { get; set; }
        public bool Running { get; set; }
        public string ConnectionState { get; set; }
        public int UnreadTotal { get; set; }
        public string LastSender { get; set; }
        public string LastPreview { get; set; }

        public WhatsAppState()
        {
            ConnectionState = "stopped";
        }

        public string TooltipText
        {
            get
            {
                if (!Installed)
                {
                    return "WhatsApp Widget · No instalado en %LOCALAPPDATA%\\whatsapp-widget-win";
                }

                string statusLabel;
                if (ConnectionState == "connected")
                {
                    statusLabel = UnreadTotal > 0
                        ? string.Format("Conectado · {0} sin leer", UnreadTotal)
                        : "Conectado";
                }
                else if (ConnectionState == "qr")
                {
                    statusLabel = "Pendiente de vincular (escanear QR)";
                }
                else if (ConnectionState == "connecting")
                {
                    statusLabel = "Conectando...";
                }
                else if (ConnectionState == "offline")
                {
                    statusLabel = "Iniciando daemon...";
                }
                else
                {
                    statusLabel = "Detenido";
                }

                var sb = new StringBuilder();
                sb.Append("WhatsApp Widget · ");
                sb.Append(statusLabel);

                if (!string.IsNullOrEmpty(LastSender) && UnreadTotal > 0)
                {
                    string preview = LastPreview ?? string.Empty;
                    if (preview.Length > 60) preview = preview.Substring(0, 57) + "...";
                    sb.Append("\n");
                    sb.Append(LastSender);
                    if (!string.IsNullOrEmpty(preview))
                    {
                        sb.Append(": ");
                        sb.Append(preview);
                    }
                }

                sb.Append("\nClic izq: abrir/ocultar · Clic der: opciones");
                return sb.ToString();
            }
        }

        public WhatsAppState Clone()
        {
            return new WhatsAppState
            {
                Installed = Installed,
                Running = Running,
                ConnectionState = ConnectionState,
                UnreadTotal = UnreadTotal,
                LastSender = LastSender,
                LastPreview = LastPreview
            };
        }
    }

    /// <summary>
    /// Integrates the user-space WhatsApp Widget (%LOCALAPPDATA%\whatsapp-widget-win)
    /// into Winmarchy via its existing named IPC events and loopback status API.
    /// </summary>
    public class WhatsAppService : IDisposable
    {
        private const string ToggleEventName = "Local\\WhatsAppWidgetWin_ToggleEvent_v1";
        private const string QuitEventName = "Local\\WhatsAppWidgetWin_QuitEvent_v1";

        private readonly object _sync = new object();
        private readonly Timer _pollTimer;
        private readonly Timer _focusWatchTimer;
        private readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private string _runtimeDir;
        private string _trayExePath;
        private int _port = 47821;
        private bool _enabled;
        private bool _disposed;
        private volatile bool _pollBusy;
        private bool _hasPolled;
        private bool _wasMouseDown;
        private DateTime _watchStartedUtc = DateTime.MinValue;
        private DateTime _lastAutoHiddenUtc = DateTime.MinValue;
        private WhatsAppState _currentState = new WhatsAppState();

        public event Action<WhatsAppState> StateChanged;

        public WhatsAppService()
        {
            LoadRuntimeConfig();
            _currentState.Installed = File.Exists(_trayExePath);
            _pollTimer = new Timer(OnPollTick, null, Timeout.Infinite, Timeout.Infinite);
            _focusWatchTimer = new Timer(OnFocusWatchTick, null, Timeout.Infinite, Timeout.Infinite);
        }

        public string RuntimeDir
        {
            get { return _runtimeDir; }
        }

        public WhatsAppState GetState()
        {
            lock (_sync)
            {
                return _currentState.Clone();
            }
        }

        public void SetEnabled(bool enabled)
        {
            if (_disposed) return;
            lock (_sync)
            {
                _enabled = enabled;
                if (enabled)
                {
                    _pollTimer.Change(100, 2500);
                }
                else
                {
                    _pollTimer.Change(Timeout.Infinite, Timeout.Infinite);
                }
            }
            RaiseStateChanged(GetState());
        }

        public void RefreshNow()
        {
            if (_disposed) return;
            ThreadPool.QueueUserWorkItem(_ => PollOnce());
        }

        public void TogglePanel()
        {
            if (_disposed) return;
            if ((DateTime.UtcNow - _lastAutoHiddenUtc).TotalMilliseconds < 350)
            {
                return;
            }
            LoadRuntimeConfig();

            if (TrySignalEvent(ToggleEventName))
            {
                StartFocusWatch();
                ScheduleQuickPoll(600);
                return;
            }

            if (File.Exists(_trayExePath))
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = _trayExePath,
                        Arguments = "--show",
                        WorkingDirectory = _runtimeDir,
                        UseShellExecute = true
                    };
                    Process.Start(psi);
                    StartFocusWatch();
                    ScheduleQuickPoll(1200);
                }
                catch { }
            }
        }

        public void StartBackground()
        {
            if (_disposed) return;
            LoadRuntimeConfig();

            if (IsEventOpen(ToggleEventName))
            {
                ScheduleQuickPoll(400);
                return;
            }

            if (File.Exists(_trayExePath))
            {
                try
                {
                    var psi = new ProcessStartInfo
                    {
                        FileName = _trayExePath,
                        WorkingDirectory = _runtimeDir,
                        UseShellExecute = true
                    };
                    Process.Start(psi);
                    ScheduleQuickPoll(1500);
                }
                catch { }
            }
        }

        public void StopWidget()
        {
            if (_disposed) return;
            TrySignalEvent(QuitEventName);
            ScheduleQuickPoll(1000);
        }

        public void OpenRuntimeFolder()
        {
            if (_disposed) return;
            try
            {
                if (!string.IsNullOrEmpty(_runtimeDir) && Directory.Exists(_runtimeDir))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "explorer.exe",
                        Arguments = "\"" + _runtimeDir + "\"",
                        UseShellExecute = true
                    });
                }
            }
            catch { }
        }

        private void ScheduleQuickPoll(int delayMs)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    Thread.Sleep(delayMs);
                    if (!_disposed) PollOnce();
                }
                catch { }
            });
        }

        private void LoadRuntimeConfig()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string dir = Path.Combine(localAppData, "whatsapp-widget-win");
            int port = 47821;

            try
            {
                string runtimeJson = Path.Combine(dir, "runtime.json");
                if (File.Exists(runtimeJson))
                {
                    string raw = File.ReadAllText(runtimeJson, Encoding.UTF8);
                    var data = _json.Deserialize<Dictionary<string, object>>(raw);
                    if (data != null)
                    {
                        if (data.ContainsKey("runtimeDir") && data["runtimeDir"] != null)
                        {
                            string cfgDir = data["runtimeDir"].ToString();
                            if (!string.IsNullOrEmpty(cfgDir)) dir = cfgDir;
                        }
                        if (data.ContainsKey("port") && data["port"] != null)
                        {
                            int parsed;
                            if (int.TryParse(data["port"].ToString(), out parsed) && parsed > 0 && parsed < 65536)
                            {
                                port = parsed;
                            }
                        }
                    }
                }
            }
            catch { }

            lock (_sync)
            {
                _runtimeDir = dir;
                _port = port;
                _trayExePath = Path.Combine(dir, "WhatsAppTray.exe");
            }
        }

        private void OnPollTick(object state)
        {
            if (_disposed || !_enabled) return;
            PollOnce();
        }

        private void PollOnce()
        {
            if (_disposed || _pollBusy) return;
            _pollBusy = true;

            try
            {
                string trayPath;
                int port;
                lock (_sync)
                {
                    trayPath = _trayExePath;
                    port = _port;
                }

                var next = new WhatsAppState();
                next.Installed = !string.IsNullOrEmpty(trayPath) && File.Exists(trayPath);

                try
                {
                    var req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/api/status");
                    req.Timeout = 1000;
                    req.ReadWriteTimeout = 1000;
                    req.Method = "GET";

                    string body;
                    using (var res = (HttpWebResponse)req.GetResponse())
                    using (var reader = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
                    {
                        body = reader.ReadToEnd();
                    }

                    var data = _json.Deserialize<Dictionary<string, object>>(body);
                    string rawState = (data != null && data.ContainsKey("state") && data["state"] != null)
                        ? data["state"].ToString().ToLowerInvariant()
                        : "connecting";

                    if (rawState == "open" || rawState == "connected") rawState = "connected";
                    else if (rawState == "qr") rawState = "qr";
                    else if (rawState == "offline") rawState = "offline";
                    else rawState = "connecting";

                    int unread = 0;
                    if (data != null && data.ContainsKey("unreadTotal") && data["unreadTotal"] != null)
                    {
                        try { unread = Math.Max(0, Convert.ToInt32(data["unreadTotal"])); } catch { }
                    }

                    string lastSender = null;
                    string lastPreview = null;
                    if (data != null && data.ContainsKey("lastIncoming") && data["lastIncoming"] is Dictionary<string, object>)
                    {
                        var inc = (Dictionary<string, object>)data["lastIncoming"];
                        if (inc.ContainsKey("sender") && inc["sender"] != null) lastSender = inc["sender"].ToString();
                        if (inc.ContainsKey("text") && inc["text"] != null) lastPreview = inc["text"].ToString();
                    }

                    next.Running = true;
                    next.ConnectionState = rawState;
                    next.UnreadTotal = unread;
                    next.LastSender = lastSender;
                    next.LastPreview = lastPreview;
                }
                catch
                {
                    bool trayRunning = IsEventOpen(ToggleEventName);
                    if (!trayRunning)
                    {
                        try
                        {
                            trayRunning = Process.GetProcessesByName("WhatsAppTray").Length > 0;
                        }
                        catch { }
                    }

                    next.Running = trayRunning;
                    next.ConnectionState = trayRunning ? "offline" : "stopped";
                    next.UnreadTotal = 0;
                }

                bool changed = false;
                WhatsAppState snapshot;
                lock (_sync)
                {
                    if (!_hasPolled ||
                        _currentState.Installed != next.Installed ||
                        _currentState.Running != next.Running ||
                        _currentState.ConnectionState != next.ConnectionState ||
                        _currentState.UnreadTotal != next.UnreadTotal ||
                        _currentState.LastSender != next.LastSender ||
                        _currentState.LastPreview != next.LastPreview)
                    {
                        _currentState = next;
                        _hasPolled = true;
                        changed = true;
                    }
                    snapshot = _currentState.Clone();
                }

                if (changed)
                {
                    RaiseStateChanged(snapshot);
                }
            }
            catch { }
            finally
            {
                _pollBusy = false;
            }
        }

        private static bool TrySignalEvent(string name)
        {
            try
            {
                using (var ev = EventWaitHandle.OpenExisting(name))
                {
                    ev.Set();
                    return true;
                }
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                return false;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsEventOpen(string name)
        {
            try
            {
                using (var ev = EventWaitHandle.OpenExisting(name))
                {
                    return ev != null;
                }
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                return false;
            }
            catch
            {
                return false;
            }
        }

        private void RaiseStateChanged(WhatsAppState state)
        {
            var handler = StateChanged;
            if (handler != null)
            {
                try { handler(state); } catch { }
            }
        }

        private void StartFocusWatch()
        {
            _wasMouseDown = true;
            _watchStartedUtc = DateTime.UtcNow;
            try { _focusWatchTimer.Change(100, 50); } catch { }
        }

        private void StopFocusWatch()
        {
            try { _focusWatchTimer.Change(Timeout.Infinite, Timeout.Infinite); } catch { }
        }

        private void OnFocusWatchTick(object state)
        {
            if (_disposed) return;
            try
            {
                IntPtr widgetHwnd = FindVisibleWidgetWindow();
                if (widgetHwnd == IntPtr.Zero)
                {
                    if ((DateTime.UtcNow - _watchStartedUtc).TotalMilliseconds > 12000)
                    {
                        StopFocusWatch();
                    }
                    return;
                }

                const int VK_LBUTTON = 0x01;
                const int VK_RBUTTON = 0x02;
                bool mouseDown = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0 ||
                                 (GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0;

                bool justPressed = mouseDown && !_wasMouseDown;
                _wasMouseDown = mouseDown;

                if (!justPressed) return;
                if ((DateTime.UtcNow - _watchStartedUtc).TotalMilliseconds < 400) return;

                POINT pt;
                RECT rect;
                if (!GetCursorPos(out pt) || !GetWindowRect(widgetHwnd, out rect)) return;

                bool insideWidget = pt.X >= rect.Left && pt.X <= rect.Right &&
                                    pt.Y >= rect.Top && pt.Y <= rect.Bottom;

                if (!insideWidget)
                {
                    StopFocusWatch();
                    _lastAutoHiddenUtc = DateTime.UtcNow;
                    TrySignalEvent(ToggleEventName);
                    ScheduleQuickPoll(300);
                }
            }
            catch { }
        }

        private static IntPtr FindVisibleWidgetWindow()
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((hwnd, lParam) =>
            {
                if (!IsWindowVisible(hwnd)) return true;
                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                if (string.Equals(GetProcessNameSafe(pid), "WhatsAppTray", StringComparison.OrdinalIgnoreCase))
                {
                    found = hwnd;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        private static string GetProcessNameSafe(uint pid)
        {
            try
            {
                using (var p = Process.GetProcessById((int)pid))
                {
                    return p.ProcessName;
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            StopFocusWatch();
            try { _focusWatchTimer.Dispose(); } catch { }
            try { _pollTimer.Change(Timeout.Infinite, Timeout.Infinite); } catch { }
            try { _pollTimer.Dispose(); } catch { }
        }
    }
}
