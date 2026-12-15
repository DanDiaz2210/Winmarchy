using System;
using System.Drawing;
using System.Media;
using System.Threading;
using System.Windows.Forms;
using Winmarchy.Models;

namespace Winmarchy.Services
{
    public class PomodoroState
    {
        public int FocusMinutes { get; set; }
        public int BreakMinutes { get; set; }
        public bool AutoStart { get; set; }
        public bool IsBreak { get; set; }
        public bool Running { get; set; }
        public int RemainingSeconds { get; set; }

        public string FormattedTime
        {
            get
            {
                int total = Math.Max(0, RemainingSeconds);
                int mins = total / 60;
                int secs = total % 60;
                return string.Format("{0:D2}:{1:D2}", mins, secs);
            }
        }

        public string PhaseLabel
        {
            get { return IsBreak ? "Descanso" : "Enfoque"; }
        }

        public string TooltipText
        {
            get
            {
                string status = Running ? "En marcha" : "En pausa";
                return string.Format(
                    "Pomodoro · {0} ({1})\nClic izq: {2} · Clic der: Reiniciar · 󰒓 / Clic medio: Configurar",
                    PhaseLabel,
                    status,
                    Running ? "Pausar" : "Iniciar");
            }
        }

        public PomodoroState Clone()
        {
            return new PomodoroState
            {
                FocusMinutes = FocusMinutes,
                BreakMinutes = BreakMinutes,
                AutoStart = AutoStart,
                IsBreak = IsBreak,
                Running = Running,
                RemainingSeconds = RemainingSeconds
            };
        }
    }

    /// <summary>
    /// Shared Pomodoro timer engine (synced across all monitors & popup),
    /// matching omarchy-bar-pomodoro behavior with native Windows desktop notifications.
    /// </summary>
    public class PomodoroService : IDisposable
    {
        private readonly object _sync = new object();
        private readonly BarConfig _config;
        private readonly System.Threading.Timer _timer;

        private int _focusMinutes = 25;
        private int _breakMinutes = 5;
        private bool _autoStart = true;
        private bool _isBreak;
        private bool _running;
        private int _remainingSeconds = 25 * 60;
        private bool _userModifiedTimer;
        private bool _enabled;
        private bool _disposed;

        public event Action<PomodoroState> StateChanged;

        public PomodoroService(BarConfig config)
        {
            _config = config;
            LoadFromConfig(config);
            _timer = new System.Threading.Timer(OnTick, null, Timeout.Infinite, Timeout.Infinite);
        }

        public void LoadFromConfig(BarConfig config)
        {
            if (config == null) return;
            lock (_sync)
            {
                int rawFocus = config.PomodoroFocusMinutes > 0 ? config.PomodoroFocusMinutes : 25;
                int rawBreak = config.PomodoroBreakMinutes > 0 ? config.PomodoroBreakMinutes : 5;
                int nextFocus = Clamp(rawFocus, 1, 180);
                int nextBreak = Clamp(rawBreak, 1, 60);
                bool nextAuto = config.PomodoroAutoStart;

                bool focusChanged = nextFocus != _focusMinutes;
                bool breakChanged = nextBreak != _breakMinutes;
                _focusMinutes = nextFocus;
                _breakMinutes = nextBreak;
                _autoStart = nextAuto;

                if (!_running && (!_userModifiedTimer || (_isBreak && breakChanged) || (!_isBreak && focusChanged)))
                {
                    _remainingSeconds = (_isBreak ? _breakMinutes : _focusMinutes) * 60;
                }
            }
            RaiseStateChanged();
        }

        public void SetEnabled(bool enabled)
        {
            if (_disposed) return;
            lock (_sync)
            {
                _enabled = enabled;
                if (!enabled && _running)
                {
                    _running = false;
                    _timer.Change(Timeout.Infinite, Timeout.Infinite);
                }
            }
            RaiseStateChanged();
        }

        public PomodoroState GetState()
        {
            lock (_sync)
            {
                return new PomodoroState
                {
                    FocusMinutes = _focusMinutes,
                    BreakMinutes = _breakMinutes,
                    AutoStart = _autoStart,
                    IsBreak = _isBreak,
                    Running = _running,
                    RemainingSeconds = _remainingSeconds
                };
            }
        }

        public void ToggleRunning()
        {
            if (_disposed) return;
            lock (_sync)
            {
                _userModifiedTimer = true;
                _running = !_running;
                _timer.Change(_running ? 1000 : Timeout.Infinite, _running ? 1000 : Timeout.Infinite);
            }
            RaiseStateChanged();
        }

