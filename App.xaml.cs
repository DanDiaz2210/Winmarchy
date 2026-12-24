using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using Microsoft.Win32;
using Winmarchy.Models;
using Winmarchy.Services;
using Winmarchy.Views;
using Application = System.Windows.Application;

namespace Winmarchy
{
    public partial class App : Application
    {
        private const string MutexName = "Winmarchy_SingleInstance_Mutex_v1";
        private const string AutoStartRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AutoStartValueName = "Winmarchy";

        private Mutex _singleInstanceMutex;
        private readonly List<MainWindow> _bars = new List<MainWindow>();
        private int _openPopupCount;
        private Window _activePopup;
        private FrameworkElement _activePopupAnchor;
        private DateTime _activePopupOpenedUtc = DateTime.MinValue;
        private FrameworkElement _lastClosedAnchor;
        private DateTime _lastClosedUtc = DateTime.MinValue;

        public BarConfig Config { get; private set; }
        public ThemePalette CurrentTheme { get; private set; }
        public InstalledAppsService InstalledApps { get; private set; }
        public NotificationService Notifications { get; private set; }
        public ThemeSyncService ThemeSync { get; private set; }
        public ActiveBorderService ActiveBorder { get; private set; }
        public MusicService Music { get; private set; }
        public PomodoroService Pomodoro { get; private set; }
        public WhatsAppService WhatsApp { get; private set; }

        public bool IsAnyPopupOpenGlobally
        {
            get { return _openPopupCount > 0; }
        }

        public FrameworkElement ActivePopupAnchor
        {
            get { return _activePopupAnchor; }
        }

        public bool IsCursorOverAnyBar()
        {
            NativeMethods.POINT pt;
            if (!NativeMethods.GetCursorPos(out pt)) return false;

            for (int i = 0; i < _bars.Count; i++)
            {
                try
                {
                    IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(_bars[i]).Handle;
                    if (hwnd == IntPtr.Zero) continue;
                    NativeMethods.RECT rc;
                    if (NativeMethods.GetWindowRect(hwnd, out rc))
                    {
                        if (pt.X >= rc.left && pt.X <= rc.right && pt.Y >= rc.top && pt.Y <= rc.bottom)
                            return true;
                    }
                }
                catch { }
            }
            return false;
        }

        /// <summary>
        /// Called by every popup's Window_Deactivated handler.
        /// Prevents premature closure while switching directly to another bar icon in 1 click.
        /// </summary>
        public void HandlePopupDeactivated(Window popup)
        {
            if (popup == null) return;

            // Ignore spurious deactivation right as a brand-new popup finishes opening
            if (_activePopup == popup && (DateTime.UtcNow - _activePopupOpenedUtc).TotalMilliseconds < 220)
            {
                return;
            }

            // If the user clicked directly on Winmarchy (e.g., switching Red -> Sonido),
            // let the bar's PreviewMouseLeftButtonDown handler close this popup cleanly and open the next one in 1 click!
            if (IsCursorOverAnyBar())
            {
                return;
            }

            try { popup.Close(); } catch { }
        }

        public bool ShouldSuppressReopen(FrameworkElement anchor)
        {
            return anchor != null &&
                   _lastClosedAnchor == anchor &&
                   (DateTime.UtcNow - _lastClosedUtc).TotalMilliseconds < 280;
        }

        public void CloseActivePopup()
        {
            if (_activePopup != null)
            {
                var p = _activePopup;
                _lastClosedAnchor = _activePopupAnchor;
                _lastClosedUtc = DateTime.UtcNow;
                _activePopup = null;
                _activePopupAnchor = null;
                try { p.Close(); } catch { }
            }
        }

