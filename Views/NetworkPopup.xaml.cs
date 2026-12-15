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
    public partial class NetworkPopup : Window
    {
        private readonly NetworkService _networkService;
        private readonly Action _onChanged;
        private NetworkSnapshot _snapshot;
        private WifiNetworkItem _pendingPasswordNetwork;

        public NetworkPopup(NetworkService networkService, Action onChanged)
        {
            InitializeComponent();
            _networkService = networkService;
            _onChanged = onChanged;
            RefreshSnapshot();
        }

        private void RefreshSnapshot()
        {
            _snapshot = _networkService.GetSnapshot();

            var font = (FontFamily)Application.Current.Resources["OmarchyFont"];
            var fg = (Brush)Application.Current.Resources["ThemeFg"];
            var accent = (Brush)Application.Current.Resources["ThemeAccent"];
            var green = (Brush)Application.Current.Resources["ThemeGreen"];
            var muted = (Brush)Application.Current.Resources["ThemeMuted"];
            var btnStyle = (Style)Application.Current.Resources["BarItemButton"];

            if (!_snapshot.IsConnected)
            {
                ActiveIcon.Text = "󰤭";
                ActiveIcon.Foreground = muted;
                ActiveName.Text = "Sin conexión";
                ActiveDetails.Text = "Desconectado";
                DisconnectButton.Visibility = Visibility.Collapsed;
            }
            else if (_snapshot.IsEthernet)
            {
                ActiveIcon.Text = "󰈀";
                ActiveIcon.Foreground = green;
                ActiveName.Text = _snapshot.ActiveConnectionName ?? "Ethernet";
                ActiveDetails.Text = string.IsNullOrEmpty(_snapshot.IpAddress) ? "Cableado" : ("IP: " + _snapshot.IpAddress);
                DisconnectButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                ActiveIcon.Text = SignalGlyph(_snapshot.ActiveSignalQuality);
                ActiveIcon.Foreground = green;
                ActiveName.Text = _snapshot.ActiveConnectionName ?? "Wi-Fi";
                ActiveDetails.Text = string.Format("Señal {0}%{1}",
                    _snapshot.ActiveSignalQuality,
                    string.IsNullOrEmpty(_snapshot.IpAddress) ? "" : (" · " + _snapshot.IpAddress));
                DisconnectButton.Visibility = _snapshot.HasWifiAdapter ? Visibility.Visible : Visibility.Collapsed;
            }

            WifiListPanel.Children.Clear();
            if (!_snapshot.HasWifiAdapter)
            {
                NetworksHeader.Visibility = Visibility.Collapsed;
                return;
            }

            NetworksHeader.Visibility = Visibility.Visible;
            if (_snapshot.WifiNetworks.Count == 0)
            {
                WifiListPanel.Children.Add(new TextBlock
                {
                    Text = "No se encontraron redes Wi-Fi cercanas",
                    FontFamily = font,
                    FontSize = 11,
                    Foreground = muted,
                    Margin = new Thickness(4, 6, 4, 6)
                });
                return;
            }

            foreach (var net in _snapshot.WifiNetworks)
            {
                var captured = net;
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var sigIcon = new TextBlock
                {
                    Text = SignalGlyph(net.SignalQuality),
                    FontFamily = font,
                    FontSize = 13,
                    Foreground = net.IsConnected ? green : fg,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(sigIcon, 0);

                var ssidText = new TextBlock
                {
                    Text = net.Ssid,
                    FontFamily = font,
                    FontSize = 12,
                    FontWeight = net.IsConnected ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = net.IsConnected ? accent : fg,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(ssidText, 1);

                var lockIcon = new TextBlock
                {
                    Text = net.IsSecured ? "󰌾" : "",
                    FontFamily = font,
                    FontSize = 10,
                    Foreground = muted,
                    Margin = new Thickness(6, 0, 4, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(lockIcon, 2);

                var badge = new TextBlock
                {
                    Text = net.IsConnected ? "● conectada" : (net.HasProfile ? (net.SignalQuality + "% · guardada") : (net.SignalQuality + "%")),
                    FontFamily = font,
                    FontSize = 10,
                    Foreground = net.IsConnected ? green : muted,
                    Margin = new Thickness(4, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(badge, 3);

                row.Children.Add(sigIcon);
                row.Children.Add(ssidText);
                row.Children.Add(lockIcon);
                row.Children.Add(badge);

                var btn = new Button
                {
                    Style = btnStyle,
                    Content = row,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(6, 5, 6, 5),
                    ToolTip = net.IsConnected ? "Red actual" : (net.HasProfile ? "Clic para conectar" : "Clic para conectar con contraseña")
                };
                btn.Click += (s, e) => OnNetworkClicked(captured);
                WifiListPanel.Children.Add(btn);
            }
        }

        private void OnNetworkClicked(WifiNetworkItem net)
        {
            if (net.IsConnected) return;

            if (net.HasProfile)
            {
                ShowStatus("Conectando a " + net.Ssid + "...");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    bool ok = _networkService.ConnectToProfile(net.InterfaceGuid, net.ProfileName);
                    Thread.Sleep(1200);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ShowStatus(ok ? "" : "No se pudo conectar a " + net.Ssid);
                        RefreshSnapshot();
                        if (_onChanged != null) _onChanged();
                    }));
                });
            }
            else if (!net.IsSecured)
            {
                ShowStatus("Conectando a " + net.Ssid + "...");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    bool ok = _networkService.ConnectWithPassword(net.InterfaceGuid, net.Ssid, string.Empty, false);
                    Thread.Sleep(1200);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ShowStatus(ok ? "" : "No se pudo conectar a " + net.Ssid);
                        RefreshSnapshot();
                        if (_onChanged != null) _onChanged();
                    }));
                });
            }
            else
            {
                _pendingPasswordNetwork = net;
                PasswordTitle.Text = "Contraseña para " + net.Ssid;
                WifiPasswordBox.Password = string.Empty;
                PasswordBoxPanel.Visibility = Visibility.Visible;
                WifiPasswordBox.Focus();
            }
        }

        private void SubmitPassword_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingPasswordNetwork == null) return;
            var net = _pendingPasswordNetwork;
            string pwd = WifiPasswordBox.Password;
            if (string.IsNullOrEmpty(pwd)) return;

            PasswordBoxPanel.Visibility = Visibility.Collapsed;
            _pendingPasswordNetwork = null;
            ShowStatus("Conectando a " + net.Ssid + "...");

            ThreadPool.QueueUserWorkItem(_ =>
            {
                bool ok = _networkService.ConnectWithPassword(net.InterfaceGuid, net.Ssid, pwd, true);
                Thread.Sleep(1500);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    ShowStatus(ok ? "" : "Contraseña rechazada o perfil incompatible");
                    RefreshSnapshot();
                    if (_onChanged != null) _onChanged();
                }));
            });
        }

        private void WifiPasswordBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                SubmitPassword_Click(sender, e);
                e.Handled = true;
            }
        }

        private void CancelPassword_Click(object sender, RoutedEventArgs e)
        {
            _pendingPasswordNetwork = null;
            PasswordBoxPanel.Visibility = Visibility.Collapsed;
        }

        private void Disconnect_Click(object sender, RoutedEventArgs e)
        {
            if (_snapshot == null || !_snapshot.HasWifiAdapter) return;
            _networkService.DisconnectWifi(_snapshot.WifiInterfaceGuid);
            ShowStatus("Desconectando...");
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(700);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    ShowStatus("");
                    RefreshSnapshot();
                    if (_onChanged != null) _onChanged();
                }));
            });
        }

        private void Rescan_Click(object sender, RoutedEventArgs e)
        {
            if (_snapshot != null && _snapshot.HasWifiAdapter)
            {
                _networkService.TriggerScan(_snapshot.WifiInterfaceGuid);
                ShowStatus("Buscando redes...");
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    Thread.Sleep(1400);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ShowStatus("");
                        RefreshSnapshot();
                    }));
                });
            }
            else
            {
                RefreshSnapshot();
            }
        }

        private void OpenNetworkSettings_Click(object sender, RoutedEventArgs e)
        {
            Close();
            try
            {
                Process.Start(new ProcessStartInfo { FileName = "ms-settings:network-wifi", UseShellExecute = true });
            }
            catch { }
        }

        private void ShowStatus(string text)
        {
            StatusText.Text = text;
            StatusText.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }

        private string SignalGlyph(int quality)
        {
            if (quality >= 75) return "󰤨";
            if (quality >= 50) return "󰤥";
            if (quality >= 25) return "󰤢";
            return "󰤟";
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            NativeMethods.PreparePopupWindow(new WindowInteropHelper(this).Handle);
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
