using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace WinmarchySetup
{
    public static class Program
    {
        private const string AppVersion = "1.3.4";
        private const string AutoStartRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string UserFontsRegPath = @"Software\Microsoft\Windows\CurrentVersion\Fonts";
        private const string NerdFontZipUrl = "https://github.com/ryanoasis/nerd-fonts/releases/latest/download/FiraCode.zip";
        private const string WhatsAppWidgetZipUrl = "https://github.com/gonzi19887/whatsapp-widget-win/archive/refs/heads/main.zip";
        private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Winmarchy";
        private const string LegacyUninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\OmarchyBar";

        private static readonly KeyValuePair<string, string>[] Themes = new[]
        {
            new KeyValuePair<string, string>("one-dark-pro", "One Dark Pro"),
            new KeyValuePair<string, string>("tokyo-night", "Tokyo Night"),
            new KeyValuePair<string, string>("matte-black", "Matte Black"),
            new KeyValuePair<string, string>("catppuccin-mocha", "Catppuccin Mocha"),
            new KeyValuePair<string, string>("gruvbox-dark", "Gruvbox Dark"),
            new KeyValuePair<string, string>("nord", "Nord"),
            new KeyValuePair<string, string>("kanagawa", "Kanagawa"),
            new KeyValuePair<string, string>("everforest", "Everforest"),
            new KeyValuePair<string, string>("rose-pine", "Rosé Pine"),
            new KeyValuePair<string, string>("gentleman-cute", "Gentleman Cute"),
            new KeyValuePair<string, string>("gentleman-sexy", "Gentleman Sexy"),
            new KeyValuePair<string, string>("gentleman-cute-light", "Gentleman Cute Light"),
            new KeyValuePair<string, string>("gentleman-sexy-light", "Gentleman Sexy Light"),
            new KeyValuePair<string, string>("catppuccin-latte", "Catppuccin Latte"),
            new KeyValuePair<string, string>("tokyo-night-day", "Tokyo Night Day"),
            new KeyValuePair<string, string>("everforest-light", "Everforest Light"),
            new KeyValuePair<string, string>("rose-pine-dawn", "Rosé Pine Dawn"),
            new KeyValuePair<string, string>("gruvbox-light", "Gruvbox Light"),
            new KeyValuePair<string, string>("one-light", "One Light")
        };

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
            var green = ParseBrush("#98c379");
            var red = ParseBrush("#e06c75");
            var font = new FontFamily("FiraCode Nerd Font Propo, Cascadia Mono, Segoe UI");

            var win = new Window
            {
                Title = "Instalador de Winmarchy",
                Width = 495,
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
                Text = "󰖳 ",
                FontSize = 15,
                Foreground = accent,
                VerticalAlignment = VerticalAlignment.Center
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "Winmarchy Setup  v" + AppVersion,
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

            var body = new StackPanel { Margin = new Thickness(18, 14, 18, 14) };
            body.Children.Add(new TextBlock
            {
                Text = "Entorno de escritorio estilo Omarchy para Windows 11 (barra superior, bordes Hyprland, tema y terminal). Instalación sin permisos de administrador y desinstalador nativo incluido.",
                FontSize = 11.5,
                Foreground = muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 12)
            });

            var themeRow = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            themeRow.Children.Add(new TextBlock
            {
                Text = "Tema predeterminado:",
                FontSize = 12,
                Foreground = fg,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            });

            var themeCombo = new ComboBox
            {
                Width = 200,
                HorizontalAlignment = HorizontalAlignment.Right,
                FontSize = 12,
                Padding = new Thickness(6, 4, 6, 4)
            };
            foreach (var kv in Themes)
            {
                themeCombo.Items.Add(kv.Value);
            }
            themeCombo.SelectedIndex = 0; // One Dark Pro
            DockPanel.SetDock(themeCombo, Dock.Right);
            themeRow.Children.Add(themeCombo);
            body.Children.Add(themeRow);

            var chkAutoStart = CreateCheckBox("Iniciar automáticamente con Windows", true, fg);
            var chkAllMonitors = CreateCheckBox("Mostrar barra superior en todos los monitores", true, fg);
            var chkHideTaskbar = CreateCheckBox("Ocultar barra inferior de Windows (alertas de Teams en Winmarchy)", true, fg);
            var chkActiveBorder = CreateCheckBox("Borde activo estilo Hyprland (sin teñir encabezados ni Zen)", true, fg);
            var chkMusicModule = CreateCheckBox("Módulo de música en la barra (visualizador, controles y popup)", true, fg);
            var chkPomodoroModule = CreateCheckBox("Temporizador Pomodoro en la barra (enfoque, descanso y popup)", true, fg);
            var chkWhatsAppModule = CreateCheckBox("Módulo opcional de WhatsApp Widget (Node.js 22 portátil, sin admin)", false, fg);
            var chkSyncTheme = CreateCheckBox("Configurar tema en Windows, Windows Terminal, Alacritty y PowerShell", true, fg);
            var chkCompactExplorer = CreateCheckBox("Vista compacta en el Explorador de archivos (espaciado reducido)", false, fg);
            var chkWallpaper = CreateCheckBox("Generar y aplicar wallpaper minimalista 4K del tema", false, fg);
            var chkInstallFont = CreateCheckBox("Instalar FiraCode Nerd Font (recomendada para iconos y terminal)", true, fg);

            body.Children.Add(chkAutoStart);
            body.Children.Add(chkAllMonitors);
            body.Children.Add(chkHideTaskbar);
            body.Children.Add(chkActiveBorder);
            body.Children.Add(chkMusicModule);
            body.Children.Add(chkPomodoroModule);
            body.Children.Add(chkWhatsAppModule);
            body.Children.Add(chkSyncTheme);
            body.Children.Add(chkCompactExplorer);
            body.Children.Add(chkWallpaper);
            body.Children.Add(chkInstallFont);

            var statusText = new TextBlock
            {
                Text = "",
                FontSize = 11.5,
                Foreground = accent,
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

            var installBtn = CreateFlatButton("Instalar Winmarchy", bg, new Thickness(18, 7, 18, 7));
            installBtn.Background = accent;
            installBtn.FontWeight = FontWeights.SemiBold;

            installBtn.Click += (s, e) =>
            {
                installBtn.IsEnabled = false;
                cancelBtn.IsEnabled = false;
                statusText.Visibility = Visibility.Visible;
                statusText.Foreground = accent;
                statusText.Text = "Instalando Winmarchy y aplicando configuración...";

                int selectedIdx = themeCombo.SelectedIndex >= 0 ? themeCombo.SelectedIndex : 0;
                string themeId = Themes[selectedIdx].Key;
                bool autoStart = chkAutoStart.IsChecked == true;
                bool allMonitors = chkAllMonitors.IsChecked == true;
                bool hideTaskbar = chkHideTaskbar.IsChecked == true;
                bool activeBorder = chkActiveBorder.IsChecked == true;
                bool musicModule = chkMusicModule.IsChecked == true;
                bool pomodoroModule = chkPomodoroModule.IsChecked == true;
                bool whatsappModule = chkWhatsAppModule.IsChecked == true;
                bool syncTheme = chkSyncTheme.IsChecked == true;
                bool compactExplorer = chkCompactExplorer.IsChecked == true;
                bool applyWallpaper = chkWallpaper.IsChecked == true;
                bool installFont = chkInstallFont.IsChecked == true;

                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                        string installDir = Path.Combine(localAppData, "Winmarchy");
                        Directory.CreateDirectory(installDir);

                        KillRunning("Winmarchy");
                        KillRunning("OmarchyBar");
                        CleanupLegacyInstall(localAppData);

                        string fontWarning = null;
                        if (installFont && !AreNerdFontsInstalled())
                        {
                            win.Dispatcher.BeginInvoke(new Action(() =>
                            {
                                statusText.Text = "Descargando e instalando FiraCode Nerd Font...";
                            }));
                            fontWarning = TryInstallFiraCodeNerdFont(localAppData);
                        }

                        string whatsappWarning = null;
                        if (whatsappModule)
                        {
                            win.Dispatcher.BeginInvoke(new Action(() =>
                            {
                                statusText.Text = "Verificando Node.js e instalando WhatsApp Widget...";
                            }));
                            whatsappWarning = TryInstallWhatsAppWidget(localAppData);
                        }

                        win.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            statusText.Text = "Instalando Winmarchy y aplicando configuración...";
                        }));

                        string appExe = Path.Combine(installDir, "Winmarchy.exe");
                        string appConfig = Path.Combine(installDir, "Winmarchy.exe.config");
                        string uninstExe = Path.Combine(installDir, "UninstallWinmarchy.exe");

                        ExtractResource("Winmarchy.exe", appExe);
                        ExtractResource("Winmarchy.exe.config", appConfig);
                        ExtractResource("UninstallWinmarchy.exe", uninstExe);

                        bool enableWhatsApp = whatsappModule && (whatsappWarning == null || File.Exists(Path.Combine(localAppData, "whatsapp-widget-win", "WhatsAppTray.exe")));
                        ConfigureInstalledApp(appExe, themeId, allMonitors, hideTaskbar, activeBorder, musicModule, pomodoroModule, enableWhatsApp, syncTheme, compactExplorer, applyWallpaper);
                        SetAutoStart(autoStart, appExe);
                        RegisterUninstaller(installDir, appExe, uninstExe);
                        CreateStartMenuShortcuts(appExe, uninstExe, installDir);

                        Process.Start(new ProcessStartInfo
                        {
                            FileName = appExe,
                            WorkingDirectory = installDir,
                            UseShellExecute = true
                        });

                        win.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            var warnings = new List<string>();
                            if (!string.IsNullOrEmpty(fontWarning))
                                warnings.Add("fuente: " + fontWarning);
                            if (!string.IsNullOrEmpty(whatsappWarning))
                                warnings.Add("WhatsApp Widget: " + whatsappWarning);

                            if (warnings.Count == 0)
                            {
                                statusText.Foreground = green;
                                statusText.Text = "¡Listo! Winmarchy quedó instalado, ejecutándose y registrado en Aplicaciones instaladas.";
                            }
                            else
                            {
                                statusText.Foreground = accent;
                                statusText.Text = "Winmarchy instalado con advertencias (" + string.Join("; ", warnings.ToArray()) + ").";
                            }
                            cancelBtn.Content = "Finalizar";
                            cancelBtn.IsEnabled = true;
                            installBtn.Visibility = Visibility.Collapsed;
                        }));
                    }
                    catch (Exception ex)
                    {
                        win.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            statusText.Foreground = red;
                            statusText.Text = "Error durante la instalación: " + ex.Message;
                            installBtn.IsEnabled = true;
                            cancelBtn.IsEnabled = true;
                        }));
                    }
                });
            };

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(installBtn);
            footer.Child = btnRow;
            mainStack.Children.Add(footer);

            rootBorder.Child = mainStack;
            win.Content = rootBorder;
            win.KeyDown += (s, e) => { if (e.Key == Key.Escape) win.Close(); };
            return win;
        }

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern int AddFontResourceW(string lpszFilename);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool SendNotifyMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        private static bool AreNerdFontsInstalled()
        {
            try
            {
                using (var fonts = new InstalledFontCollection())
                {
                    bool hasRegular = false;
                    bool hasPropo = false;
                    foreach (var family in fonts.Families)
                    {
                        if (string.Equals(family.Name, "FiraCode Nerd Font", StringComparison.OrdinalIgnoreCase))
                            hasRegular = true;
                        else if (string.Equals(family.Name, "FiraCode Nerd Font Propo", StringComparison.OrdinalIgnoreCase))
                            hasPropo = true;
                    }
                    return hasRegular && hasPropo;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string TryInstallFiraCodeNerdFont(string localAppData)
        {
            string tempZip = Path.Combine(Path.GetTempPath(), "Winmarchy-FiraCode-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                using (var client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "WinmarchySetup");
                    client.DownloadFile(NerdFontZipUrl, tempZip);
                }

                string userFontsDir = Path.Combine(localAppData, "Microsoft", "Windows", "Fonts");
                Directory.CreateDirectory(userFontsDir);

                int installedCount = 0;
                using (var archive = ZipFile.OpenRead(tempZip))
                using (var regKey = Registry.CurrentUser.CreateSubKey(UserFontsRegPath))
                {
                    foreach (var entry in archive.Entries)
                    {
                        string fileName = Path.GetFileName(entry.FullName);
                        if (!IsDesiredNerdFontFile(fileName)) continue;

                        string destPath = Path.Combine(userFontsDir, fileName);
                        entry.ExtractToFile(destPath, true);

                        if (regKey != null)
                        {
                            string regName = Path.GetFileNameWithoutExtension(fileName) + " (TrueType)";
                            regKey.SetValue(regName, destPath, RegistryValueKind.String);
                        }

                        AddFontResourceW(destPath);
                        installedCount++;
                    }
                }

                if (installedCount > 0)
                {
                    const uint WM_FONTCHANGE = 0x001D;
                    SendNotifyMessage(new IntPtr(0xFFFF), WM_FONTCHANGE, IntPtr.Zero, IntPtr.Zero);
                    return null;
                }

                return "no se encontraron archivos TTF en el paquete";
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
            finally
            {
                try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
            }
        }

        private static bool HasNode22OrNewer(string localAppData)
        {
            string portableNode = Path.Combine(Path.Combine(Path.Combine(localAppData, "Winmarchy"), "node"), "node.exe");
            if (CheckNodeExeVersion(portableNode)) return true;
            return CheckNodeExeVersion("node");
        }

        private static bool CheckNodeExeVersion(string nodeExecutable)
        {
            try
            {
                if (nodeExecutable.IndexOf('\\') >= 0 && !File.Exists(nodeExecutable)) return false;
                var psi = new ProcessStartInfo
                {
                    FileName = nodeExecutable,
                    Arguments = "-v",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var proc = Process.Start(psi))
                {
                    if (proc == null) return false;
                    string output = proc.StandardOutput.ReadToEnd().Trim();
                    proc.WaitForExit(5000);
                    if (proc.ExitCode != 0 || string.IsNullOrEmpty(output)) return false;
                    if (output.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                        output = output.Substring(1);
                    int dot = output.IndexOf('.');
                    string majorStr = dot > 0 ? output.Substring(0, dot) : output;
                    int major;
                    return int.TryParse(majorStr, out major) && major >= 22;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string EnsureNode22Installed(string localAppData)
        {
            if (HasNode22OrNewer(localAppData)) return null;

            string tempZip = Path.Combine(Path.GetTempPath(), "Winmarchy-Node22-" + Guid.NewGuid().ToString("N") + ".zip");
            string extractTemp = Path.Combine(Path.GetTempPath(), "Winmarchy-Node22-Ext-" + Guid.NewGuid().ToString("N"));
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                string shasums;
                using (var client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "WinmarchySetup");
                    shasums = client.DownloadString("https://nodejs.org/dist/latest-v22.x/SHASUMS256.txt");
                }

                var match = System.Text.RegularExpressions.Regex.Match(
                    shasums,
                    @"node-v22\.\d+\.\d+-win-x64\.zip",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (!match.Success)
                {
                    return "no se pudo localizar el paquete portátil de Node.js 22";
                }

                string zipName = match.Value;
                string zipUrl = "https://nodejs.org/dist/latest-v22.x/" + zipName;
                using (var client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "WinmarchySetup");
                    client.DownloadFile(zipUrl, tempZip);
                }

                ZipFile.ExtractToDirectory(tempZip, extractTemp);
                string rootFolder = Path.Combine(extractTemp, Path.GetFileNameWithoutExtension(zipName));
                if (!Directory.Exists(rootFolder))
                {
                    string[] dirs = Directory.GetDirectories(extractTemp);
                    if (dirs.Length == 0) return "paquete de Node.js vacío";
                    rootFolder = dirs[0];
                }

                string nodeTargetDir = Path.Combine(Path.Combine(localAppData, "Winmarchy"), "node");
                if (Directory.Exists(nodeTargetDir))
                {
                    try { Directory.Delete(nodeTargetDir, true); } catch { }
                }
                Directory.CreateDirectory(Path.GetDirectoryName(nodeTargetDir));
                Directory.Move(rootFolder, nodeTargetDir);

                AddUserPathEntry(nodeTargetDir);
                return null;
            }
            catch (Exception ex)
            {
                return "no se pudo instalar Node.js 22 portátil: " + ex.Message;
            }
            finally
            {
                try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
                try { if (Directory.Exists(extractTemp)) Directory.Delete(extractTemp, true); } catch { }
            }
        }

        private static void AddUserPathEntry(string dir)
        {
            try
            {
                string current = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? string.Empty;
                var parts = current.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var p in parts)
                {
                    if (string.Equals(p.Trim(), dir, StringComparison.OrdinalIgnoreCase)) return;
                }
                string updated = string.IsNullOrEmpty(current) ? dir : (current.TrimEnd(';') + ";" + dir);
                Environment.SetEnvironmentVariable("Path", updated, EnvironmentVariableTarget.User);
            }
            catch { }
        }

        private static string GetCombinedSystemPath(string localAppData)
        {
            string machinePath = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.Machine) ?? string.Empty;
            string userPath = Environment.GetEnvironmentVariable("Path", EnvironmentVariableTarget.User) ?? string.Empty;
            string portableNodeDir = Path.Combine(Path.Combine(localAppData, "Winmarchy"), "node");
            return portableNodeDir + ";" + userPath + ";" + machinePath;
        }

        private static string TryInstallWhatsAppWidget(string localAppData)
        {
            string nodeError = EnsureNode22Installed(localAppData);
            if (!string.IsNullOrEmpty(nodeError)) return nodeError;

            string tempZip = Path.Combine(Path.GetTempPath(), "Winmarchy-WhatsApp-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                using (var client = new WebClient())
                {
                    client.Headers.Add("User-Agent", "WinmarchySetup");
                    client.DownloadFile(WhatsAppWidgetZipUrl, tempZip);
                }

                string runtimeDir = Path.Combine(localAppData, "whatsapp-widget-win");
                string srcDir = Path.Combine(runtimeDir, "src");
                Directory.CreateDirectory(runtimeDir);

                if (Directory.Exists(srcDir))
                {
                    try { Directory.Delete(srcDir, true); } catch { }
                }
                Directory.CreateDirectory(srcDir);

                ZipFile.ExtractToDirectory(tempZip, srcDir);

                string installScript = Path.Combine(srcDir, "install.ps1");
                if (!File.Exists(installScript))
                {
                    foreach (var sub in Directory.GetDirectories(srcDir))
                    {
                        string candidate = Path.Combine(sub, "install.ps1");
                        if (File.Exists(candidate))
                        {
                            installScript = candidate;
                            break;
                        }
                    }
                }

                if (!File.Exists(installScript))
                {
                    return "no se encontró install.ps1 en el paquete descargado";
                }

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -File \"" + installScript + "\"",
                    WorkingDirectory = Path.GetDirectoryName(installScript),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                psi.EnvironmentVariables["Path"] = GetCombinedSystemPath(localAppData);

                using (var proc = Process.Start(psi))
                {
                    if (proc == null) return "no se pudo iniciar PowerShell";
                    string stderr = proc.StandardError.ReadToEnd();
                    proc.StandardOutput.ReadToEnd();
                    if (!proc.WaitForExit(180000))
                    {
                        try { proc.Kill(); } catch { }
                        return "tiempo de espera agotado al ejecutar install.ps1";
                    }

                    if (proc.ExitCode != 0)
                    {
                        if (!string.IsNullOrEmpty(stderr))
                        {
                            string firstLine = stderr.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0];
                            if (firstLine.Length > 120) firstLine = firstLine.Substring(0, 117) + "...";
                            return firstLine;
                        }
                        return "install.ps1 finalizó con código " + proc.ExitCode;
                    }
                }

                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
            finally
            {
                try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
            }
        }

        private static bool IsDesiredNerdFontFile(string fileName)
        {
            if (string.IsNullOrEmpty(fileName) || !fileName.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase))
                return false;

            bool isTargetFamily =
                fileName.StartsWith("FiraCodeNerdFont-", StringComparison.OrdinalIgnoreCase) ||
                fileName.StartsWith("FiraCodeNerdFontPropo-", StringComparison.OrdinalIgnoreCase);

            if (!isTargetFamily) return false;

            return fileName.EndsWith("-Regular.ttf", StringComparison.OrdinalIgnoreCase) ||
                   fileName.EndsWith("-Medium.ttf", StringComparison.OrdinalIgnoreCase) ||
                   fileName.EndsWith("-SemiBold.ttf", StringComparison.OrdinalIgnoreCase) ||
                   fileName.EndsWith("-Bold.ttf", StringComparison.OrdinalIgnoreCase);
        }

        private static void KillRunning(string name)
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
            Thread.Sleep(150);
        }

        private static void CleanupLegacyInstall(string localAppData)
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(LegacyUninstallRegPath, false);
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRegPath, true))
                {
                    if (key != null) key.DeleteValue("OmarchyBar", false);
                }
                string legacyPrograms = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "OmarchyBar");
                if (Directory.Exists(legacyPrograms)) Directory.Delete(legacyPrograms, true);
                string legacyDir = Path.Combine(localAppData, "OmarchyBar");
                if (Directory.Exists(legacyDir)) Directory.Delete(legacyDir, true);
            }
            catch { }
        }

        private static void ExtractResource(string resourceName, string destinationPath)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (Stream stream = asm.GetManifestResourceStream(resourceName))
            {
                if (stream == null)
                    throw new InvalidOperationException("No se encontró el recurso incrustado: " + resourceName);

                using (FileStream fs = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.CopyTo(fs);
                }
            }
        }

        private static void ConfigureInstalledApp(
            string appExePath, string themeId, bool allMonitors,
            bool hideTaskbar, bool activeBorder, bool musicModule, bool pomodoroModule, bool whatsappModule, bool syncTheme, bool compactExplorer, bool applyWallpaper)
        {
            var asm = Assembly.LoadFrom(appExePath);

            var cfgType = asm.GetType("Winmarchy.Models.BarConfig");
            var cfg = cfgType.GetMethod("Load", BindingFlags.Public | BindingFlags.Static).Invoke(null, null);

            cfgType.GetProperty("ConfigVersion").SetValue(cfg, 6, null);
            cfgType.GetProperty("Theme").SetValue(cfg, themeId, null);
            cfgType.GetProperty("ShowOnAllMonitors").SetValue(cfg, allMonitors, null);
            cfgType.GetProperty("HideWindowsTaskbar").SetValue(cfg, hideTaskbar, null);
            cfgType.GetProperty("ShowActiveWindowBorder").SetValue(cfg, activeBorder, null);
            cfgType.GetProperty("ShowMusicModule").SetValue(cfg, musicModule, null);
            cfgType.GetProperty("ShowPomodoroModule").SetValue(cfg, pomodoroModule, null);
            cfgType.GetProperty("ShowWhatsAppModule").SetValue(cfg, whatsappModule, null);
            cfgType.GetProperty("CompactExplorer").SetValue(cfg, compactExplorer, null);
            cfgType.GetProperty("CaptureTaskbarFlashes").SetValue(cfg, true, null);
            cfgType.GetProperty("ExpandForegroundApps").SetValue(cfg, false, null);
            cfgType.GetProperty("ExpandBackgroundApps").SetValue(cfg, false, null);
            cfgType.GetProperty("SyncSystemTheme").SetValue(cfg, syncTheme, null);
            cfgType.GetMethod("Save").Invoke(cfg, null);

            var paletteType = asm.GetType("Winmarchy.Models.ThemePalette");
            var palette = paletteType.GetMethod("GetById", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { themeId });

            var syncType = asm.GetType("Winmarchy.Services.ThemeSyncService");
            var sync = Activator.CreateInstance(syncType);

            if (syncTheme)
            {
                var syncAllMethod = syncType.GetMethod("SyncAll", new[] { paletteType, typeof(bool) });
                syncAllMethod.Invoke(sync, new object[] { palette, compactExplorer });
            }
            else if (compactExplorer)
            {
                syncType.GetMethod("ApplyExplorerCompactMode").Invoke(sync, new object[] { true });
            }
            if (applyWallpaper)
            {
                syncType.GetMethod("GenerateAndApplyWallpaper").Invoke(sync, new object[] { palette });
            }
        }

        private static void SetAutoStart(bool enabled, string appExePath)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(AutoStartRegPath, true))
                {
                    if (key == null) return;
                    if (enabled) key.SetValue("Winmarchy", "\"" + appExePath + "\"");
                    else key.DeleteValue("Winmarchy", false);
                }
            }
            catch { }
        }

        private static void RegisterUninstaller(string installDir, string appExePath, string uninstExePath)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(UninstallRegPath))
                {
                    if (key == null) return;
                    key.SetValue("DisplayName", "Winmarchy");
                    key.SetValue("DisplayVersion", AppVersion);
                    key.SetValue("Publisher", "Winmarchy");
                    key.SetValue("InstallLocation", installDir);
                    key.SetValue("DisplayIcon", appExePath);
                    key.SetValue("UninstallString", "\"" + uninstExePath + "\"");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    key.SetValue("EstimatedSize", 450, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        private static void CreateStartMenuShortcuts(string appExePath, string uninstExePath, string installDir)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    "Winmarchy");
                Directory.CreateDirectory(folder);

                CreateShortcut(Path.Combine(folder, "Winmarchy.lnk"), appExePath, installDir, "Entorno minimalista estilo Omarchy para Windows 11");
                CreateShortcut(Path.Combine(folder, "Desinstalar Winmarchy.lnk"), uninstExePath, installDir, "Desinstala Winmarchy y restaura Windows");
            }
            catch { }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
            Type scType = sc.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetPath });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workingDir });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { description });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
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
                Margin = new Thickness(0, 0, 0, 7),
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
