using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Winmarchy.Models;
using Winmarchy.Services;
using Application = System.Windows.Application;
using Button = System.Windows.Controls.Button;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace Winmarchy.Views
{
    public partial class MainWindow : Window
    {
        private static readonly CultureInfo SpanishCulture = new CultureInfo("es-ES");

        private readonly App _app;
        private readonly Screen _screen;
        private readonly AppBarManager _appBar;
        private readonly VirtualDesktopService _virtualDesktops;
        private readonly AudioService _audio;
        private readonly NetworkService _network;
        private readonly BluetoothService _bluetooth;
        private readonly SystemMetricsService _metrics;
        private readonly BackgroundAppsService _backgroundApps;

        private readonly DispatcherTimer _fastTimer;
        private readonly DispatcherTimer _slowTimer;

        private List<WorkspaceInfo> _lastWorkspaces = new List<WorkspaceInfo>();
        private string _lastWorkspaceSignature = string.Empty;
        private List<RunningAppInfo> _lastBackgroundApps = new List<RunningAppInfo>();
        private string _lastBackgroundAppsSignature = string.Empty;
        private List<RunningAppInfo> _lastForegroundApps = new List<RunningAppInfo>();
        private string _lastForegroundAppsSignature = string.Empty;

        private CalendarPopup _calendarPopup;
        private TrayAppsPopup _trayAppsPopup;
        private ForegroundAppsPopup _foregroundAppsPopup;
        private StartMenuPopup _startMenuPopup;
        private AudioPopup _audioPopup;
        private NetworkPopup _networkPopup;
        private BluetoothPopup _bluetoothPopup;
        private NotificationsPopup _notificationsPopup;
        private bool _metricsFetchInFlight;
        private bool _bgAppsFetchInFlight;
        private bool _fgAppsFetchInFlight;
        private bool _audioFetchInFlight;
        private IntPtr _ownHwnd;
        private bool _isShuttingDown;

        public MainWindow(App app, Screen screen)
        {
            InitializeComponent();
            _app = app;
            _screen = screen;

            Height = _app.Config.Height;
            RootBorder.Opacity = _app.Config.Opacity;
            bool isBottom = IsBottomDocked();
            RootBorder.BorderThickness = isBottom ? new Thickness(0, 1, 0, 0) : new Thickness(0, 0, 0, 1);

            _appBar = new AppBarManager(this, _screen, _app.Config.Height, _app.Config.ReserveScreenSpace, isBottom);
            _appBar.FullscreenChanged += OnFullscreenChanged;
            _appBar.WindowFlashed += OnWindowFlashed;
            _appBar.WindowActivated += OnWindowActivated;
            _app.Notifications.Changed += OnNotificationsChanged;

            _virtualDesktops = new VirtualDesktopService();
            _audio = new AudioService();
            _network = new NetworkService();
            _bluetooth = new BluetoothService();
            _metrics = new SystemMetricsService();
            _backgroundApps = new BackgroundAppsService();

            _fastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
            _fastTimer.Tick += FastTimer_Tick;

            _slowTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.0) };
            _slowTimer.Tick += SlowTimer_Tick;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _ownHwnd = new WindowInteropHelper(this).Handle;
            _appBar.Attach();

            UpdateClock();
            UpdateWorkspaces(force: true);
            UpdateAudio();
            UpdateSystemMetrics();
            UpdateForegroundApps(force: true);
            UpdateBackgroundApps(force: true);
            UpdateForegroundVisibility();
            UpdateTrayVisibility();
            UpdateNotificationsBadge();

            _fastTimer.Start();
            _slowTimer.Start();
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            Cleanup();
        }

        public void ShutdownBar()
        {
            if (_isShuttingDown) return;
            _isShuttingDown = true;
            Cleanup();
            try { Close(); } catch { }
        }

        private void Cleanup()
        {
            _fastTimer.Stop();
            _slowTimer.Stop();
            _app.Notifications.Changed -= OnNotificationsChanged;
            try { if (_calendarPopup != null) _calendarPopup.Close(); } catch { }
            try { if (_trayAppsPopup != null) _trayAppsPopup.Close(); } catch { }
            try { if (_foregroundAppsPopup != null) _foregroundAppsPopup.Close(); } catch { }
            try { if (_startMenuPopup != null) _startMenuPopup.Close(); } catch { }
            try { if (_audioPopup != null) _audioPopup.Close(); } catch { }
            try { if (_networkPopup != null) _networkPopup.Close(); } catch { }
            try { if (_bluetoothPopup != null) _bluetoothPopup.Close(); } catch { }
            try { if (_notificationsPopup != null) _notificationsPopup.Close(); } catch { }
            _appBar.Dispose();
        }

        public void RefreshTheme()
        {
            RootBorder.Opacity = _app.Config.Opacity;
            UpdateWorkspaces(force: true);
            UpdateForegroundApps(force: true);
            UpdateBackgroundApps(force: true);
            UpdateAudio();
            UpdateSystemMetrics();
            UpdateNotificationsBadge();
        }

        private void OnWindowFlashed(IntPtr hwnd)
        {
            if (_isShuttingDown || hwnd == IntPtr.Zero || hwnd == _ownHwnd) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _app.Notifications.HandleWindowFlash(hwnd, _app.Config.CaptureTaskbarFlashes, _backgroundApps);
                if (_app.Config.HideWindowsTaskbar)
                {
                    NativeMethods.SetWindowsTaskbarVisible(false);
                }
            }));
        }

        private void OnWindowActivated(IntPtr hwnd)
        {
            if (_isShuttingDown || hwnd == IntPtr.Zero) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                _app.Notifications.HandleWindowActivated(hwnd);
            }));
        }

        private void OnNotificationsChanged()
        {
            if (_isShuttingDown) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                UpdateNotificationsBadge();
                UpdateForegroundApps(force: true);
            }));
        }

        private void UpdateNotificationsBadge()
        {
            int count = _app.Notifications.UnreadCount;
            var yellow = (Brush)Application.Current.Resources["ThemeYellow"];
            var muted = (Brush)Application.Current.Resources["ThemeMuted"];

            if (count > 0)
            {
                NotificationsIcon.Text = "󰂚";
                NotificationsIcon.Foreground = yellow;
                NotificationsCount.Text = count.ToString();
                NotificationsCount.Foreground = yellow;
                NotificationsCount.Visibility = Visibility.Visible;
                NotificationsButton.ToolTip = string.Format("{0} notificación(es) pendiente(s) — clic para ver", count);
            }
            else
            {
                NotificationsIcon.Text = "󰂜";
                NotificationsIcon.Foreground = muted;
                NotificationsCount.Visibility = Visibility.Collapsed;
                NotificationsButton.ToolTip = "Sin notificaciones pendientes";
            }
        }

        private void OnFullscreenChanged(bool isFullscreen)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_isShuttingDown) return;
                // Only hide if the foreground fullscreen window is actually on THIS monitor
                if (isFullscreen)
                {
                    IntPtr fg = NativeMethods.GetForegroundWindow();
                    if (fg != IntPtr.Zero && fg != _ownHwnd)
                    {
                        NativeMethods.RECT rect;
                        if (NativeMethods.GetWindowRect(fg, out rect))
                        {
                            var b = _screen.Bounds;
                            bool coversMonitor = rect.left <= b.Left + 2 && rect.top <= b.Top + 2 &&
                                                 rect.right >= b.Right - 2 && rect.bottom >= b.Bottom - 2;
                            _appBar.SetFullscreenHidden(coversMonitor);
                            return;
                        }
                    }
                }
                _appBar.SetFullscreenHidden(false);
            }));
        }

        private bool IsBottomDocked()
        {
            return string.Equals(_app.Config.Position, "bottom", StringComparison.OrdinalIgnoreCase);
        }

        private bool IsAnyPopupOpen()
        {
            return _app.IsAnyPopupOpenGlobally ||
                   _startMenuPopup != null ||
                   _foregroundAppsPopup != null ||
                   _trayAppsPopup != null ||
                   _audioPopup != null ||
                   _networkPopup != null ||
                   _bluetoothPopup != null ||
                   _notificationsPopup != null ||
                   _calendarPopup != null;
        }

        private void FastTimer_Tick(object sender, EventArgs e)
        {
            UpdateClock();
            if (IsAnyPopupOpen()) return;
            UpdateWorkspaces(force: false);
            UpdateForegroundApps(force: false);
            UpdateAudio();
        }

        private void SlowTimer_Tick(object sender, EventArgs e)
        {
            // Keep Windows bottom taskbar hidden on all monitors even if Teams/notifications try to re-show it
            if (_app.Config.HideWindowsTaskbar)
            {
                IntPtr tray = NativeMethods.FindWindow("Shell_TrayWnd", null);
                IntPtr sec = NativeMethods.FindWindow("Shell_SecondaryTrayWnd", null);
                if ((tray != IntPtr.Zero && NativeMethods.IsWindowVisible(tray)) ||
                    (sec != IntPtr.Zero && NativeMethods.IsWindowVisible(sec)))
                {
                    NativeMethods.SetWindowsTaskbarVisible(false);
                }
            }

            if (IsAnyPopupOpen()) return;
            UpdateSystemMetrics();
            UpdateBackgroundApps(force: false);
            _app.Notifications.SyncFromForegroundApps(_lastForegroundApps, _app.Config.CaptureTaskbarFlashes);
        }

        // ===================== CLOCK =====================
        private void UpdateClock()
        {
            var now = DateTime.Now;
            string dayName = now.ToString("ddd", SpanishCulture).TrimEnd('.');
            if (dayName.Length > 0) dayName = char.ToUpper(dayName[0]) + dayName.Substring(1);

            string monthName = now.ToString("MMM", SpanishCulture).TrimEnd('.');
            if (monthName.Length > 0) monthName = char.ToUpper(monthName[0]) + monthName.Substring(1);

            string timeFmt = _app.Config.ShowClockSeconds ? "HH:mm:ss" : "HH:mm";
            string formatted = string.Format("{0} {1} {2} {3}  {4}", dayName, now.Day, monthName, now.Year, now.ToString(timeFmt));
            if (ClockText.Text != formatted)
            {
                ClockText.Text = formatted;
            }
        }

        // ===================== VIRTUAL DESKTOPS =====================
        private void UpdateWorkspaces(bool force)
        {
            var workspaces = _virtualDesktops.GetWorkspaces();
            string sig = string.Join("|", workspaces.Select(w => w.Index + ":" + w.Name + ":" + w.IsActive + ":" + w.HasWindows));

            if (!force && sig == _lastWorkspaceSignature) return;
            _lastWorkspaceSignature = sig;
            _lastWorkspaces = workspaces;

            WorkspacesPanel.Children.Clear();

            var accentBrush = (Brush)Application.Current.Resources["ThemeAccent"];
            var fgBrush = (Brush)Application.Current.Resources["ThemeFg"];
            var mutedBrush = (Brush)Application.Current.Resources["ThemeMuted"];
            var hoverBrush = (Brush)Application.Current.Resources["ThemeSurfaceHover"];
            var font = (FontFamily)Application.Current.Resources["OmarchyFont"];

            foreach (var ws in workspaces)
            {
                var captured = ws;

                var indicatorBar = new Border
                {
                    Height = 2,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Background = ws.IsActive ? accentBrush : Brushes.Transparent
                };

                var label = new TextBlock
                {
                    Text = (ws.Index + 1).ToString(),
                    FontFamily = font,
                    FontSize = 12,
                    FontWeight = ws.IsActive ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = ws.IsActive ? accentBrush : (ws.HasWindows ? fgBrush : mutedBrush),
                    HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(7, 0, 7, 0)
                };

                var container = new Grid
                {
                    MinWidth = 22,
                    Background = Brushes.Transparent,
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = string.Format("{0}{1}\nClic izq: cambiar · Rueda: navegar · Clic medio: cerrar",
                        ws.Name, ws.IsActive ? " (activo)" : "")
                };
                container.Children.Add(label);
                container.Children.Add(indicatorBar);

                container.MouseEnter += (s, e) => container.Background = hoverBrush;
                container.MouseLeave += (s, e) => container.Background = Brushes.Transparent;
                container.MouseLeftButtonUp += (s, e) =>
                {
                    _virtualDesktops.SwitchToDesktop(captured.Index);
                    Dispatcher.BeginInvoke(new Action(() => UpdateWorkspaces(force: true)), DispatcherPriority.Background);
                };
                container.MouseDown += (s, e) =>
                {
                    if (e.ChangedButton == MouseButton.Middle && _lastWorkspaces.Count > 1)
                    {
                        if (!captured.IsActive) _virtualDesktops.SwitchToDesktop(captured.Index);
                        _virtualDesktops.CloseCurrentDesktop();
                    }
                };

                WorkspacesPanel.Children.Add(container);
            }
        }

        private void WorkspacesPanel_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            _virtualDesktops.SwitchAdjacent(e.Delta < 0 ? 1 : -1);
            e.Handled = true;
        }

        private void AddWorkspaceButton_Click(object sender, RoutedEventArgs e)
        {
            _virtualDesktops.CreateNewDesktop();
        }

        private void TaskViewButton_Click(object sender, RoutedEventArgs e)
        {
            NativeMethods.OpenTaskView();
        }

        // ===================== FOREGROUND APPS (LEFT) =====================
        private void UpdateForegroundApps(bool force)
        {
            if (force)
            {
                var apps = _backgroundApps.GetForegroundApps(_ownHwnd);
                ApplyForegroundAppsUi(apps, true);
                return;
            }

            if (_fgAppsFetchInFlight) return;
            _fgAppsFetchInFlight = true;
            IntPtr ownHwnd = _ownHwnd;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var apps = _backgroundApps.GetForegroundApps(ownHwnd);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!_isShuttingDown && !IsAnyPopupOpen())
                        {
                            ApplyForegroundAppsUi(apps, false);
                        }
                    }));
                }
                catch { }
                finally
                {
                    _fgAppsFetchInFlight = false;
                }
            });
        }

        private void ApplyForegroundAppsUi(List<RunningAppInfo> apps, bool force)
        {
            _app.Notifications.SyncFromForegroundApps(apps, _app.Config.CaptureTaskbarFlashes);
            string sig = string.Join("|", apps.Select(a => a.Key));
            if (!force && sig == _lastForegroundAppsSignature) return;

            _lastForegroundAppsSignature = sig;
            _lastForegroundApps = apps;

            ForegroundAppsPanel.Children.Clear();

            var btnStyle = (Style)Application.Current.Resources["BarItemButton"];
            var accentBrush = (Brush)Application.Current.Resources["ThemeAccent"];
            var yellowBrush = (Brush)Application.Current.Resources["ThemeYellow"];
            var mutedBrush = (Brush)Application.Current.Resources["ThemeMuted"];

            int maxInline = _app.Config.MaxInlineApps;
            int shown = 0;

            foreach (var app in apps)
            {
                if (shown >= maxInline) break;
                shown++;

                var captured = app;

                var grid = new Grid { MinWidth = 22 };

                if (app.Icon != null)
                {
                    var img = new Image
                    {
                        Source = app.Icon,
                        Width = 14,
                        Height = 14,
                        Opacity = app.IsMinimized ? 0.55 : 1.0,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = System.Windows.HorizontalAlignment.Center
                    };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    grid.Children.Add(img);
                }

                var bar = new Border
                {
                    Height = 2,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Background = app.IsActive ? accentBrush : (app.IsMinimized ? Brushes.Transparent : mutedBrush),
                    Margin = new Thickness(2, 0, 2, 0)
                };
                grid.Children.Add(bar);

                // Yellow unread dot if this app flashed a notification (e.g. Teams message)
                if (_app.Notifications.HasUnreadForWindow(app.WindowHandle))
                {
                    var alertDot = new Border
                    {
                        Width = 5,
                        Height = 5,
                        CornerRadius = new CornerRadius(2.5),
                        Background = yellowBrush,
                        HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(0, 3, 1, 0)
                    };
                    grid.Children.Add(alertDot);
                }

                var btn = new Button
                {
                    Style = btnStyle,
                    Content = grid,
                    Padding = new Thickness(3, 0, 3, 0),
                    ToolTip = string.Format("{0}\n{1}\nClic izq: enfocar/minimizar · Clic medio: cerrar", app.Name, app.Title)
                };
                btn.Click += (s, e) => _backgroundApps.ActivateOrToggleForegroundApp(captured);
                btn.MouseDown += (s, e) =>
                {
                    if (e.ChangedButton == MouseButton.Middle)
                    {
                        _backgroundApps.CloseWindow(captured);
                        e.Handled = true;
                    }
                };

                ForegroundAppsPanel.Children.Add(btn);
            }
        }

        private void UpdateForegroundVisibility()
        {
            bool expanded = _app.Config.ExpandForegroundApps;
            ForegroundAppsPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            ForegroundToggleIcon.Text = expanded ? "‹" : "›";
        }

        private void ForegroundToggleButton_Click(object sender, RoutedEventArgs e)
        {
            _app.Config.ExpandForegroundApps = !_app.Config.ExpandForegroundApps;
            _app.Config.Save();
            UpdateForegroundVisibility();
        }

        private void ForegroundOverflowButton_MouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            TogglePopup(ForegroundOverflowButton, () =>
            {
                UpdateForegroundApps(force: true);
                var p = new ForegroundAppsPopup(_lastForegroundApps, _backgroundApps);
                _foregroundAppsPopup = p;
                p.Closed += (s, args) => { if (_foregroundAppsPopup == p) _foregroundAppsPopup = null; };
                return p;
            }, alignRight: false);
        }

        // ===================== BACKGROUND APPS / TRAY (RIGHT) =====================
        private void UpdateBackgroundApps(bool force)
        {
            if (force)
            {
                var apps = _backgroundApps.GetBackgroundApps(_ownHwnd);
                ApplyBackgroundAppsUi(apps, true);
                return;
            }

            if (_bgAppsFetchInFlight) return;
            _bgAppsFetchInFlight = true;
            IntPtr ownHwnd = _ownHwnd;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var apps = _backgroundApps.GetBackgroundApps(ownHwnd);
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!_isShuttingDown && !IsAnyPopupOpen())
                        {
                            ApplyBackgroundAppsUi(apps, false);
                        }
                    }));
                }
                catch { }
                finally
                {
                    _bgAppsFetchInFlight = false;
                }
            });
        }

        private void ApplyBackgroundAppsUi(List<RunningAppInfo> apps, bool force)
        {
            string sig = string.Join("|", apps.Select(a => a.Key));
            if (!force && sig == _lastBackgroundAppsSignature) return;

            _lastBackgroundAppsSignature = sig;
            _lastBackgroundApps = apps;

            BackgroundAppsPanel.Children.Clear();

            var btnStyle = (Style)Application.Current.Resources["BarItemButton"];
            var greenBrush = (Brush)Application.Current.Resources["ThemeGreen"];

            int maxInline = _app.Config.MaxInlineApps;
            int shown = 0;

            foreach (var app in apps)
            {
                if (shown >= maxInline) break;
                shown++;

                var captured = app;

                var img = new Image
                {
                    Source = app.Icon,
                    Width = 14,
                    Height = 14,
                    VerticalAlignment = VerticalAlignment.Center
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);

                var grid = new Grid();
                grid.Children.Add(img);

                if (app.IsBackgroundTray)
                {
                    var dot = new Border
                    {
                        Width = 4,
                        Height = 4,
                        CornerRadius = new CornerRadius(2),
                        Background = greenBrush,
                        HorizontalAlignment = System.Windows.HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(0, 0, -1, 2)
                    };
                    grid.Children.Add(dot);
                }

                var btn = new Button
                {
                    Style = btnStyle,
                    Content = grid,
                    Padding = new Thickness(4, 0, 4, 0),
                    ToolTip = app.Title
                };
                btn.Click += (s, e) => _backgroundApps.ActivateApp(captured);

                BackgroundAppsPanel.Children.Add(btn);
            }
        }

        private void UpdateTrayVisibility()
        {
            bool expanded = _app.Config.ExpandBackgroundApps;
            BackgroundAppsPanel.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            TrayToggleIcon.Text = expanded ? "›" : "‹";
        }

        private void TrayToggleButton_Click(object sender, RoutedEventArgs e)
        {
            _app.Config.ExpandBackgroundApps = !_app.Config.ExpandBackgroundApps;
            _app.Config.Save();
            UpdateTrayVisibility();
        }

        private void TrayOverflowButton_MouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            TogglePopup(TrayOverflowButton, () =>
            {
                UpdateBackgroundApps(force: true);
                var p = new TrayAppsPopup(_lastBackgroundApps, _backgroundApps);
                _trayAppsPopup = p;
                p.Closed += (s, args) => { if (_trayAppsPopup == p) _trayAppsPopup = null; };
                return p;
            }, alignRight: true);
        }

        // ===================== AUDIO =====================
        private void UpdateAudio()
        {
            if (_audioFetchInFlight) return;
            _audioFetchInFlight = true;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var status = _audio.GetStatus();
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!_isShuttingDown)
                        {
                            ApplyAudioUi(status);
                        }
                    }));
                }
                catch { }
                finally
                {
                    _audioFetchInFlight = false;
                }
            });
        }

        private void ApplyAudioUi(AudioStatus status)
        {
            if (!status.IsAvailable)
            {
                VolumeButton.Visibility = Visibility.Collapsed;
                return;
            }
            VolumeButton.Visibility = Visibility.Visible;

            var fgBrush = (Brush)Application.Current.Resources["ThemeFg"];
            var redBrush = (Brush)Application.Current.Resources["ThemeRed"];

            if (status.IsMuted || status.VolumePercent == 0)
            {
                VolumeIcon.Text = "󰖁";
                VolumeIcon.Foreground = redBrush;
                VolumeButton.ToolTip = "Audio silenciado (clic: volumen y dispositivos · clic medio: activar · rueda: ajustar)";
            }
            else
            {
                VolumeIcon.Text = status.VolumePercent >= 60 ? "󰕾" : (status.VolumePercent >= 25 ? "󰖀" : "󰕿");
                VolumeIcon.Foreground = fgBrush;
                VolumeButton.ToolTip = string.Format("Volumen: {0}% (clic: volumen y dispositivos · clic medio: silenciar · rueda: ajustar)", status.VolumePercent);
            }

            VolumeLabel.Text = status.VolumePercent + "%";
            VolumeLabel.Foreground = VolumeIcon.Foreground;
            VolumeLabel.Visibility = _app.Config.ShowVolumePercent ? Visibility.Visible : Visibility.Collapsed;
        }

        private void VolumeButton_MouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            TogglePopup(VolumeButton, () =>
            {
                var p = new AudioPopup(_audio, UpdateAudio);
                _audioPopup = p;
                p.Closed += (s, args) => { if (_audioPopup == p) _audioPopup = null; };
                return p;
            }, alignRight: true);
        }

        private void VolumeButton_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Middle)
            {
                _audio.ToggleMute();
                UpdateAudio();
                e.Handled = true;
            }
        }

        private void VolumeButton_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            _audio.AdjustVolume(e.Delta > 0 ? 2 : -2);
            UpdateAudio();
            e.Handled = true;
        }

        // ===================== SYSTEM METRICS =====================
        private void UpdateSystemMetrics()
        {
            if (_metricsFetchInFlight) return;
            _metricsFetchInFlight = true;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var m = _metrics.ReadMetrics();
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!_isShuttingDown)
                        {
                            ApplySystemMetricsUi(m);
                        }
                    }));
                }
                catch { }
                finally
                {
                    _metricsFetchInFlight = false;
                }
            });
        }

        private void ApplySystemMetricsUi(SystemMetrics m)
        {

            var fgBrush = (Brush)Application.Current.Resources["ThemeFg"];
            var greenBrush = (Brush)Application.Current.Resources["ThemeGreen"];
            var yellowBrush = (Brush)Application.Current.Resources["ThemeYellow"];
            var redBrush = (Brush)Application.Current.Resources["ThemeRed"];
            var mutedBrush = (Brush)Application.Current.Resources["ThemeMuted"];

            // Network
            if (!m.IsNetworkConnected)
            {
                NetworkIcon.Text = "󰤭";
                NetworkIcon.Foreground = mutedBrush;
                NetworkButton.ToolTip = "Sin conexión a red";
            }
            else if (!m.IsWifi)
            {
                NetworkIcon.Text = "󰈀";
                NetworkIcon.Foreground = fgBrush;
                NetworkButton.ToolTip = "Ethernet: " + m.NetworkName;
            }
            else
            {
                NetworkIcon.Text = m.WifiSignalQuality >= 75 ? "󰤨"
                    : m.WifiSignalQuality >= 50 ? "󰤥"
                    : m.WifiSignalQuality >= 25 ? "󰤢" : "󰤟";
                NetworkIcon.Foreground = fgBrush;
                NetworkButton.ToolTip = string.Format("Wi-Fi: {0} ({1}%)", m.NetworkName, m.WifiSignalQuality);
            }

            // CPU & RAM
            CpuButton.ToolTip = string.Format("CPU: {0}%\nRAM: {1:0.0} / {2:0.0} GB ({3}%)\nClic para Administrador de tareas",
                m.CpuPercent, m.RamUsedGb, m.RamTotalGb, m.RamPercent);
            CpuLabel.Text = m.CpuPercent + "%";
            CpuLabel.Visibility = _app.Config.ShowCpuPercent ? Visibility.Visible : Visibility.Collapsed;

            // Battery
            if (!m.HasBattery)
            {
                BatteryButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                BatteryButton.Visibility = Visibility.Visible;
                BatteryIcon.Text = GetBatteryGlyph(m.BatteryPercent, m.IsCharging);
                BatteryLabel.Text = m.BatteryPercent + "%";
                BatteryLabel.Visibility = _app.Config.ShowBatteryPercent ? Visibility.Visible : Visibility.Collapsed;

                Brush batBrush = fgBrush;
                if (m.IsCharging) batBrush = greenBrush;
                else if (m.BatteryPercent <= 15) batBrush = redBrush;
                else if (m.BatteryPercent <= 30) batBrush = yellowBrush;

                BatteryIcon.Foreground = batBrush;
                BatteryLabel.Foreground = batBrush;

                string stateText = m.IsCharging ? "Cargando" : (m.IsPluggedIn ? "Conectado" : "En batería");
                BatteryButton.ToolTip = string.Format("Batería: {0}% ({1})", m.BatteryPercent, stateText);
            }
        }

        private string GetBatteryGlyph(int percent, bool charging)
        {
            if (charging) return "󰂄";
            if (percent >= 95) return "󰁹";
            if (percent >= 85) return "󰂂";
            if (percent >= 75) return "󰂁";
            if (percent >= 65) return "󰂀";
            if (percent >= 55) return "󰁿";
            if (percent >= 45) return "󰁾";
            if (percent >= 35) return "󰁽";
            if (percent >= 25) return "󰁼";
            if (percent >= 15) return "󰁻";
            if (percent >= 5) return "󰁺";
            return "󰂎";
        }

        // ===================== CLICK ACTIONS =====================
        private void StartButton_MouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            TogglePopup(StartButton, () =>
            {
                var p = new StartMenuPopup(_app.InstalledApps);
                _startMenuPopup = p;
                p.Closed += (s, args) => { if (_startMenuPopup == p) _startMenuPopup = null; };
                return p;
            }, alignRight: false);
        }

        private void StartButton_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Middle)
            {
                NativeMethods.OpenTaskView();
                e.Handled = true;
            }
        }

        private void ClockButton_MouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            TogglePopup(ClockButton, () =>
            {
                var p = new CalendarPopup();
                _calendarPopup = p;
                p.Closed += (s, args) => { if (_calendarPopup == p) _calendarPopup = null; };
                return p;
            }, alignRight: false, center: true);
        }

        private void BluetoothButton_MouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            TogglePopup(BluetoothButton, () =>
            {
                var p = new BluetoothPopup(_bluetooth);
                _bluetoothPopup = p;
                p.Closed += (s, args) => { if (_bluetoothPopup == p) _bluetoothPopup = null; };
                return p;
            }, alignRight: true);
        }

        private void NetworkButton_MouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            TogglePopup(NetworkButton, () =>
            {
                var p = new NetworkPopup(_network, UpdateSystemMetrics);
                _networkPopup = p;
                p.Closed += (s, args) => { if (_networkPopup == p) _networkPopup = null; };
                return p;
            }, alignRight: true);
        }

        private void NotificationsButton_MouseLeftDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            TogglePopup(NotificationsButton, () =>
            {
                var p = new NotificationsPopup(_app.Notifications);
                _notificationsPopup = p;
                p.Closed += (s, args) => { if (_notificationsPopup == p) _notificationsPopup = null; };
                return p;
            }, alignRight: true);
        }

        private void CpuButton_Click(object sender, RoutedEventArgs e)
        {
            OpenTaskManagerPerformanceTab();
        }

        private void OpenTaskManagerPerformanceTab()
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    // Set Windows 11 Task Manager default start page to Performance (index 1)
                    string tmDir = System.IO.Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        @"Microsoft\Windows\TaskManager");
                    string tmSettings = System.IO.Path.Combine(tmDir, "settings.json");

                    try
                    {
                        System.IO.Directory.CreateDirectory(tmDir);
                        var ser = new System.Web.Script.Serialization.JavaScriptSerializer();
                        Dictionary<string, object> dict = null;
                        if (System.IO.File.Exists(tmSettings))
                        {
                            dict = ser.Deserialize<Dictionary<string, object>>(System.IO.File.ReadAllText(tmSettings, System.Text.Encoding.UTF8));
                        }
                        if (dict == null) dict = new Dictionary<string, object>();
                        dict["DefaultStartPage"] = 1;
                        dict["StartUpTab"] = 1;
                        System.IO.File.WriteAllText(tmSettings, ser.Serialize(dict), new System.Text.UTF8Encoding(false));
                    }
                    catch { }

                    try
                    {
                        using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\TaskManager"))
                        {
                            if (key != null) key.SetValue("StartUpTab", 1, Microsoft.Win32.RegistryValueKind.DWord);
                        }
                    }
                    catch { }

                    Process.Start("taskmgr.exe");
                }
                catch { }
            });
        }

        private void BatteryButton_Click(object sender, RoutedEventArgs e)
        {
            LaunchUri("ms-settings:powersleep");
        }

        private void MenuButton_Click(object sender, RoutedEventArgs e)
        {
            OpenOmarchyMenu(MenuButton, atMousePoint: false);
        }

        private void Bar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Clicking empty bar space cleanly closes any open popup
            _app.CloseActivePopup();
        }

        private void Bar_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            _app.CloseActivePopup();
            OpenOmarchyMenu(this, atMousePoint: true);
            e.Handled = true;
        }

        // ===================== OMARCHY CONTEXT MENU =====================
        private void OpenOmarchyMenu(UIElement target, bool atMousePoint)
        {
            var menu = new ContextMenu();
            _app.RegisterContextMenu(menu);

            // Themes submenu
            var themeMenu = new MenuItem { Header = "Tema de Winmarchy" };
            foreach (var preset in ThemePalette.Presets)
            {
                var captured = preset;
                var item = new MenuItem
                {
                    Header = preset.Name,
                    IsCheckable = true,
                    IsChecked = string.Equals(_app.Config.Theme, preset.Id, StringComparison.OrdinalIgnoreCase)
                };
                item.Click += (s, e) => _app.ApplyTheme(captured.Id);
                themeMenu.Items.Add(item);
            }
            themeMenu.Items.Add(new Separator());
            themeMenu.Items.Add(CreateToggleItem("Sincronizar con Windows y Terminal", _app.Config.SyncSystemTheme, v =>
            {
                _app.Config.SyncSystemTheme = v;
                _app.Config.Save();
                if (v)
                {
                    var cur = _app.CurrentTheme;
                    bool compact = _app.Config.CompactExplorer;
                    ThreadPool.QueueUserWorkItem(_ => _app.ThemeSync.SyncAll(cur, compact));
                }
            }));

            var syncNow = new MenuItem { Header = "Aplicar tema a Windows y Terminal ahora" };
            syncNow.Click += (s, e) =>
            {
                var cur = _app.CurrentTheme;
                bool compact = _app.Config.CompactExplorer;
                ThreadPool.QueueUserWorkItem(_ => _app.ThemeSync.SyncAll(cur, compact));
            };
            themeMenu.Items.Add(syncNow);

            var genWp = new MenuItem { Header = "Generar y aplicar wallpaper 4K del tema" };
            genWp.Click += (s, e) =>
            {
                var cur = _app.CurrentTheme;
                ThreadPool.QueueUserWorkItem(_ => _app.ThemeSync.GenerateAndApplyWallpaper(cur));
            };
            themeMenu.Items.Add(genWp);

            var openPresets = new MenuItem { Header = "Abrir presets (Windhawk / VS Code / Obsidian)" };
            openPresets.Click += (s, e) => _app.ThemeSync.OpenPresetsFolder(_app.CurrentTheme);
            themeMenu.Items.Add(openPresets);

            var restoreWin = new MenuItem { Header = "Restaurar tema original de Windows" };
            restoreWin.Click += (s, e) =>
            {
                _app.Config.SyncSystemTheme = false;
                _app.Config.Save();
                ThreadPool.QueueUserWorkItem(_ => _app.ThemeSync.RestoreOriginalTheme());
            };
            themeMenu.Items.Add(restoreWin);

            menu.Items.Add(themeMenu);

            // Widgets submenu
            var widgetsMenu = new MenuItem { Header = "Módulos visibles" };
            widgetsMenu.Items.Add(CreateToggleItem("Mostrar segundos en reloj", _app.Config.ShowClockSeconds, v =>
            {
                _app.Config.ShowClockSeconds = v;
                _app.Config.Save();
                UpdateClock();
            }));
            widgetsMenu.Items.Add(CreateToggleItem("Mostrar % de volumen", _app.Config.ShowVolumePercent, v =>
            {
                _app.Config.ShowVolumePercent = v;
                _app.Config.Save();
                UpdateAudio();
            }));
            widgetsMenu.Items.Add(CreateToggleItem("Mostrar % de CPU", _app.Config.ShowCpuPercent, v =>
            {
                _app.Config.ShowCpuPercent = v;
                _app.Config.Save();
                UpdateSystemMetrics();
            }));
            widgetsMenu.Items.Add(CreateToggleItem("Mostrar % de batería", _app.Config.ShowBatteryPercent, v =>
            {
                _app.Config.ShowBatteryPercent = v;
                _app.Config.Save();
                UpdateSystemMetrics();
            }));
            menu.Items.Add(widgetsMenu);

            menu.Items.Add(new Separator());

            menu.Items.Add(CreateToggleItem("Reservar espacio de pantalla", _app.Config.ReserveScreenSpace, v =>
            {
                _app.Config.ReserveScreenSpace = v;
                _app.SaveAndApplySettings();
            }));

            var posMenu = new MenuItem { Header = "Posición de la barra" };
            var topPos = new MenuItem
            {
                Header = "Arriba",
                IsCheckable = true,
                IsChecked = !IsBottomDocked()
            };
            topPos.Click += (s, e) =>
            {
                _app.Config.Position = "top";
                _app.SaveAndApplySettings();
            };
            var bottomPos = new MenuItem
            {
                Header = "Abajo",
                IsCheckable = true,
                IsChecked = IsBottomDocked()
            };
            bottomPos.Click += (s, e) =>
            {
                _app.Config.Position = "bottom";
                _app.SaveAndApplySettings();
            };
            posMenu.Items.Add(topPos);
            posMenu.Items.Add(bottomPos);
            menu.Items.Add(posMenu);

            menu.Items.Add(CreateToggleItem("Mostrar en todos los monitores", _app.Config.ShowOnAllMonitors, v =>
            {
                _app.Config.ShowOnAllMonitors = v;
                _app.SaveAndApplySettings();
            }));

            menu.Items.Add(CreateToggleItem("Borde activo estilo Hyprland", _app.Config.ShowActiveWindowBorder, v =>
            {
                _app.Config.ShowActiveWindowBorder = v;
                _app.Config.Save();
                if (_app.ActiveBorder != null) _app.ActiveBorder.SetEnabled(v);
            }));

            menu.Items.Add(CreateToggleItem("Vista compacta en el Explorador", _app.Config.CompactExplorer, v =>
            {
                _app.Config.CompactExplorer = v;
                _app.Config.Save();
                ThreadPool.QueueUserWorkItem(_ => _app.ThemeSync.ApplyExplorerCompactMode(v));
            }));

            menu.Items.Add(CreateToggleItem("Capturar alertas de barra inferior (Teams)", _app.Config.CaptureTaskbarFlashes, v =>
            {
                _app.Config.CaptureTaskbarFlashes = v;
                _app.Config.Save();
            }));

            menu.Items.Add(CreateToggleItem("Ocultar barra inferior de Windows", _app.Config.HideWindowsTaskbar, v =>
            {
                _app.Config.HideWindowsTaskbar = v;
                _app.Config.Save();
                _app.ApplyWindowsTaskbarVisibility();
            }));

            menu.Items.Add(CreateToggleItem("Iniciar con Windows", _app.IsAutoStartEnabled(), v =>
            {
                _app.SetAutoStart(v);
            }));

            menu.Items.Add(new Separator());

            var openConfig = new MenuItem { Header = "Editar config.json" };
            openConfig.Click += (s, e) => _app.OpenConfigFile();
            menu.Items.Add(openConfig);

            var reload = new MenuItem { Header = "Recargar barra" };
            reload.Click += (s, e) => _app.ReloadConfigAndBars();
            menu.Items.Add(reload);

            menu.Items.Add(new Separator());

            var exit = new MenuItem { Header = "Cerrar Winmarchy" };
            exit.Click += (s, e) => _app.ExitApp();
            menu.Items.Add(exit);

            menu.PlacementTarget = target;
            menu.Placement = atMousePoint
                ? System.Windows.Controls.Primitives.PlacementMode.MousePoint
                : (IsBottomDocked()
                    ? System.Windows.Controls.Primitives.PlacementMode.Top
                    : System.Windows.Controls.Primitives.PlacementMode.Bottom);
            menu.IsOpen = true;
        }

        private MenuItem CreateToggleItem(string header, bool initialValue, Action<bool> onToggle)
        {
            var item = new MenuItem
            {
                Header = header,
                IsCheckable = true,
                IsChecked = initialValue
            };
            item.Click += (s, e) => onToggle(item.IsChecked);
            return item;
        }

        /// <summary>
        /// Single-click popup toggle & instant switching: clicking another icon while a popup is open
        /// closes the previous popup and immediately opens the new one in a single click; clicking the
        /// same icon cleanly toggles it closed.
        /// </summary>
        private void TogglePopup(FrameworkElement anchor, Func<Window> factory, bool alignRight = false, bool center = false)
        {
            if (_app.ActivePopupAnchor == anchor)
            {
                _app.CloseActivePopup();
                return;
            }
            if (_app.ShouldSuppressReopen(anchor))
            {
                return;
            }

            _app.CloseActivePopup();

            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_isShuttingDown) return;
                var popup = factory();
                if (popup != null)
                {
                    ShowPopupUnderElement(popup, anchor, alignRight, center);
                }
            }), DispatcherPriority.Input);
        }

        /// <summary>
        /// Positions and shows any popup in exact physical screen coordinates (Win32 SetWindowPos),
        /// guaranteeing pixel-accurate placement on multi-monitor & mixed-DPI setups (laptop + external monitor).
        /// </summary>
        private void ShowPopupUnderElement(Window popup, FrameworkElement anchor, bool alignRight = false, bool center = false)
        {
            _app.RegisterPopup(popup, anchor);

            Point anchorTopLeft = anchor.PointToScreen(new Point(0, 0));
            Point anchorBottomRight = anchor.PointToScreen(new Point(anchor.ActualWidth, anchor.ActualHeight));

            int anchorLeftPx = (int)Math.Round(anchorTopLeft.X);
            int anchorTopPx = (int)Math.Round(anchorTopLeft.Y);
            int anchorRightPx = (int)Math.Round(anchorBottomRight.X);
            int anchorBottomPx = (int)Math.Round(anchorBottomRight.Y);

            var monitorBounds = Screen.FromPoint(new System.Drawing.Point(anchorLeftPx, anchorTopPx)).Bounds;
            bool isBottom = IsBottomDocked();
            int initialY = isBottom ? Math.Max(monitorBounds.Top + 4, anchorTopPx - 360) : (anchorBottomPx + 2);

            popup.WindowStartupLocation = WindowStartupLocation.Manual;
            popup.Left = -20000;
            popup.Top = -20000;

            popup.SourceInitialized += (s, e) =>
            {
                IntPtr hwnd = new WindowInteropHelper(popup).Handle;
                if (hwnd == IntPtr.Zero) return;
                int approxX = alignRight ? Math.Max(monitorBounds.Left + 4, anchorRightPx - 320)
                    : (center ? Math.Max(monitorBounds.Left + 4, anchorLeftPx - 120) : anchorLeftPx);
                NativeMethods.SetWindowPos(
                    hwnd, NativeMethods.HWND_TOPMOST,
                    approxX, initialY, 0, 0,
                    NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            };

            Action placeExact = () =>
            {
                IntPtr hwnd = new WindowInteropHelper(popup).Handle;
                if (hwnd == IntPtr.Zero) return;

                double dpiScale = 1.0;
                try
                {
                    uint dpi = NativeMethods.GetDpiForWindow(hwnd);
                    if (dpi >= 96) dpiScale = dpi / 96.0;
                }
                catch { }

                // Prefer WPF's laid-out ActualWidth/ActualHeight * target DPI (avoids Win32 CW_USEDEFAULT before first paint)
                int popupWidthPx;
                int popupHeightPx;
                if (popup.ActualWidth > 40 && popup.ActualWidth < 900)
                {
                    popupWidthPx = (int)Math.Round(popup.ActualWidth * dpiScale);
                }
                else
                {
                    NativeMethods.RECT rcW;
                    popupWidthPx = (NativeMethods.GetWindowRect(hwnd, out rcW) && (rcW.right - rcW.left) < 900)
                        ? Math.Max(80, rcW.right - rcW.left)
                        : (int)Math.Round(300 * dpiScale);
                }

                if (popup.ActualHeight > 40 && popup.ActualHeight < 900)
                {
                    popupHeightPx = (int)Math.Round(popup.ActualHeight * dpiScale);
                }
                else
                {
                    NativeMethods.RECT rcH;
                    popupHeightPx = (NativeMethods.GetWindowRect(hwnd, out rcH) && (rcH.bottom - rcH.top) < 900)
                        ? Math.Max(80, rcH.bottom - rcH.top)
                        : (int)Math.Round(300 * dpiScale);
                }

                int physX = anchorLeftPx;
                if (center)
                {
                    physX = ((anchorLeftPx + anchorRightPx) / 2) - (popupWidthPx / 2);
                }
                else if (alignRight)
                {
                    physX = anchorRightPx - popupWidthPx;
                }

                if (physX < monitorBounds.Left + 4) physX = monitorBounds.Left + 4;
                if (physX + popupWidthPx > monitorBounds.Right - 4) physX = monitorBounds.Right - popupWidthPx - 4;

                int physY = isBottom ? (anchorTopPx - popupHeightPx - 2) : (anchorBottomPx + 2);
                if (physY < monitorBounds.Top + 4) physY = monitorBounds.Top + 4;
                if (physY + popupHeightPx > monitorBounds.Bottom - 4) physY = monitorBounds.Bottom - popupHeightPx - 4;

                NativeMethods.SetWindowPos(
                    hwnd, NativeMethods.HWND_TOPMOST,
                    physX, physY, 0, 0,
                    NativeMethods.SWP_NOSIZE | NativeMethods.SWP_SHOWWINDOW);
                NativeMethods.SetForegroundWindow(hwnd);
            };

            popup.Loaded += (s, e) => placeExact();
            popup.ContentRendered += (s, e) => placeExact();
            popup.SizeChanged += (s, e) =>
            {
                if (isBottom && popup.IsLoaded) placeExact();
            };

            popup.Show();
            popup.Activate();
        }

        private void LaunchUri(string uri)
        {
            try
            {
                Process.Start(new ProcessStartInfo { FileName = uri, UseShellExecute = true });
            }
            catch { }
        }
    }
}