        public void ResetTimer()
        {
            if (_disposed) return;
            lock (_sync)
            {
                _userModifiedTimer = false;
                _running = false;
                _timer.Change(Timeout.Infinite, Timeout.Infinite);
                _remainingSeconds = (_isBreak ? _breakMinutes : _focusMinutes) * 60;
            }
            RaiseStateChanged();
        }

        public void SwitchPhase()
        {
            if (_disposed) return;
            lock (_sync)
            {
                _userModifiedTimer = false;
                _running = false;
                _timer.Change(Timeout.Infinite, Timeout.Infinite);
                _isBreak = !_isBreak;
                _remainingSeconds = (_isBreak ? _breakMinutes : _focusMinutes) * 60;
            }
            RaiseStateChanged();
        }

        public void SetFocusMinutes(int minutes)
        {
            if (_disposed) return;
            int next = Clamp(minutes, 1, 180);
            lock (_sync)
            {
                if (next == _focusMinutes) return;
                _focusMinutes = next;
                if (!_isBreak && !_running)
                {
                    _remainingSeconds = _focusMinutes * 60;
                }
            }
            SaveConfig();
            RaiseStateChanged();
        }

        public void SetBreakMinutes(int minutes)
        {
            if (_disposed) return;
            int next = Clamp(minutes, 1, 60);
            lock (_sync)
            {
                if (next == _breakMinutes) return;
                _breakMinutes = next;
                if (_isBreak && !_running)
                {
                    _remainingSeconds = _breakMinutes * 60;
                }
            }
            SaveConfig();
            RaiseStateChanged();
        }

        public void ApplyPreset(int focusMin, int breakMin)
        {
            if (_disposed) return;
            lock (_sync)
            {
                _focusMinutes = Clamp(focusMin, 1, 180);
                _breakMinutes = Clamp(breakMin, 1, 60);
                if (!_running)
                {
                    _remainingSeconds = (_isBreak ? _breakMinutes : _focusMinutes) * 60;
                }
            }
            SaveConfig();
            RaiseStateChanged();
        }

        public void SetAutoStart(bool autoStart)
        {
            if (_disposed) return;
            lock (_sync)
            {
                if (_autoStart == autoStart) return;
                _autoStart = autoStart;
            }
            SaveConfig();
            RaiseStateChanged();
        }

        public void Dispose()
        {
            _disposed = true;
            _running = false;
            try { _timer.Dispose(); } catch { }
        }

        private void OnTick(object state)
        {
            if (_disposed) return;

            string notifTitle = null;
            string notifBody = null;

            lock (_sync)
            {
                if (!_running || !_enabled)
                {
                    _timer.Change(Timeout.Infinite, Timeout.Infinite);
                    return;
                }

                if (_remainingSeconds > 1)
                {
                    _remainingSeconds -= 1;
                }
                else
                {
                    bool finishedFocus = !_isBreak;
                    _isBreak = finishedFocus;
                    _remainingSeconds = (_isBreak ? _breakMinutes : _focusMinutes) * 60;
                    _running = _autoStart;
                    if (!_running)
                    {
                        _timer.Change(Timeout.Infinite, Timeout.Infinite);
                    }

                    if (finishedFocus)
                    {
                        notifTitle = "Pomodoro completado";
                        notifBody = string.Format("Enfoque terminado. Hora de descansar ({0} min).", _breakMinutes);
                    }
                    else
                    {
                        notifTitle = "Descanso terminado";
                        notifBody = string.Format("De vuelta al enfoque ({0} min).", _focusMinutes);
                    }
                }
            }

            RaiseStateChanged();

            if (!string.IsNullOrEmpty(notifTitle))
            {
                ShowDesktopNotification(notifTitle, notifBody);
            }
        }

        private void SaveConfig()
        {
            if (_config == null) return;
            lock (_sync)
            {
                _config.PomodoroFocusMinutes = _focusMinutes;
                _config.PomodoroBreakMinutes = _breakMinutes;
                _config.PomodoroAutoStart = _autoStart;
            }
            _config.Save();
        }

        private void RaiseStateChanged()
        {
            var handler = StateChanged;
            if (handler != null)
            {
                try { handler(GetState()); } catch { }
            }
        }

        private static void ShowDesktopNotification(string title, string body)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { SystemSounds.Asterisk.Play(); } catch { }
                try
                {
                    using (var icon = new NotifyIcon())
                    {
                        icon.Icon = SystemIcons.Information;
                        icon.Text = "Winmarchy Pomodoro";
                        icon.Visible = true;
                        icon.ShowBalloonTip(5000, title, body, ToolTipIcon.None);
                        Thread.Sleep(5500);
                        icon.Visible = false;
                    }
                }
                catch { }
            });
        }

        private static int Clamp(int value, int minVal, int maxVal)
        {
            if (value < minVal) return minVal;
            if (value > maxVal) return maxVal;
            return value;
        }
    }
}
