using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Winmarchy.Services;

namespace Winmarchy.Views
{
    public partial class ForegroundAppsPopup : Window
    {
        private readonly BackgroundAppsService _appsService;

        public ForegroundAppsPopup(List<RunningAppInfo> apps, BackgroundAppsService appsService)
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
            var accent = (Brush)Application.Current.Resources["ThemeAccent"];
            var muted = (Brush)Application.Current.Resources["ThemeMuted"];
            var red = (Brush)Application.Current.Resources["ThemeRed"];
            var hoverBg = (Brush)Application.Current.Resources["ThemeSurfaceHover"];
            var bgPanel = (Brush)Application.Current.Resources["ThemeBg"];
            var btnStyle = (Style)Application.Current.Resources["BarItemButton"];

            if (apps.Count == 0)
            {
                AppsListPanel.Children.Add(new TextBlock
                {
                    Text = "Sin ventanas abiertas en este escritorio",
                    FontFamily = font,
                    FontSize = 11,
                    Foreground = muted,
                    Margin = new Thickness(4, 10, 4, 10),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                return;
            }

            // Group windows by application name while preserving stable first-seen order
            var groups = new List<List<RunningAppInfo>>();
            var groupMap = new Dictionary<string, List<RunningAppInfo>>(StringComparer.OrdinalIgnoreCase);

            foreach (var app in apps)
            {
                string key = !string.IsNullOrWhiteSpace(app.Name) ? app.Name : (app.ProcessName ?? "App");
                List<RunningAppInfo> bucket;
                if (!groupMap.TryGetValue(key, out bucket))
                {
                    bucket = new List<RunningAppInfo>();
                    groupMap[key] = bucket;
                    groups.Add(bucket);
                }
                bucket.Add(app);
            }

            foreach (var group in groups)
            {
                if (group.Count == 1)
                {
                    AppsListPanel.Children.Add(BuildSingleWindowRow(group[0], font, fg, accent, muted, red, btnStyle));
                }
                else
                {
                    AppsListPanel.Children.Add(BuildGroupedAppSection(group, font, fg, accent, muted, red, bgPanel, hoverBg, btnStyle));
                }
            }
        }

        private UIElement BuildSingleWindowRow(
            RunningAppInfo app, FontFamily font, Brush fg, Brush accent, Brush muted, Brush red, Style btnStyle)
        {
            var captured = app;

            var outer = new Grid();
            outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            outer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (app.Icon != null)
            {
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
                row.Children.Add(img);
            }

            var titlesPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titlesPanel.Children.Add(new TextBlock
            {
                Text = app.Name,
                FontFamily = font,
                FontSize = 12,
                FontWeight = app.IsActive ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = app.IsActive ? accent : fg,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            if (!string.Equals(app.Title, app.Name, StringComparison.OrdinalIgnoreCase))
            {
                titlesPanel.Children.Add(new TextBlock
                {
                    Text = app.Title,
                    FontFamily = font,
                    FontSize = 10,
                    Foreground = muted,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }
            Grid.SetColumn(titlesPanel, 1);
            row.Children.Add(titlesPanel);

            if (app.IsActive || app.IsMinimized)
            {
                var badge = new TextBlock
                {
                    Text = app.IsActive ? "●" : "–",
                    FontFamily = font,
                    FontSize = 10,
                    Foreground = app.IsActive ? accent : muted,
                    Margin = new Thickness(6, 0, 2, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(badge, 2);
                row.Children.Add(badge);
            }

            var focusBtn = new Button
            {
                Style = btnStyle,
                Content = row,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(6, 5, 6, 5),
                ToolTip = app.Title
            };
            focusBtn.Click += (s, e) =>
            {
                Close();
                _appsService.ActivateOrToggleForegroundApp(captured);
            };
            Grid.SetColumn(focusBtn, 0);

            var closeBtn = CreateCloseButton(font, muted, red, btnStyle, () =>
            {
                _appsService.CloseWindow(captured);
                Close();
            });
            Grid.SetColumn(closeBtn, 1);

            outer.Children.Add(focusBtn);
            outer.Children.Add(closeBtn);
            return outer;
        }

        private UIElement BuildGroupedAppSection(
            List<RunningAppInfo> group, FontFamily font, Brush fg, Brush accent,
            Brush muted, Brush red, Brush bgPanel, Brush hoverBg, Style btnStyle)
        {
            var first = group[0];
            bool anyActive = group.Any(w => w.IsActive);

            var wrapper = new StackPanel();

            // Parent summary row: [Icon] AppName  (count) ▸
            var headerRow = new Grid();
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            headerRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            if (first.Icon != null)
            {
                var img = new Image
                {
                    Source = first.Icon,
                    Width = 14,
                    Height = 14,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.Linear);
                Grid.SetColumn(img, 0);
                headerRow.Children.Add(img);
            }

            var nameBlock = new TextBlock
            {
                Text = first.Name,
                FontFamily = font,
                FontSize = 12,
                FontWeight = anyActive ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = anyActive ? accent : fg,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(nameBlock, 1);
            headerRow.Children.Add(nameBlock);

            var countBadge = new Border
            {
                Background = hoverBg,
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5, 1, 5, 1),
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = group.Count.ToString(),
                    FontFamily = font,
                    FontSize = 10,
                    Foreground = anyActive ? accent : fg
                }
            };
            Grid.SetColumn(countBadge, 2);
            headerRow.Children.Add(countBadge);

            var chevron = new TextBlock
            {
                Text = "▸",
                FontFamily = font,
                FontSize = 11,
                Foreground = muted,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(chevron, 3);
            headerRow.Children.Add(chevron);

            // Indented sub-list of individual open windows / files
            var subListPanel = new StackPanel();
            foreach (var win in group)
            {
                var captured = win;

                var subOuter = new Grid();
                subOuter.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                subOuter.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var subRow = new Grid();
                subRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
                subRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                var dot = new TextBlock
                {
                    Text = win.IsActive ? "●" : (win.IsMinimized ? "–" : "·"),
                    FontFamily = font,
                    FontSize = 10,
                    Foreground = win.IsActive ? accent : muted,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(dot, 0);

                var fileTitle = new TextBlock
                {
                    Text = CleanSubWindowTitle(win.Title, first.Name),
                    FontFamily = font,
                    FontSize = 11,
                    FontWeight = win.IsActive ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = win.IsActive ? accent : fg,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(fileTitle, 1);

                subRow.Children.Add(dot);
                subRow.Children.Add(fileTitle);

                var subBtn = new Button
                {
                    Style = btnStyle,
                    Content = subRow,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(8, 4, 6, 4),
                    ToolTip = win.Title
                };
                subBtn.Click += (s, e) =>
                {
                    Close();
                    _appsService.ActivateOrToggleForegroundApp(captured);
                };
                Grid.SetColumn(subBtn, 0);

                var closeBtn = CreateCloseButton(font, muted, red, btnStyle, () =>
                {
                    _appsService.CloseWindow(captured);
                    Close();
                });
                Grid.SetColumn(closeBtn, 1);

                subOuter.Children.Add(subBtn);
                subOuter.Children.Add(closeBtn);
                subListPanel.Children.Add(subOuter);
            }

            var subContainer = new Border
            {
                Background = bgPanel,
                BorderBrush = hoverBg,
                BorderThickness = new Thickness(2, 0, 0, 0),
                Margin = new Thickness(12, 2, 2, 4),
                Padding = new Thickness(2, 2, 0, 2),
                Visibility = Visibility.Collapsed,
                Child = subListPanel
            };

            var headerBtn = new Button
            {
                Style = btnStyle,
                Content = headerRow,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(6, 6, 8, 6),
                ToolTip = string.Format("{0} ({1} ventanas) — clic para desplegar", first.Name, group.Count)
            };
            headerBtn.Click += (s, e) =>
            {
                bool expand = subContainer.Visibility != Visibility.Visible;
                subContainer.Visibility = expand ? Visibility.Visible : Visibility.Collapsed;
                chevron.Text = expand ? "▾" : "▸";
                chevron.Foreground = expand ? accent : muted;
            };

            wrapper.Children.Add(headerBtn);
            wrapper.Children.Add(subContainer);
            return wrapper;
        }

        private string CleanSubWindowTitle(string title, string appName)
        {
            if (string.IsNullOrWhiteSpace(title)) return appName;
            string suffix = " - " + appName;
            if (title.Length > suffix.Length && title.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            {
                return title.Substring(0, title.Length - suffix.Length).Trim();
            }
            return title;
        }

        private Button CreateCloseButton(FontFamily font, Brush muted, Brush red, Style btnStyle, Action onClick)
        {
            var closeBtn = new Button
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
                ToolTip = "Cerrar ventana"
            };
            closeBtn.MouseEnter += (s, e) => ((TextBlock)closeBtn.Content).Foreground = red;
            closeBtn.MouseLeave += (s, e) => ((TextBlock)closeBtn.Content).Foreground = muted;
            closeBtn.Click += (s, e) => onClick();
            return closeBtn;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            NativeMethods.PreparePopupWindow(new WindowInteropHelper(this).Handle);
            // Lock width but allow Height to adapt cleanly when expanding/collapsing grouped apps
            Width = ActualWidth;
            SizeToContent = SizeToContent.Height;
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
