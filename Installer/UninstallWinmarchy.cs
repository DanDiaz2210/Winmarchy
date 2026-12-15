using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace WinmarchyUninstaller
{
    public static class Program
    {
        private const string AutoStartRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Winmarchy";
        private const string LegacyUninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OmarchyBar";

        private const int SW_SHOW = 5;
        private const uint SPI_SETDESKWALLPAPER = 0x0014;
        private const uint SPIF_UPDATEINIFILE = 0x01;
        private const uint SPIF_SENDWININICHANGE = 0x02;
        private const uint WM_SETTINGCHANGE = 0x001A;
        private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string windowTitle);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, string pvParam, uint fWinIni);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, string lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("shell32.dll")]
        private static extern void SHChangeNotify(uint wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

        [STAThread]
        public static void Main(string[] args)
        {
            var app = new Application();
            var win = BuildWindow();
            app.Run(win);
        }

        private static Window BuildWindow()
        {
            var bg = ParseBrush("#282c34");
            var surface = ParseBrush("#21252b");
            var border = ParseBrush("#181a1f");
            var fg = ParseBrush("#abb2bf");
            var muted = ParseBrush("#5c6370");
            var accent = ParseBrush("#61afef");
            var red = ParseBrush("#e06c75");
            var green = ParseBrush("#98c379");
            var font = new FontFamily("FiraCode Nerd Font Propo, Cascadia Mono, Segoe UI");

            var win = new Window
            {
                Title = "Desinstalar Winmarchy",
                Width = 460,
                SizeToContent = SizeToContent.Height,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize,
                Background = bg,
                FontFamily = font
            };

            var rootBorder = new Border
            {
                Background = bg,
                BorderBrush = border,
                BorderThickness = new Thickness(1)
            };

            var mainStack = new StackPanel();

            var header = new Border
            {
                Background = surface,
                BorderBrush = border,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 12, 12, 12)
            };
            header.MouseLeftButtonDown += (s, e) => { try { win.DragMove(); } catch { } };

            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal };
            titleStack.Children.Add(new TextBlock
            {
                Text = "󰆴 ",
                FontSize = 15,
                Foreground = red,
                VerticalAlignment = VerticalAlignment.Center
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "Desinstalar Winmarchy",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = fg,
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(titleStack, 0);

            var closeBtn = CreateFlatButton("×", muted, new Thickness(8, 2, 8, 2));
            closeBtn.FontSize = 15;
            closeBtn.Click += (s, e) => win.Close();
            Grid.SetColumn(closeBtn, 1);

            headerGrid.Children.Add(titleStack);
            headerGrid.Children.Add(closeBtn);
            header.Child = headerGrid;
            mainStack.Children.Add(header);

            var body = new StackPanel { Margin = new Thickness(18, 16, 18, 16) };
            body.Children.Add(new TextBlock
            {
                Text = "Esto cerrará Winmarchy, restaurará la barra inferior de Windows y revertirá los ajustes seleccionados:",
                FontSize = 12,
                Foreground = fg,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            });

            var chkRestoreWin = CreateCheckBox("Restaurar tema original de Windows y Windows Terminal", true, fg);
            var chkCleanShell = CreateCheckBox("Limpiar perfil de PowerShell y config de Alacritty", true, fg);
            var chkDeleteConfig = CreateCheckBox("Eliminar configuración y respaldos (%APPDATA%\\Winmarchy)", true, fg);

            body.Children.Add(chkRestoreWin);
            body.Children.Add(chkCleanShell);
            body.Children.Add(chkDeleteConfig);

            var statusText = new TextBlock
            {
                Text = "",
                FontSize = 11,
                Foreground = green,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };
            body.Children.Add(statusText);
            mainStack.Children.Add(body);

            var footer = new Border
            {
                Background = surface,
                BorderBrush = border,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(16, 10, 16, 10)
            };

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancelBtn = CreateFlatButton("Cancelar", muted, new Thickness(14, 7, 14, 7));
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += (s, e) => win.Close();

            var uninstallBtn = CreateFlatButton("Desinstalar ahora", bg, new Thickness(16, 7, 16, 7));
            uninstallBtn.Background = red;
            uninstallBtn.FontWeight = FontWeights.SemiBold;

            uninstallBtn.Click += (s, e) =>
            {
                uninstallBtn.IsEnabled = false;
                cancelBtn.IsEnabled = false;
                statusText.Visibility = Visibility.Visible;
                statusText.Foreground = accent;
                statusText.Text = "Desinstalando Winmarchy y restaurando Windows...";

                bool doRestoreWin = chkRestoreWin.IsChecked == true;
                bool doCleanShell = chkCleanShell.IsChecked == true;
                bool doDeleteConfig = chkDeleteConfig.IsChecked == true;

                ThreadPool.QueueUserWorkItem(_ =>
                {
                    string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

                    string installDir = Path.Combine(localAppData, "Winmarchy");
                    string legacyInstallDir = Path.Combine(localAppData, "OmarchyBar");
                    string appDataDir = Path.Combine(appData, "Winmarchy");
                    string legacyAppDataDir = Path.Combine(appData, "OmarchyBar");

                    KillProcesses("Winmarchy");
                    KillProcesses("OmarchyBar");

                    RestoreWindowsTaskbar();

                    if (doRestoreWin)
                    {
                        string backupBase = Directory.Exists(Path.Combine(appDataDir, "backup")) ? appDataDir : legacyAppDataDir;
                        RestoreWindowsAndTerminal(backupBase);
                    }

                    if (doCleanShell)
                    {
                        CleanPowerShellProfiles();
                        CleanAlacrittyIfManaged();
                    }

                    RemoveRegistryEntries();
                    RemoveShortcuts();

                    if (doDeleteConfig)
                    {
                        try { if (Directory.Exists(appDataDir)) Directory.Delete(appDataDir, true); } catch { }
                        try { if (Directory.Exists(legacyAppDataDir)) Directory.Delete(legacyAppDataDir, true); } catch { }
                    }

                    try { if (Directory.Exists(legacyInstallDir)) Directory.Delete(legacyInstallDir, true); } catch { }
                    ScheduleFolderCleanup(installDir);

                    win.Dispatcher.BeginInvoke(new Action(() =>
                    {
                        statusText.Foreground = green;
                        statusText.Text = "¡Winmarchy desinstalado correctamente! Windows ha sido restaurado.";
                        cancelBtn.Content = "Cerrar";
                        cancelBtn.IsEnabled = true;
                        uninstallBtn.Visibility = Visibility.Collapsed;
                    }));
                });
            };

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(uninstallBtn);
            footer.Child = btnRow;
            mainStack.Children.Add(footer);

            rootBorder.Child = mainStack;
            win.Content = rootBorder;
            win.KeyDown += (s, e) => { if (e.Key == Key.Escape) win.Close(); };
            return win;
        }

        private static void KillProcesses(string name)
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(name))
                {
                    try
                    {
                        p.Kill();
                        p.WaitForExit(2000);
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }
        }

        private static void RestoreWindowsTaskbar()
        {
            try
            {
                IntPtr mainBar = FindWindow("Shell_TrayWnd", null);
                if (mainBar != IntPtr.Zero) ShowWindow(mainBar, SW_SHOW);

                IntPtr sec = IntPtr.Zero;
                while ((sec = FindWindowEx(IntPtr.Zero, sec, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                {
                    ShowWindow(sec, SW_SHOW);
                }
            }
            catch { }
        }

        private static void RestoreWindowsAndTerminal(string appDataDir)
        {
            string backupDir = Path.Combine(appDataDir, "backup");
            try
            {
                // Always reset Windows DWM & Explorer defaults cleanly (overridden below if backup has custom values)
                WriteRegInt(@"Software\Microsoft\Windows\DWM", "ColorPrevalence", 0);
                DeleteRegValue(@"Software\Microsoft\Windows\DWM", "AccentColorInactive");
                int origCompact = 0;
                int origHideExt = 1;

                string regBackup = Path.Combine(backupDir, "windows-theme-backup.json");
                if (File.Exists(regBackup))
                {
                    var ser = new JavaScriptSerializer();
                    var state = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(regBackup, Encoding.UTF8));
                    if (state != null)
                    {
                        if (state.ContainsKey("AppsUseLightTheme"))
                            WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", Convert.ToInt32(state["AppsUseLightTheme"]));
                        if (state.ContainsKey("SystemUsesLightTheme"))
                            WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", Convert.ToInt32(state["SystemUsesLightTheme"]));
                        if (state.ContainsKey("ColorPrevalence"))
                            WriteRegInt(@"Software\Microsoft\Windows\DWM", "ColorPrevalence", Convert.ToInt32(state["ColorPrevalence"]));
                        if (state.ContainsKey("AccentColor") && Convert.ToInt32(state["AccentColor"]) != 0)
                            WriteRegInt(@"Software\Microsoft\Windows\DWM", "AccentColor", Convert.ToInt32(state["AccentColor"]));
                        if (state.ContainsKey("ColorizationColor") && Convert.ToInt32(state["ColorizationColor"]) != 0)
                            WriteRegInt(@"Software\Microsoft\Windows\DWM", "ColorizationColor", Convert.ToInt32(state["ColorizationColor"]));
                        if (state.ContainsKey("Explorer_UseCompactMode"))
                            origCompact = Convert.ToInt32(state["Explorer_UseCompactMode"]);
                        if (state.ContainsKey("Explorer_HideFileExt"))
                            origHideExt = Convert.ToInt32(state["Explorer_HideFileExt"]);
                        if (state.ContainsKey("WallPaper"))
                        {
                            string wp = state["WallPaper"] as string;
                            if (!string.IsNullOrEmpty(wp) && File.Exists(wp))
                            {
                                SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, wp, SPIF_UPDATEINIFILE | SPIF_SENDWININICHANGE);
                            }
                        }
                    }
                }

                // Always restore normal Windows 11 File Explorer spacing (UseCompactMode = 0) on uninstall
                WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", 0);
                WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", origHideExt);

                IntPtr res;
                SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, IntPtr.Zero, "ImmersiveColorSet", 2, 1000, out res);
                SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, IntPtr.Zero, "WindowsThemeElement", 2, 1000, out res);
                SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, IntPtr.Zero, "ShellState", 2, 1000, out res);
                SHChangeNotify(0x08000000, 0x0000, IntPtr.Zero, IntPtr.Zero);
                RefreshExplorerWindows();

                string wtBackup = Path.Combine(backupDir, "wt-settings.backup.json");
                string wtPath = FindWindowsTerminalSettingsPath();
                if (!string.IsNullOrEmpty(wtPath) && File.Exists(wtBackup))
                {
                    File.Copy(wtBackup, wtPath, true);
                }
            }
            catch { }
        }

        private static void CleanPowerShellProfiles()
        {
            string markerStart = "# >>> OMARCHY-THEME-START >>>";
            string markerEnd = "# <<< OMARCHY-THEME-END <<<";
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var targets = new[]
            {
                Path.Combine(docs, @"PowerShell\Microsoft.PowerShell_profile.ps1"),
                Path.Combine(docs, @"WindowsPowerShell\Microsoft.PowerShell_profile.ps1")
            };

            foreach (var target in targets)
            {
                try
                {
                    if (!File.Exists(target)) continue;
                    string content = File.ReadAllText(target, Encoding.UTF8);
                    int sIdx = content.IndexOf(markerStart, StringComparison.Ordinal);
                    int eIdx = content.IndexOf(markerEnd, StringComparison.Ordinal);
                    if (sIdx >= 0 && eIdx > sIdx)
                    {
                        string cleaned = (content.Substring(0, sIdx) + content.Substring(eIdx + markerEnd.Length)).Trim();
                        File.WriteAllText(target, cleaned, Encoding.UTF8);
                    }
                }
                catch { }
            }
        }

        private static void CleanAlacrittyIfManaged()
        {
            try
            {
                string toml = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"alacritty\alacritty.toml");
                if (File.Exists(toml))
                {
                    string head = File.ReadAllText(toml, Encoding.UTF8);
                    if (head.IndexOf("Winmarchy", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        head.IndexOf("OmarchyBar", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        File.Delete(toml);
                    }
                }
            }
            catch { }
        }

        private static void RemoveRegistryEntries()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRegPath, true))
                {
                    if (key != null)
                    {
                        key.DeleteValue("Winmarchy", false);
                        key.DeleteValue("OmarchyBar", false);
                    }
                }
            }
            catch { }

            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(LegacyUninstallRegPath, false); } catch { }
        }

        private static void RemoveShortcuts()
        {
            try
            {
                string programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                foreach (var folderName in new[] { "Winmarchy", "OmarchyBar" })
                {
                    string dir = Path.Combine(programs, folderName);
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                }
            }
            catch { }
        }

        private static void ScheduleFolderCleanup(string installDir)
        {
            if (string.IsNullOrEmpty(installDir) || !Directory.Exists(installDir)) return;
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"" + installDir + "\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
            }
            catch { }
        }

        private static string FindWindowsTerminalSettingsPath()
        {
            try
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string packages = Path.Combine(localAppData, "Packages");
                if (Directory.Exists(packages))
                {
                    foreach (var dir in Directory.GetDirectories(packages, "Microsoft.WindowsTerminal*"))
                    {
                        string candidate = Path.Combine(dir, @"LocalState\settings.json");
                        if (File.Exists(candidate)) return candidate;
                    }
                }
                string unpackaged = Path.Combine(localAppData, @"Microsoft\Windows Terminal\settings.json");
                if (File.Exists(unpackaged)) return unpackaged;
            }
            catch { }
            return null;
        }

        private static void WriteRegInt(string subKey, string valueName, int value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(subKey))
            {
                if (key != null) key.SetValue(valueName, value, RegistryValueKind.DWord);
            }
        }

        private static void RefreshExplorerWindows()
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);
                object windows = shellType.InvokeMember("Windows", System.Reflection.BindingFlags.InvokeMethod, null, shell, null);
                var enumerable = windows as System.Collections.IEnumerable;
                if (enumerable == null) return;
                foreach (object w in enumerable)
                {
                    try
                    {
                        w.GetType().InvokeMember("Refresh", System.Reflection.BindingFlags.InvokeMethod, null, w, null);
                    }
                    catch { }
                }
            }
            catch { }
        }

        private static void DeleteRegValue(string subKey, string valueName)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(subKey, true))
                {
                    if (key != null) key.DeleteValue(valueName, false);
                }
            }
            catch { }
        }

        private static SolidColorBrush ParseBrush(string hex)
        {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            b.Freeze();
            return b;
        }

        private static CheckBox CreateCheckBox(string text, bool isChecked, Brush fg)
        {
            return new CheckBox
            {
                Content = new TextBlock { Text = text, Foreground = fg, FontSize = 11.5, TextWrapping = TextWrapping.Wrap },
                IsChecked = isChecked,
                Margin = new Thickness(0, 0, 0, 8),
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        private static Button CreateFlatButton(string text, Brush fg, Thickness pad)
        {
            return new Button
            {
                Content = text,
                Foreground = fg,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = pad,
                Cursor = Cursors.Hand,
                FontSize = 12
            };
        }
    }
}
