using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Winmarchy.Services;

namespace Winmarchy.Views
{
    public partial class BluetoothPopup : Window
    {
        private readonly BluetoothService _btService;
        private readonly Action _onChanged;

        public BluetoothPopup(BluetoothService btService, Action onChanged = null)
        {
            InitializeComponent();
            _btService = btService;
            _onChanged = onChanged;
            RefreshDevices();
        }

        private void RefreshDevices()
        {
            var snap = _btService.GetSnapshot();

            var font = (FontFamily)Application.Current.Resources["OmarchyFont"];
            var fg = (Brush)Application.Current.Resources["ThemeFg"];
            var accent = (Brush)Application.Current.Resources["ThemeAccent"];
            var green = (Brush)Application.Current.Resources["ThemeGreen"];
            var yellow = (Brush)Application.Current.Resources["ThemeYellow"];
            var red = (Brush)Application.Current.Resources["ThemeRed"];
            var muted = (Brush)Application.Current.Resources["ThemeMuted"];
            var btnStyle = (Style)Application.Current.Resources["BarItemButton"];

            if (!snap.HasRadio)
            {
                RadioIcon.Text = "󰂲";
                RadioIcon.Foreground = muted;
                RadioStatusText.Text = "Bluetooth desactivado o sin adaptador";
            }
            else
            {
                RadioIcon.Text = "󰂯";
                RadioIcon.Foreground = accent;
                RadioStatusText.Text = snap.RadioName;
            }

            DevicesListPanel.Children.Clear();
            if (snap.Devices.Count == 0)
            {
                DevicesListPanel.Children.Add(new TextBlock
                {
                    Text = snap.HasRadio ? "Sin dispositivos emparejados" : "Activa Bluetooth para ver dispositivos",
                    FontFamily = font,
                    FontSize = 11,
                    Foreground = muted,
                    Margin = new Thickness(4, 6, 4, 6)
                });
                return;
            }

            foreach (var dev in snap.Devices)
            {
                var captured = dev;
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var icon = new TextBlock
                {
                    Text = dev.IconGlyph,
                    FontFamily = font,
                    FontSize = 13,
                    Foreground = dev.IsConnected ? green : fg,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(icon, 0);

                var infoPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                infoPanel.Children.Add(new TextBlock
                {
                    Text = dev.Name,
                    FontFamily = font,
                    FontSize = 12,
                    FontWeight = dev.IsConnected ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = dev.IsConnected ? accent : fg,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                infoPanel.Children.Add(new TextBlock
                {
                    Text = dev.TypeLabel,
                    FontFamily = font,
                    FontSize = 10,
                    Foreground = muted
                });
                Grid.SetColumn(infoPanel, 1);

                FrameworkElement rightElement;
                if (dev.IsConnected && dev.BatteryPercent.HasValue)
                {
                    int pct = dev.BatteryPercent.Value;
                    Brush batBrush = pct <= 20 ? red : (pct <= 40 ? yellow : green);

                    var batRow = new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    batRow.Children.Add(new TextBlock
                    {
                        Text = BluetoothService.GetBatteryGlyph(pct),
                        FontFamily = font,
                        FontSize = 11,
                        Foreground = batBrush,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0, 0, 3, 0)
                    });
                    batRow.Children.Add(new TextBlock
                    {
                        Text = pct + "%",
                        FontFamily = font,
                        FontSize = 11,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = batBrush,
                        VerticalAlignment = VerticalAlignment.Center
                    });

                    var rightStack = new StackPanel
                    {
                        Margin = new Thickness(6, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Right
                    };
                    rightStack.Children.Add(batRow);
                    rightStack.Children.Add(new TextBlock
                    {
                        Text = "● conectado",
                        FontFamily = font,
                        FontSize = 9.5,
                        Foreground = green,
                        HorizontalAlignment = HorizontalAlignment.Right
                    });
                    rightElement = rightStack;
                }
                else
                {
                    rightElement = new TextBlock
                    {
                        Text = dev.IsConnected ? "● conectado" : "emparejado",
                        FontFamily = font,
                        FontSize = 10,
                        Foreground = dev.IsConnected ? green : muted,
                        Margin = new Thickness(6, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                }
                Grid.SetColumn(rightElement, 2);

                row.Children.Add(icon);
                row.Children.Add(infoPanel);
                row.Children.Add(rightElement);

                string tooltip = dev.IsConnected
                    ? (dev.BatteryPercent.HasValue
                        ? string.Format("Batería: {0}% · Clic para desconectar audio/HID", dev.BatteryPercent.Value)
                        : "Clic para desconectar audio/HID")
                    : "Clic para intentar conectar";

                var btn = new Button
                {
                    Style = btnStyle,
                    Content = row,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(6, 5, 6, 5),
                    ToolTip = tooltip
                };
                btn.Click += (s, e) => OnDeviceClicked(captured);
                DevicesListPanel.Children.Add(btn);
            }
        }

        private void OnDeviceClicked(BluetoothDeviceItem dev)
        {
            ActionStatusText.Text = (dev.IsConnected ? "Desconectando " : "Conectando ") + dev.Name + "...";
            ActionStatusText.Visibility = Visibility.Visible;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool ok = _btService.ToggleDeviceAudioService(dev);
                Thread.Sleep(900);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    ActionStatusText.Text = ok ? "" : "Dispositivo BLE/sistema: usa 'Emparejar o gestionar'";
                    ActionStatusText.Visibility = ok ? Visibility.Collapsed : Visibility.Visible;
                    RefreshDevices();
                    if (_onChanged != null) _onChanged();
                }));
            });
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            ActionStatusText.Visibility = Visibility.Collapsed;
            RefreshDevices();
            if (_onChanged != null) _onChanged();
        }

        private void OpenBluetoothSettings_Click(object sender, RoutedEventArgs e)
        {
            Close();
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "ms-settings:bluetooth", UseShellExecute = true });
            }
            catch { }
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
