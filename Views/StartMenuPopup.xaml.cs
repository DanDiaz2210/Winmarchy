using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Winmarchy.Services;

namespace Winmarchy.Views
{
    public partial class StartMenuPopup : Window
    {
        private readonly InstalledAppsService _installedApps;
        private List<InstalledAppItem> _allApps = new List<InstalledAppItem>();
        private string _pendingPowerAction;

        public StartMenuPopup(InstalledAppsService installedApps)
        {
            InitializeComponent();
            _installedApps = installedApps;
            UserNameText.Text = Environment.UserName;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            NativeMethods.PreparePopupWindow(new WindowInteropHelper(this).Handle);
            // Lock window size after initial layout so scrolling never triggers Win32 window re-measurement
            Width = ActualWidth;
            Height = ActualHeight;
            SizeToContent = SizeToContent.Manual;

            _allApps = _installedApps.GetApps(false);
            ApplyFilter(string.Empty);
            SearchBox.Focus();
            Keyboard.Focus(SearchBox);
        }

        private void ApplyFilter(string query)
        {
            string q = (query ?? string.Empty).Trim();
            SearchPlaceholder.Visibility = string.IsNullOrEmpty(q) ? Visibility.Visible : Visibility.Collapsed;

            IEnumerable<InstalledAppItem> filtered;
            if (string.IsNullOrEmpty(q))
            {
                filtered = _allApps;
            }
            else
            {
                string lower = q.ToLowerInvariant();
                // Prioritize prefix matches, then substring matches
                filtered = _allApps
                    .Where(a => a.Name.ToLowerInvariant().Contains(lower) ||
                                (a.Category != null && a.Category.ToLowerInvariant().Contains(lower)))
                    .OrderByDescending(a => a.Name.ToLowerInvariant().StartsWith(lower))
                    .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase);
            }

            var list = filtered.ToList();
            AppsListBox.ItemsSource = list;
            if (list.Count > 0)
            {
                AppsListBox.SelectedIndex = 0;
                AppsListBox.ScrollIntoView(list[0]);
            }
        }

        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            ApplyFilter(SearchBox.Text);
        }

        private void RefreshApps_Click(object sender, RoutedEventArgs e)
        {
            _allApps = _installedApps.GetApps(true);
            ApplyFilter(SearchBox.Text);
            SearchBox.Focus();
        }

        private void LaunchSelected()
        {
            var selected = AppsListBox.SelectedItem as InstalledAppItem;
            if (selected == null && AppsListBox.Items.Count > 0)
            {
                selected = AppsListBox.Items[0] as InstalledAppItem;
            }
            if (selected == null) return;

            Close();
            _installedApps.LaunchApp(selected);
        }

        private void AppsListBox_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (AppsListBox.SelectedItem != null)
            {
                LaunchSelected();
            }
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter)
            {
                LaunchSelected();
                e.Handled = true;
            }
            else if (e.Key == Key.Down)
            {
                if (AppsListBox.Items.Count > 0)
                {
                    int next = Math.Min(AppsListBox.Items.Count - 1, AppsListBox.SelectedIndex + 1);
                    AppsListBox.SelectedIndex = next;
                    AppsListBox.ScrollIntoView(AppsListBox.SelectedItem);
                }
                e.Handled = true;
            }
            else if (e.Key == Key.Up)
            {
                if (AppsListBox.Items.Count > 0)
                {
                    int prev = Math.Max(0, AppsListBox.SelectedIndex - 1);
                    AppsListBox.SelectedIndex = prev;
                    AppsListBox.ScrollIntoView(AppsListBox.SelectedItem);
                }
                e.Handled = true;
            }
        }

        // Quick Actions
        private void QuickFiles_Click(object sender, RoutedEventArgs e)
        {
            Close();
            StartProcess("explorer.exe");
        }

        private void QuickTerminal_Click(object sender, RoutedEventArgs e)
        {
            Close();
            if (!StartProcess("wt.exe"))
            {
                StartProcess("powershell.exe");
            }
        }

        private void QuickSettings_Click(object sender, RoutedEventArgs e)
        {
            Close();
            StartProcess("ms-settings:");
        }

        private void QuickTaskMgr_Click(object sender, RoutedEventArgs e)
        {
            Close();
            StartProcess("taskmgr.exe");
        }

        // Power Actions (safe confirmation on restart/shutdown)
        private void PowerLock_Click(object sender, RoutedEventArgs e)
        {
            Close();
            NativeMethods.LockWorkStation();
        }

        private void PowerSleep_Click(object sender, RoutedEventArgs e)
        {
            Close();
            NativeMethods.SetSuspendState(false, false, false);
        }

        private void PowerRestart_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingPowerAction == "restart")
            {
                Close();
                StartProcess("shutdown.exe", "/r /t 0");
            }
            else
            {
                _pendingPowerAction = "restart";
                PowerConfirmText.Text = "¿Reiniciar? Clic de nuevo";
                PowerConfirmHint.Visibility = Visibility.Visible;
            }
        }

        private void PowerShutdown_Click(object sender, RoutedEventArgs e)
        {
            if (_pendingPowerAction == "shutdown")
            {
                Close();
                StartProcess("shutdown.exe", "/s /t 0");
            }
            else
            {
                _pendingPowerAction = "shutdown";
                PowerConfirmText.Text = "¿Apagar? Clic de nuevo";
                PowerConfirmHint.Visibility = Visibility.Visible;
            }
        }

        private void CancelPowerConfirm_Click(object sender, RoutedEventArgs e)
        {
            _pendingPowerAction = null;
            PowerConfirmHint.Visibility = Visibility.Collapsed;
        }

        private bool StartProcess(string fileName, string args = null)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    UseShellExecute = true
                };
                if (!string.IsNullOrEmpty(args)) psi.Arguments = args;
                Process.Start(psi);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            var app = Application.Current as App;
            if (app != null) app.HandlePopupDeactivated(this);
            else { try { Close(); } catch { } }
        }
    }
}
