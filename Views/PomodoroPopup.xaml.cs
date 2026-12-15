using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Winmarchy.Services;

namespace Winmarchy.Views
{
    public partial class PomodoroPopup : Window
    {
        private readonly PomodoroService _pomodoro;
        private PomodoroState _state;
        private bool _closed;

        public PomodoroPopup(PomodoroService pomodoro)
        {
            InitializeComponent();
            _pomodoro = pomodoro;

            _state = _pomodoro.GetState();
            ApplyState(_state);

            _pomodoro.StateChanged += OnPomodoroStateChanged;
        }

        private void OnPomodoroStateChanged(PomodoroState next)
        {
            if (_closed) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_closed) return;
                _state = next ?? _pomodoro.GetState();
                ApplyState(_state);
            }));
        }

        private void ApplyState(PomodoroState state)
        {
            if (state == null) return;

            var fg = (Brush)Application.Current.Resources["ThemeFg"];
            var accent = (Brush)Application.Current.Resources["ThemeAccent"];
            var red = (Brush)Application.Current.Resources["ThemeRed"];
            var border = (Brush)Application.Current.Resources["ThemeSurfaceHover"];

            HeaderIcon.Text = state.IsBreak ? "󰅶" : "󰔟";
            HeaderIcon.Foreground = (state.Running && !state.IsBreak) ? red : fg;
            HeaderSubtitle.Text = state.PhaseLabel + (state.Running ? " · En marcha" : " · En pausa");
            HeaderTimeText.Text = state.FormattedTime;

            StartPauseBtn.Content = state.Running ? "Pausar" : "Iniciar";
            StartPauseBtn.BorderBrush = state.Running ? accent : border;
            StartPauseBtn.Foreground = state.Running ? accent : fg;

            SwitchPhaseBtn.Content = state.IsBreak ? "Enfoque" : "Descanso";

            ApplyPresetStyle(Preset25Btn, state.FocusMinutes == 25 && state.BreakMinutes == 5, accent, border, fg);
            ApplyPresetStyle(Preset30Btn, state.FocusMinutes == 30 && state.BreakMinutes == 5, accent, border, fg);
            ApplyPresetStyle(Preset45Btn, state.FocusMinutes == 45 && state.BreakMinutes == 10, accent, border, fg);
            ApplyPresetStyle(Preset50Btn, state.FocusMinutes == 50 && state.BreakMinutes == 10, accent, border, fg);

            FocusValueText.Text = state.FocusMinutes + "m";
            FocusMinus5Btn.IsEnabled = state.FocusMinutes > 1;
            FocusMinus1Btn.IsEnabled = state.FocusMinutes > 1;
            FocusPlus1Btn.IsEnabled = state.FocusMinutes < 180;
            FocusPlus5Btn.IsEnabled = state.FocusMinutes < 180;

            BreakValueText.Text = state.BreakMinutes + "m";
            BreakMinus5Btn.IsEnabled = state.BreakMinutes > 1;
            BreakMinus1Btn.IsEnabled = state.BreakMinutes > 1;
            BreakPlus1Btn.IsEnabled = state.BreakMinutes < 60;
            BreakPlus5Btn.IsEnabled = state.BreakMinutes < 60;

            AutoStartToggle.IsChecked = state.AutoStart;
        }

        private static void ApplyPresetStyle(Button btn, bool selected, Brush accent, Brush border, Brush fg)
        {
            btn.BorderBrush = selected ? accent : border;
            btn.Foreground = selected ? accent : fg;
        }

        private void StartPauseBtn_Click(object sender, RoutedEventArgs e)
        {
            _pomodoro.ToggleRunning();
        }

        private void ResetBtn_Click(object sender, RoutedEventArgs e)
        {
            _pomodoro.ResetTimer();
        }

        private void SwitchPhaseBtn_Click(object sender, RoutedEventArgs e)
        {
            _pomodoro.SwitchPhase();
        }

        private void Preset25Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.ApplyPreset(25, 5); }
        private void Preset30Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.ApplyPreset(30, 5); }
        private void Preset45Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.ApplyPreset(45, 10); }
        private void Preset50Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.ApplyPreset(50, 10); }

        private void FocusMinus5Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.SetFocusMinutes(_state.FocusMinutes - 5); }
        private void FocusMinus1Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.SetFocusMinutes(_state.FocusMinutes - 1); }
        private void FocusPlus1Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.SetFocusMinutes(_state.FocusMinutes + 1); }
        private void FocusPlus5Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.SetFocusMinutes(_state.FocusMinutes + 5); }

        private void BreakMinus5Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.SetBreakMinutes(_state.BreakMinutes - 5); }
        private void BreakMinus1Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.SetBreakMinutes(_state.BreakMinutes - 1); }
        private void BreakPlus1Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.SetBreakMinutes(_state.BreakMinutes + 1); }
        private void BreakPlus5Btn_Click(object sender, RoutedEventArgs e) { _pomodoro.SetBreakMinutes(_state.BreakMinutes + 5); }

        private void FocusValue_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            int delta = e.Delta > 0 ? 1 : -1;
            _pomodoro.SetFocusMinutes(_state.FocusMinutes + delta);
            e.Handled = true;
        }

        private void BreakValue_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            int delta = e.Delta > 0 ? 1 : -1;
            _pomodoro.SetBreakMinutes(_state.BreakMinutes + delta);
            e.Handled = true;
        }

        private void AutoStartToggle_Click(object sender, RoutedEventArgs e)
        {
            _pomodoro.SetAutoStart(AutoStartToggle.IsChecked == true);
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            NativeMethods.PreparePopupWindow(new WindowInteropHelper(this).Handle);
            Width = 320;
            SizeToContent = SizeToContent.Height;
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            _closed = true;
            _pomodoro.StateChanged -= OnPomodoroStateChanged;
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            var app = Application.Current as App;
            if (app != null) app.HandlePopupDeactivated(this);
            else { try { Close(); } catch { } }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) Close();
        }
    }
}