        public void RegisterPopup(Window popup, FrameworkElement anchor)
        {
            if (popup == null) return;
            _activePopup = popup;
            _activePopupAnchor = anchor;
            _activePopupOpenedUtc = DateTime.UtcNow;
            _openPopupCount++;
            popup.Closed += (s, e) =>
            {
                if (_openPopupCount > 0) _openPopupCount--;
                if (_activePopup == popup)
                {
                    _lastClosedAnchor = _activePopupAnchor;
                    _lastClosedUtc = DateTime.UtcNow;
                    _activePopup = null;
                    _activePopupAnchor = null;
                }
            };
        }

        public void RegisterContextMenu(System.Windows.Controls.ContextMenu menu)
        {
            if (menu == null) return;
            menu.Opened += (s, e) => _openPopupCount++;
            menu.Closed += (s, e) =>
            {
                if (_openPopupCount > 0) _openPopupCount--;
            };
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            bool createdNew;
            _singleInstanceMutex = new Mutex(true, MutexName, out createdNew);
            if (!createdNew)
            {
                Shutdown();
                return;
            }

            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            SessionEnding += (s, args) =>
            {
                NativeMethods.SetWindowsTaskbarVisible(true);
                CloseAllBars();
            };
            AppDomain.CurrentDomain.ProcessExit += (s, args) =>
            {
                NativeMethods.SetWindowsTaskbarVisible(true);
                CloseAllBars();
            };

            Config = BarConfig.Load();
            InstalledApps = new InstalledAppsService();
            InstalledApps.PreloadAsync();
            Notifications = new NotificationService();
            ThemeSync = new ThemeSyncService();
            ActiveBorder = new ActiveBorderService(Dispatcher);
            Music = new MusicService();
            Pomodoro = new PomodoroService(Config);
            WhatsApp = new WhatsAppService();
            ApplyTheme(Config.Theme, save: false);
            ApplyWindowsTaskbarVisibility();
            SpawnBars();
            ActiveBorder.SetEnabled(Config.ShowActiveWindowBorder);
            Music.SetEnabled(Config.ShowMusicModule);
            Pomodoro.SetEnabled(Config.ShowPomodoroModule);
            WhatsApp.SetEnabled(Config.ShowWhatsAppModule);
        }

        public void ApplyTheme(string themeId, bool save = true)
        {
            CurrentTheme = ThemePalette.GetById(themeId);
            Config.Theme = CurrentTheme.Id;

            Resources["ThemeBg"] = CurrentTheme.BackgroundBrush;
            Resources["ThemeSurface"] = CurrentTheme.SurfaceBrush;
            Resources["ThemeSurfaceHover"] = CurrentTheme.SurfaceHoverBrush;
            Resources["ThemeBorder"] = CurrentTheme.BorderBrush;
            Resources["ThemeFg"] = CurrentTheme.ForegroundBrush;
            Resources["ThemeMuted"] = CurrentTheme.MutedBrush;
            Resources["ThemeAccent"] = CurrentTheme.AccentBrush;
            Resources["ThemeGreen"] = CurrentTheme.GreenBrush;
            Resources["ThemeYellow"] = CurrentTheme.YellowBrush;
            Resources["ThemeRed"] = CurrentTheme.RedBrush;

            if (save) Config.Save();

            if (Config.SyncSystemTheme && ThemeSync != null)
            {
                var themeToSync = CurrentTheme;
                bool compact = Config.CompactExplorer;
                ThreadPool.QueueUserWorkItem(_ => ThemeSync.SyncAll(themeToSync, compact));
            }

            foreach (var bar in _bars)
            {
                bar.RefreshTheme();
            }
        }

        public void ReloadConfigAndBars()
        {
            Config = BarConfig.Load();
            InstalledApps = new InstalledAppsService();
            InstalledApps.PreloadAsync();
            ApplyTheme(Config.Theme, save: false);
            if (Music != null) Music.SetEnabled(Config.ShowMusicModule);
            if (Pomodoro != null)
            {
                Pomodoro.LoadFromConfig(Config);
                Pomodoro.SetEnabled(Config.ShowPomodoroModule);
            }
            if (WhatsApp != null) WhatsApp.SetEnabled(Config.ShowWhatsAppModule);
            RespawnBars();
        }

