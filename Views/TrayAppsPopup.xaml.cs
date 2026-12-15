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
    public partial class TrayAppsPopup : Window
    {
        private readonly BackgroundAppsService _appsService;

        public TrayAppsPopup(List<RunningAppInfo> apps, BackgroundAppsService appsService)
        {
            InitializeComponent();
            _appsService = appsService;
            Populate(apps);
        }

        private void Populate(List<RunningAppInfo> apps)
        {
            AppsListPanel.Children.Clear();
            CountBadge.Text = apps.Count.ToString();

            var font = (FontFamily)Application.Current.Resources["OmarchyFont"];
            var fg = (Brush)Application.Current.Resources["ThemeFg"];
            var muted = (Brush)Application.Current.Resources["ThemeMuted"];
            var green = (Brush)Application.Current.Resources["ThemeGreen"];
            var btnStyle = (Style)Application.Current.Resources["BarItemButton"];

            if (apps.Count == 0)
            {
                AppsListPanel.Children.Add(new TextBlock
                {
                    Text = "Sin apps activas detectadas",
                    FontFamily = font,
                    FontSize = 11,
                    Foreground = muted,
                    Margin = new Thickness(4, 8, 4, 8),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                return;
            }

            foreach (var app in apps)
            {
                var captured = app;

                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var img = new Image
                {
                    Source = app.Icon,
                    Width = 14,
                    Height = 14,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.Linear);
                Grid.SetColumn(img, 0);

                var label = new TextBlock
                {
                    Text = app.Name,
                    FontFamily = font,
                    FontSize = 12,
                    Foreground = fg,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(label, 1);

                var tag = new TextBlock
                {
                    Text = app.IsBackgroundTray ? "● tray" : "abierta",
                    FontFamily = font,
                    FontSize = 10,
                    Foreground = app.IsBackgroundTray ? green : muted,
                    Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(tag, 2);

                row.Children.Add(img);
                row.Children.Add(label);
                row.Children.Add(tag);

                var btn = new Button
                {
                    Style = btnStyle,
                    Content = row,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(6, 5, 6, 5),
                    ToolTip = app.Title
                };
                btn.Click += (s, e) =>
                {
                    Close();
                    _appsService.ActivateApp(captured);
                };

                AppsListPanel.Children.Add(btn);
            }
        }

        private void OpenNativeTray_Click(object sender, RoutedEventArgs e)
        {
            Close();
            NativeMethods.OpenSystemTrayOverflow();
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
