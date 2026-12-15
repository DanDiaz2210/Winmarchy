using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Winmarchy.Services;

namespace Winmarchy.Views
{
    public partial class MusicPopup : Window
    {
        private const int SpectrumBarCount = 20;
        private const double SpectrumMaxHeight = 48.0;

        private readonly MusicService _music;
        private readonly AudioService _audio;
        private readonly Action _onAudioChanged;
        private readonly Border[] _spectrumClips = new Border[SpectrumBarCount];
        private readonly DispatcherTimer _uiTickTimer;

        private MusicState _currentState;
        private bool _draggingVolume;
        private bool _closed;

        public MusicPopup(MusicService music, AudioService audio, Action onAudioChanged)
        {
            InitializeComponent();
            _music = music;
            _audio = audio;
            _onAudioChanged = onAudioChanged;

            BuildSpectrumBars();

            _currentState = _music.GetState();
            ApplyMusicState(_currentState);
            ApplySpectrumLevels(_music.GetLevels20(), _currentState.IsPlaying);
            RefreshVolumeUi();

            _music.StateChanged += OnMusicStateChanged;
            _music.SpectrumUpdated += OnSpectrumUpdated;

            _uiTickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _uiTickTimer.Tick += UiTickTimer_Tick;
            _uiTickTimer.Start();

            _music.RefreshNowAsync();
        }

        private void BuildSpectrumBars()
        {
            SpectrumGrid.ColumnDefinitions.Clear();
            SpectrumGrid.Children.Clear();

            var vuGradient = new LinearGradientBrush
            {
                StartPoint = new Point(0.5, 0.0),
                EndPoint = new Point(0.5, 1.0)
            };
            vuGradient.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#ef4444"), 0.00));
            vuGradient.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#f97316"), 0.25));
            vuGradient.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#facc15"), 0.50));
            vuGradient.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#3b82f6"), 0.75));
            vuGradient.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#22c55e"), 1.00));
            vuGradient.Freeze();

            for (int i = 0; i < SpectrumBarCount; i++)
            {
                SpectrumGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var slot = new Grid
                {
                    Margin = new Thickness(i == 0 ? 0 : 2, 0, i == SpectrumBarCount - 1 ? 0 : 2, 0),
                    VerticalAlignment = VerticalAlignment.Stretch
                };

                var track = new Border
                {
                    CornerRadius = new CornerRadius(2),
                    Opacity = 0.08
                };
                track.SetResourceReference(Border.BackgroundProperty, "ThemeFg");
                slot.Children.Add(track);

                var gradientFill = new Border
                {
                    Height = SpectrumMaxHeight,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    CornerRadius = new CornerRadius(2),
                    Background = vuGradient
                };

                var clipBox = new Border
                {
                    Height = 4,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    ClipToBounds = true,
                    CornerRadius = new CornerRadius(2),
                    Opacity = 0.45,
                    Child = gradientFill
                };

                _spectrumClips[i] = clipBox;
                slot.Children.Add(clipBox);

                Grid.SetColumn(slot, i);
                SpectrumGrid.Children.Add(slot);
            }
        }