        public void SetMusicModuleEnabled(bool enabled)
        {
            Config.ShowMusicModule = enabled;
            Config.Save();
            if (Music != null) Music.SetEnabled(enabled);
            foreach (var bar in _bars)
            {
                bar.RefreshMusicModule();
            }
        }

        public void SetPomodoroModuleEnabled(bool enabled)
        {
            Config.ShowPomodoroModule = enabled;
            Config.Save();
            if (Pomodoro != null) Pomodoro.SetEnabled(enabled);
            foreach (var bar in _bars)
            {
                bar.RefreshPomodoroModule();
            }
        }

        public void SetWhatsAppModuleEnabled(bool enabled)
        {
            Config.ShowWhatsAppModule = enabled;
            Config.Save();
            if (WhatsApp != null) WhatsApp.SetEnabled(enabled);
            foreach (var bar in _bars)
            {
                bar.RefreshWhatsAppModule();
            }
        }

        public void SaveAndApplySettings()
        {
            Config.Save();
            RespawnBars();
        }

        public void SpawnBars()
        {
            CloseAllBars();

            if (Config.ShowOnAllMonitors)
            {
                foreach (var screen in Screen.AllScreens)
                {
                    var bar = new MainWindow(this, screen);
                    _bars.Add(bar);
                    bar.Show();
                }
            }
            else
            {
                var bar = new MainWindow(this, Screen.PrimaryScreen);
                _bars.Add(bar);
                bar.Show();
            }
        }

        public void RespawnBars()
        {
            Dispatcher.Invoke(SpawnBars);
        }

        public void CloseAllBars()
        {
            foreach (var bar in _bars)
            {
                try { bar.ShutdownBar(); } catch { }
            }
            _bars.Clear();
        }

        public void ApplyWindowsTaskbarVisibility()
        {
            if (Config != null && Config.HideWindowsTaskbar)
            {
                NativeMethods.SetWindowsTaskbarVisible(false);
            }
            else
            {
                NativeMethods.SetWindowsTaskbarVisible(true);
            }
        }

        public void ExitApp()
        {
            // Always restore the Windows taskbar and dispose active border overlay before exiting
            if (Music != null)
            {
                try { Music.Dispose(); } catch { }
            }
            if (Pomodoro != null)
            {
                try { Pomodoro.Dispose(); } catch { }
            }
            if (WhatsApp != null)
            {
                try { WhatsApp.Dispose(); } catch { }
            }
            if (ActiveBorder != null)
            {
                try { ActiveBorder.Dispose(); } catch { }
            }
            NativeMethods.SetWindowsTaskbarVisible(true);
            CloseAllBars();
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            try
            {
                if (_singleInstanceMutex != null)
                {
                    _singleInstanceMutex.ReleaseMutex();
                    _singleInstanceMutex.Dispose();
                }
            }
            catch { }
            Shutdown();
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(SpawnBars));
        }

        public bool IsAutoStartEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRegPath, false))
                {
                    var val = key != null ? key.GetValue(AutoStartValueName) as string : null;
                    return !string.IsNullOrEmpty(val);
                }
            }
            catch
            {
                return false;
            }
        }

        public void SetAutoStart(bool enabled)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRegPath, true))
                {
                    if (key == null) return;
                    if (enabled)
                    {
                        string exePath = Assembly.GetExecutingAssembly().Location;
                        key.SetValue(AutoStartValueName, "\"" + exePath + "\"");
                        key.DeleteValue("OmarchyBar", false);
                    }
                    else
                    {
                        key.DeleteValue(AutoStartValueName, false);
                        key.DeleteValue("OmarchyBar", false);
                    }
                }
            }
            catch { }
        }

        public void OpenConfigFile()
        {
            try
            {
                Config.Save();
                Process.Start(new ProcessStartInfo
                {
                    FileName = BarConfig.ConfigPath,
                    UseShellExecute = true
                });
            }
            catch { }
        }
    }
}
