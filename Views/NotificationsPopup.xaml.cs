using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Winmarchy.Services;

namespace Winmarchy.Views
{
    public partial class NotificationsPopup : Window
    {
        private readonly NotificationService _service;

        public NotificationsPopup(NotificationService service)
        {
            InitializeComponent();
            _service = service;
            Populate();
        }

        private void Populate()
        {
            NotificationsListPanel.Children.Clear();
            var items = _service.GetAll();
            ClearAllButton.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            var font = (FontFamily)Application.Current.Resources["OmarchyFont"];
            var fg = (Brush)Application.Current.Resources["ThemeFg"];
            var accent = (Brush)Application.Current.Resources["ThemeAccent"];
            var yellow = (Brush)Application.Current.Resources["ThemeYellow"];
            var muted = (Brush)Application.Current.Resources["ThemeMuted"];
            var red = (Brush)Application.Current.Resources["ThemeRed"];
            var btnStyle = (Style)Application.Current.Resources["BarItemButton"];

            if (items.Count == 0)
            {
                NotificationsListPanel.Children.Add(new TextBlock
                {
                    Text = "Sin notificaciones pendientes",
                    FontFamily = font,
                    FontSize = 11,
                    Foreground = muted,
                    Margin = new Thickness(4, 14, 4, 14),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                return;
            }

            foreach (var item in items)
            {
                var captured = item;

                var outer = new Grid();
                outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                outer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                if (item.Icon != null)
                {
                    var img = new Image
                    {
                        Source = item.Icon,
                        Width = 16,
                        Height = 16,
                        VerticalAlignment = VerticalAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Left
                    };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.Linear);
                    Grid.SetColumn(img, 0);
                    row.Children.Add(img);
                }
                else
                {
                    var bell = new TextBlock
                    {
                        Text = "󰂚",
                        FontFamily = font,
                        FontSize = 13,
                        Foreground = yellow,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(bell, 0);
                    row.Children.Add(bell);
                }

                var textPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                textPanel.Children.Add(new TextBlock
                {
                    Text = item.Count > 1 ? string.Format("{0} ({1})", item.AppName, item.Count) : item.AppName,
                    FontFamily = font,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = accent,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                textPanel.Children.Add(new TextBlock
                {
                    Text = item.Title,
                    FontFamily = font,
                    FontSize = 10,
                    Foreground = fg,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                Grid.SetColumn(textPanel, 1);
                row.Children.Add(textPanel);

                var timeText = new TextBlock
                {
                    Text = item.Timestamp.ToString("HH:mm"),
                    FontFamily = font,
                    FontSize = 10,
                    Foreground = muted,
                    Margin = new Thickness(8, 0, 2, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(timeText, 2);
                row.Children.Add(timeText);

                var openBtn = new Button
                {
                    Style = btnStyle,
                    Content = row,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(6, 6, 6, 6),
                    ToolTip = "Clic para abrir " + item.AppName
                };
                openBtn.Click += (s, e) =>
                {
                    Close();
                    _service.ActivateNotification(captured);
                };
                Grid.SetColumn(openBtn, 0);

                var dismissBtn = new Button
                {
                    Style = btnStyle,
                    Content = new TextBlock
                    {
                        Text = "×",
                        FontFamily = font,
                        FontSize = 13,
                        Foreground = muted
                    },
                    Padding = new Thickness(6, 4, 6, 4),
                    ToolTip = "Descartar"
                };
                dismissBtn.MouseEnter += (s, e) => ((TextBlock)dismissBtn.Content).Foreground = red;
                dismissBtn.MouseLeave += (s, e) => ((TextBlock)dismissBtn.Content).Foreground = muted;
                dismissBtn.Click += (s, e) =>
                {
                    _service.Dismiss(captured);
                    Populate();
                };
                Grid.SetColumn(dismissBtn, 1);

                outer.Children.Add(openBtn);
                outer.Children.Add(dismissBtn);
                NotificationsListPanel.Children.Add(outer);
            }
        }

        private void ClearAll_Click(object sender, RoutedEventArgs e)
        {
            _service.ClearAll();
            Populate();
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