        private void OnMusicStateChanged(MusicState state)
        {
            if (_closed) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_closed) return;
                _currentState = state ?? new MusicState();
                ApplyMusicState(_currentState);
            }));
        }

        private void OnSpectrumUpdated(double[] levels20)
        {
            if (_closed) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_closed) return;
                bool playing = _currentState != null && _currentState.IsPlaying;
                ApplySpectrumLevels(levels20, playing);
            }), DispatcherPriority.Render);
        }

        private void UiTickTimer_Tick(object sender, EventArgs e)
        {
            if (_closed) return;
            UpdateProgressBar();
            if (!_draggingVolume)
            {
                RefreshVolumeUi();
            }
        }

        private void ApplyMusicState(MusicState state)
        {
            if (state == null) state = new MusicState();

            string title = !string.IsNullOrEmpty(state.TrackTitle)
                ? state.TrackTitle
                : (!string.IsNullOrEmpty(state.DisplayLabel) ? state.DisplayLabel : "Sin reproducción");
            TitleText.Text = title;

            if (!string.IsNullOrEmpty(state.TrackArtist))
            {
                ArtistText.Text = state.TrackArtist;
                ArtistText.Visibility = Visibility.Visible;
            }
            else
            {
                ArtistText.Text = string.Empty;
                ArtistText.Visibility = Visibility.Collapsed;
            }

            string status = state.IsPlaying ? "Reproduciendo" : "En pausa";
            if (!string.IsNullOrEmpty(state.PlayerIdentity))
                status += " · " + state.PlayerIdentity;
            StatusText.Text = status;

            PlayPauseIcon.Text = state.IsPlaying ? "󰏤" : "󰐊";
            var accent = (Brush)Application.Current.Resources["ThemeAccent"];
            var border = (Brush)Application.Current.Resources["ThemeSurfaceHover"];
            var fg = (Brush)Application.Current.Resources["ThemeFg"];
            PlayPauseBtn.BorderBrush = state.IsPlaying ? accent : border;
            PlayPauseIcon.Foreground = state.IsPlaying ? accent : fg;

            PrevBtn.IsEnabled = state.CanGoPrevious || !state.HasMedia;
            NextBtn.IsEnabled = state.CanGoNext || !state.HasMedia;

            bool canSeek = state.LengthSeconds > 0 || state.CanSeek;
            SeekBackBtn.IsEnabled = canSeek;
            SeekFwdBtn.IsEnabled = canSeek;

            ProgressSection.Visibility = state.LengthSeconds > 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateProgressBar();

            if (!state.IsPlaying)
            {
                ApplySpectrumLevels(null, false);
            }
        }

        private void ApplySpectrumLevels(double[] levels20, bool isPlaying)
        {
            for (int i = 0; i < SpectrumBarCount; i++)
            {
                var clip = _spectrumClips[i];
                if (clip == null) continue;

                if (isPlaying && levels20 != null && i < levels20.Length)
                {
                    double level = Math.Max(0.08, Math.Min(1.0, levels20[i]));
                    clip.Height = Math.Max(4.0, Math.Round(SpectrumMaxHeight * level));
                    clip.Opacity = 0.96;
                }
                else
                {
                    clip.Height = 4.0;
                    clip.Opacity = 0.45;
                }
            }
        }

        private void UpdateProgressBar()
        {
            if (_currentState == null || _currentState.LengthSeconds <= 0) return;

            double pos = _currentState.GetLivePositionSeconds();
            double len = _currentState.LengthSeconds;
            double ratio = Math.Max(0.0, Math.Min(1.0, pos / len));

            ElapsedText.Text = MusicState.FormatDuration(pos);
            DurationText.Text = MusicState.FormatDuration(len);

            double trackWidth = ProgressTrackArea.ActualWidth;
            if (trackWidth <= 0) trackWidth = 304.0;
            ProgressFillBar.Width = Math.Round(trackWidth * ratio);
        }

        private void RefreshVolumeUi()
        {
            var status = _audio.GetStatus();
            int pct = status.IsAvailable ? status.VolumePercent : 0;
            bool muted = !status.IsAvailable || status.IsMuted;

            ApplyVolumeDisplay(pct, muted);
        }

        private void ApplyVolumeDisplay(int pct, bool muted)
        {
            var fg = (Brush)Application.Current.Resources["ThemeFg"];
            var mutedBrush = (Brush)Application.Current.Resources["ThemeMuted"];
            var red = (Brush)Application.Current.Resources["ThemeRed"];
            var border = (Brush)Application.Current.Resources["ThemeSurfaceHover"];

            MuteIcon.Text = (muted || pct == 0) ? "󰖁"
                : (pct >= 67 ? "󰕾" : (pct >= 34 ? "󰖀" : "󰕿"));
            MuteIcon.Foreground = muted ? red : fg;
            MuteBtn.BorderBrush = muted ? red : border;

            VolPctText.Text = pct + "%";
            VolPctText.Foreground = muted ? red : mutedBrush;

            double trackWidth = VolumeTrackArea.ActualWidth;
            if (trackWidth <= 0) trackWidth = 160.0;
            VolumeFillBar.Width = Math.Round(trackWidth * Math.Max(0.0, Math.Min(1.0, pct / 100.0)));
            VolumeFillBar.Opacity = muted ? 0.35 : 0.95;
        }

        private void SetVolumeFromMouse(Point pt)
        {
            double width = VolumeTrackArea.ActualWidth;
            if (width <= 0) return;
            double ratio = Math.Max(0.0, Math.Min(1.0, pt.X / width));
            int pct = (int)Math.Round(ratio * 100.0);
            _audio.SetOutputVolume(pct);
            ApplyVolumeDisplay(pct, false);
            if (_onAudioChanged != null) _onAudioChanged();
        }

        private void ProgressTrackArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (_currentState == null || _currentState.LengthSeconds <= 0) return;
            double width = ProgressTrackArea.ActualWidth;
            if (width <= 0) return;
            double ratio = Math.Max(0.0, Math.Min(1.0, e.GetPosition(ProgressTrackArea).X / width));
            _music.SeekTo(ratio * _currentState.LengthSeconds);
            e.Handled = true;
        }

        private void PrevBtn_Click(object sender, RoutedEventArgs e)
        {
            _music.TriggerPrevious();
        }

        private void SeekBackBtn_Click(object sender, RoutedEventArgs e)
        {
            _music.SeekBy(-5.0);
        }

        private void PlayPauseBtn_Click(object sender, RoutedEventArgs e)
        {
            _music.TriggerPlayPause();
        }

        private void SeekFwdBtn_Click(object sender, RoutedEventArgs e)
        {
            _music.SeekBy(5.0);
        }

        private void NextBtn_Click(object sender, RoutedEventArgs e)
        {
            _music.TriggerNext();
        }

        private void MuteBtn_Click(object sender, RoutedEventArgs e)
        {
            _audio.ToggleMute();
            RefreshVolumeUi();
            if (_onAudioChanged != null) _onAudioChanged();
        }

        private void VolDownBtn_Click(object sender, RoutedEventArgs e)
        {
            _audio.AdjustVolume(-5);
            RefreshVolumeUi();
            if (_onAudioChanged != null) _onAudioChanged();
        }

        private void VolUpBtn_Click(object sender, RoutedEventArgs e)
        {
            _audio.AdjustVolume(5);
            RefreshVolumeUi();
            if (_onAudioChanged != null) _onAudioChanged();
        }

        private void VolumeTrackArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            _draggingVolume = true;
            VolumeTrackArea.CaptureMouse();
            SetVolumeFromMouse(e.GetPosition(VolumeTrackArea));
            e.Handled = true;
        }

        private void VolumeTrackArea_MouseMove(object sender, MouseEventArgs e)
        {
            if (!_draggingVolume) return;
            SetVolumeFromMouse(e.GetPosition(VolumeTrackArea));
        }

        private void VolumeTrackArea_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (!_draggingVolume) return;
            _draggingVolume = false;
            VolumeTrackArea.ReleaseMouseCapture();
            e.Handled = true;
        }

        private void VolumeTrackArea_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            _audio.AdjustVolume(e.Delta > 0 ? 5 : -5);
            RefreshVolumeUi();
            if (_onAudioChanged != null) _onAudioChanged();
            e.Handled = true;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            NativeMethods.PreparePopupWindow(new WindowInteropHelper(this).Handle);
            UpdateProgressBar();
            RefreshVolumeUi();
            Width = 324;
            SizeToContent = SizeToContent.Height;
        }

        private void Window_Closed(object sender, EventArgs e)
        {
            _closed = true;
            _uiTickTimer.Stop();
            _music.StateChanged -= OnMusicStateChanged;
            _music.SpectrumUpdated -= OnSpectrumUpdated;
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
