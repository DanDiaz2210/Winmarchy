using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Winmarchy.Services;

namespace Winmarchy.Views
{
    public partial class AudioPopup : Window
    {
        private readonly AudioService _audio;
        private readonly Action _onChanged;
        private bool _updatingUi;

        public AudioPopup(AudioService audio, Action onChanged)
        {
            InitializeComponent();
            _audio = audio;
            _onChanged = onChanged;
            RefreshAll();
        }

        private void RefreshAll()
        {
            _updatingUi = true;
            try
            {
                var fg = (Brush)Application.Current.Resources["ThemeFg"];
                var accent = (Brush)Application.Current.Resources["ThemeAccent"];
                var green = (Brush)Application.Current.Resources["ThemeGreen"];
                var red = (Brush)Application.Current.Resources["ThemeRed"];

                // Output volume
                var outStatus = _audio.GetStatus();
                OutputSlider.Value = outStatus.VolumePercent;
                OutputPercentText.Text = outStatus.IsMuted ? "Mute" : (outStatus.VolumePercent + "%");
                OutputMuteIcon.Text = (outStatus.IsMuted || outStatus.VolumePercent == 0) ? "󰖁"
                    : (outStatus.VolumePercent >= 60 ? "󰕾" : (outStatus.VolumePercent >= 25 ? "󰖀" : "󰕿"));
                OutputMuteIcon.Foreground = outStatus.IsMuted ? red : accent;
                OutputPercentText.Foreground = outStatus.IsMuted ? red : fg;

                // Input volume
                var inStatus = _audio.GetInputStatus();
                if (!inStatus.IsAvailable)
                {
                    InputSliderBox.Visibility = Visibility.Collapsed;
                }
                else
                {
                    InputSliderBox.Visibility = Visibility.Visible;
                    InputSlider.Value = inStatus.VolumePercent;
                    InputPercentText.Text = inStatus.IsMuted ? "Mute" : (inStatus.VolumePercent + "%");
                    InputMuteIcon.Text = inStatus.IsMuted ? "󰍭" : "󰍬";
                    InputMuteIcon.Foreground = inStatus.IsMuted ? red : green;
                    InputPercentText.Foreground = inStatus.IsMuted ? red : fg;
                }

                PopulateDeviceList(OutputDevicesPanel, _audio.GetOutputDevices(), "󰓃");
                PopulateDeviceList(InputDevicesPanel, _audio.GetInputDevices(), "󰍬");
            }
            finally
            {
                _updatingUi = false;
            }
        }

        private void PopulateDeviceList(StackPanel panel, List<AudioDeviceInfo> devices, string glyph)
        {
            panel.Children.Clear();

            var font = (FontFamily)Application.Current.Resources["OmarchyFont"];
            var fg = (Brush)Application.Current.Resources["ThemeFg"];
            var accent = (Brush)Application.Current.Resources["ThemeAccent"];
            var muted = (Brush)Application.Current.Resources["ThemeMuted"];
            var btnStyle = (Style)Application.Current.Resources["BarItemButton"];

            if (devices.Count == 0)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = "Sin dispositivos activos",
                    FontFamily = font,
                    FontSize = 11,
                    Foreground = muted,
                    Margin = new Thickness(4, 4, 4, 4)
                });
                return;
            }

            foreach (var dev in devices)
            {
                var captured = dev;
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var icon = new TextBlock
                {
                    Text = glyph,
                    FontFamily = font,
                    FontSize = 12,
                    Foreground = dev.IsDefault ? accent : muted,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(icon, 0);

                var name = new TextBlock
                {
                    Text = dev.Name,
                    FontFamily = font,
                    FontSize = 11,
                    FontWeight = dev.IsDefault ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = dev.IsDefault ? accent : fg,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(name, 1);

                grid.Children.Add(icon);
                grid.Children.Add(name);

                if (dev.IsDefault)
                {
                    var activeDot = new TextBlock
                    {
                        Text = "●",
                        FontFamily = font,
                        FontSize = 9,
                        Foreground = accent,
                        Margin = new Thickness(6, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(activeDot, 2);
                    grid.Children.Add(activeDot);
                }

                var btn = new Button
                {
                    Style = btnStyle,
                    Content = grid,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(6, 5, 6, 5),
                    ToolTip = dev.Name
                };
                btn.Click += (s, e) =>
                {
                    _audio.SetDefaultDevice(captured.Id);
                    RefreshAll();
                    if (_onChanged != null) _onChanged();
                };

                panel.Children.Add(btn);
            }
        }

        private void OutputSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingUi) return;
            int val = (int)Math.Round(OutputSlider.Value);
            _audio.SetOutputVolume(val);
            OutputPercentText.Text = val + "%";
            OutputMuteIcon.Text = val == 0 ? "󰖁" : (val >= 60 ? "󰕾" : (val >= 25 ? "󰖀" : "󰕿"));
            OutputMuteIcon.Foreground = (Brush)Application.Current.Resources["ThemeAccent"];
            OutputPercentText.Foreground = (Brush)Application.Current.Resources["ThemeFg"];
            if (_onChanged != null) _onChanged();
        }

        private void InputSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_updatingUi) return;
            int val = (int)Math.Round(InputSlider.Value);
            _audio.SetInputVolume(val);
            InputPercentText.Text = val + "%";
            InputMuteIcon.Text = "󰍬";
            InputMuteIcon.Foreground = (Brush)Application.Current.Resources["ThemeGreen"];
            InputPercentText.Foreground = (Brush)Application.Current.Resources["ThemeFg"];
        }

        private void OutputMute_Click(object sender, RoutedEventArgs e)
        {
            _audio.ToggleMute();
            RefreshAll();
            if (_onChanged != null) _onChanged();
        }

        private void InputMute_Click(object sender, RoutedEventArgs e)
        {
            _audio.ToggleInputMute();
            RefreshAll();
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            RefreshAll();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            NativeMethods.PreparePopupWindow(new WindowInteropHelper(this).Handle);
            Width = ActualWidth;
            Height = ActualHeight;
            SizeToContent = SizeToContent.Manual;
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
