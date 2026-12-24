using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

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
                    return "WhatsApp · No se encontró Edge/Chrome ni WhatsApp Desktop";
                }

                string statusLabel;
                if (Running)
                {
                    statusLabel = UnreadTotal > 0
                        ? string.Format("Abierto · {0} sin leer", UnreadTotal)
                        : "Abierto";
                }
                else
                {
                    statusLabel = "Listo (clic para abrir)";
                }

                var sb = new StringBuilder();
                sb.Append("WhatsApp · ");
                sb.Append(statusLabel);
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

        public bool EqualsState(WhatsAppState other)
        {
            if (other == null) return false;
            return Installed == other.Installed &&
                   Running == other.Running &&
                   string.Equals(ConnectionState, other.ConnectionState, StringComparison.Ordinal) &&
                   UnreadTotal == other.UnreadTotal;
        }
    }

    /// <summary>
    /// Integración nativa de WhatsApp para Winmarchy (sin dependencias externas):
    /// - Abre WhatsApp Web en una ventana tipo widget usando Edge/Chrome (--app=https://web.whatsapp.com)
    ///   con perfil persistente propio en %LOCALAPPDATA%\Winmarchy\WhatsAppWebProfile.
    /// - Si WhatsApp Desktop (Microsoft Store) ya está abierto, también lo detecta y permite alternar su ventana.
    /// - Lee el contador de mensajes no leídos "(N) WhatsApp" directamente del título de la ventana.
    /// </summary>
    public sealed class WhatsAppService : IDisposable
    {
        private const int PollIntervalMs = 2500;
        private const string WhatsAppWebUrl = "https://web.whatsapp.com";
        private const int SwMinimize = 6;
        private const int SwRestore = 9;
        private const int SwShow = 5;

        private static readonly Regex UnreadPrefixRegex = new Regex(@"^\((\d+)\)\s+", RegexOptions.Compiled);

        private readonly object _sync = new object();
        private WhatsAppState _currentState = new WhatsAppState();
        private Timer _pollTimer;
        private bool _enabled;
        private bool _disposed;
        private int _isPolling;

        public event Action<WhatsAppState> StateChanged;

        public WhatsAppService()
        {
            RefreshStateNow();
        }

        public void SetEnabled(bool enabled)
        {
            lock (_sync)
            {
                if (_disposed) return;
                _enabled = enabled;
                if (enabled)
                {
                    if (_pollTimer == null)
                    {
                        _pollTimer = new Timer(OnPollTick, null, 250, PollIntervalMs);
                    }
                }
                else
                {
                    if (_pollTimer != null)
                    {
                        _pollTimer.Dispose();
                        _pollTimer = null;
                    }
                }
            }
            if (enabled) RefreshStateNow();
        }

        public WhatsAppState GetState()
        {
            lock (_sync)
            {
                return _currentState.Clone();
            }
        }

        public void TogglePanel()
        {
            try
            {
                WindowMatch existing = FindWhatsAppWindow();
                if (existing != null)
                {
                    IntPtr fg = GetForegroundWindow();
                    if (fg == existing.Handle && !IsIconic(existing.Handle))
                    {
                        ShowWindow(existing.Handle, SwMinimize);
                    }
                    else
                    {
                        if (IsIconic(existing.Handle))
                        {
                            ShowWindow(existing.Handle, SwRestore);
                        }
                        else
                        {
                            ShowWindow(existing.Handle, SwShow);
                        }
                        SetForegroundWindow(existing.Handle);
                    }
                    ScheduleQuickPoll(350);
                    return;
                }

                StartWebWidget();
            }
            catch
            {
            }
        }

        public void StartBackground()
        {
            StartWebWidget();
        }

        public void StopWidget()
        {
            try
            {
                WindowMatch existing = FindWhatsAppWindow();
                if (existing != null)
                {
                    const uint WM_CLOSE = 0x0010;
                    PostMessage(existing.Handle, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                    ScheduleQuickPoll(500);
                }
            }
            catch
            {
            }
        }

        public void OpenRuntimeFolder()
        {
            try
            {
                string profileDir = GetProfileDirectory();
                Directory.CreateDirectory(profileDir);
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = "\"" + profileDir + "\"",
                    UseShellExecute = true
                });
            }
            catch
            {
            }
        }

        private void StartWebWidget()
        {
            string browserPath = FindChromiumAppBrowser();
            if (string.IsNullOrEmpty(browserPath)) return;

            string profileDir = GetProfileDirectory();
            Directory.CreateDirectory(profileDir);

            var psi = new ProcessStartInfo
            {
                FileName = browserPath,
                Arguments = string.Format(
                    "--app=\"{0}\" --user-data-dir=\"{1}\" --window-size=480,720 --no-first-run",
                    WhatsAppWebUrl,
                    profileDir),
                UseShellExecute = false
            };
            Process.Start(psi);
            ScheduleQuickPoll(1200);
        }

        private void ScheduleQuickPoll(int delayMs)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(delayMs);
                if (!_disposed) RefreshStateNow();
            });
        }

        private void OnPollTick(object state)
        {
            if (_disposed || !_enabled) return;
            RefreshStateNow();
        }

        private void RefreshStateNow()
        {
            if (Interlocked.Exchange(ref _isPolling, 1) == 1) return;
            try
            {
                bool hasBrowser = !string.IsNullOrEmpty(FindChromiumAppBrowser());
                WindowMatch win = FindWhatsAppWindow();

                var next = new WhatsAppState
                {
                    Installed = hasBrowser || win != null,
                    Running = win != null,
                    ConnectionState = win != null ? "connected" : "stopped",
                    UnreadTotal = win != null ? ParseUnreadFromTitle(win.Title) : 0
                };

                bool changed;
                lock (_sync)
                {
                    changed = !next.EqualsState(_currentState);
                    _currentState = next;
                }

                if (changed)
                {
                    var handler = StateChanged;
                    if (handler != null) handler(next.Clone());
                }
            }
            catch
            {
            }
            finally
            {
                Interlocked.Exchange(ref _isPolling, 0);
            }
        }

        private static int ParseUnreadFromTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return 0;
            Match m = UnreadPrefixRegex.Match(title);
            if (!m.Success) return 0;
            int count;
            return int.TryParse(m.Groups[1].Value, out count) ? count : 0;
        }

        private static string GetProfileDirectory()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(Path.Combine(localAppData, "Winmarchy"), "WhatsAppWebProfile");
        }

        private static string FindChromiumAppBrowser()
        {
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

            string[] candidates = new[]
            {
                Path.Combine(pf86, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(pf, @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(pf, @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(pf86, @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(local, @"Google\Chrome\Application\chrome.exe"),
                Path.Combine(local, @"BraveSoftware\Brave-Browser\Application\brave.exe"),
                Path.Combine(pf, @"BraveSoftware\Brave-Browser\Application\brave.exe")
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                if (!string.IsNullOrEmpty(candidates[i]) && File.Exists(candidates[i]))
                {
                    return candidates[i];
                }
            }
            return null;
        }

        private sealed class WindowMatch
        {
            public IntPtr Handle;
            public string Title;
        }

        private static WindowMatch FindWhatsAppWindow()
        {
            WindowMatch found = null;
            EnumWindows((hwnd, lParam) =>
            {
                if (!IsWindowVisible(hwnd)) return true;

                int len = GetWindowTextLength(hwnd);
                if (len <= 0 || len > 256) return true;

                var sb = new StringBuilder(len + 1);
                GetWindowText(hwnd, sb, sb.Capacity);
                string title = sb.ToString().Trim();

                if (!IsWhatsAppWindowTitle(title)) return true;

                uint pid;
                GetWindowThreadProcessId(hwnd, out pid);
                string procName = GetProcessNameSafe(pid);

                if (string.Equals(procName, "WhatsApp", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(procName, "msedge", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(procName, "chrome", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(procName, "brave", StringComparison.OrdinalIgnoreCase))
                {
                    found = new WindowMatch { Handle = hwnd, Title = title };
                    return false;
                }

                return true;
            }, IntPtr.Zero);

            return found;
        }

        private static bool IsWhatsAppWindowTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return false;
            string clean = UnreadPrefixRegex.Replace(title, string.Empty).Trim();
            return string.Equals(clean, "WhatsApp", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(clean, "WhatsApp Web", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetProcessNameSafe(uint pid)
        {
            try
            {
                using (Process p = Process.GetProcessById((int)pid))
                {
                    return p.ProcessName;
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                if (_disposed) return;
                _disposed = true;
                if (_pollTimer != null)
                {
                    _pollTimer.Dispose();
                    _pollTimer = null;
                }
            }
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    }
}
