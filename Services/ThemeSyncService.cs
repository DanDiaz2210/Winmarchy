using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using Microsoft.Win32;
using Winmarchy.Models;

namespace Winmarchy.Services
{
    /// <summary>
    /// Synchronizes any Winmarchy theme palette across Windows 11:
    /// - Windows 11 Dark Mode, Accent Color & Hyprland-style thin active window borders (HKCU)
    /// - Windows Terminal (settings.json, non-destructive merge with automatic backup)
    /// - Alacritty (%APPDATA%\alacritty\alacritty.toml)
    /// - Oh-My-Posh minimalist Omarchy prompt (%APPDATA%\Winmarchy\winmarchy.omp.json)
    /// - Windhawk presets (File Explorer Styler + Notification Center Styler)
    /// - VS Code & Obsidian color snippets
    /// - Optional 4K minimalist Omarchy wallpaper generator
    /// 100% user-space, zero admin rights required, fully reversible via backup.
    /// </summary>
    public class ThemeSyncService
    {
        public static string BackupDir
        {
            get { return Path.Combine(BarConfig.ConfigDirectory, "backup"); }
        }

        public static string PresetsDir
        {
            get { return Path.Combine(BarConfig.ConfigDirectory, "presets"); }
        }

        public static string OhMyPoshPath
        {
            get { return Path.Combine(BarConfig.ConfigDirectory, "winmarchy.omp.json"); }
        }

        public static string WallpaperPath
        {
            get { return Path.Combine(BarConfig.ConfigDirectory, "winmarchy-wallpaper-4k.png"); }
        }

        public static string ShellProfilePath
        {
            get { return Path.Combine(BarConfig.ConfigDirectory, "winmarchy-profile.ps1"); }
        }

        public void SyncAll(ThemePalette theme)
        {
            SyncAll(theme, false);
        }

        public void SyncAll(ThemePalette theme, bool compactExplorer)
        {
            if (theme == null) return;
            EnsureOriginalBackup();

            ApplyWindowsAccentAndDarkMode(theme);
            ApplyExplorerCompactMode(compactExplorer);
            ThemePalette terminalTheme = theme.ResolveDarkPalette();
            WriteAlacrittyConfig(terminalTheme);
            SyncWindowsTerminal(terminalTheme);
            WriteOhMyPoshTheme(terminalTheme);
            WriteAndHookPowerShellProfile(terminalTheme);
            WritePresets(theme);
        }

        public void ApplyExplorerCompactMode(bool compact)
        {
            EnsureOriginalBackup();
            try
            {
                if (compact)
                {
                    WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", 1);
                    WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 0);
                }
                else
                {
                    WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", 0);
                    WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 1);
                }
                NativeMethods.BroadcastThemeChange();
                NativeMethods.RefreshExplorerWindows();
            }
            catch { }
        }

        public void GenerateAndApplyWallpaper(ThemePalette theme)
        {
            if (theme == null) return;
            EnsureOriginalBackup();

            try
            {
                Directory.CreateDirectory(BarConfig.ConfigDirectory);
                string path = WallpaperPath;

                using (var bmp = new Bitmap(3840, 2160, PixelFormat.Format32bppArgb))
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                    Color bg = ColorTranslator.FromHtml(theme.Background);
                    Color surface = ColorTranslator.FromHtml(theme.Surface);
                    Color border = ColorTranslator.FromHtml(theme.SurfaceHover);
                    Color accent = ColorTranslator.FromHtml(theme.Accent);
                    Color cyan = ColorTranslator.FromHtml(theme.Cyan);

                    // Matte base + subtle radial ambient vignette
                    using (var baseBrush = new SolidBrush(surface))
                    {
                        g.FillRectangle(baseBrush, 0, 0, 3840, 2160);
                    }

                    using (var gp = new GraphicsPath())
                    {
                        gp.AddEllipse(-600, -400, 5040, 2960);
                        using (var pgb = new PathGradientBrush(gp))
                        {
                            pgb.CenterColor = bg;
                            pgb.SurroundColors = new[] { surface };
                            g.FillRectangle(pgb, 0, 0, 3840, 2160);
                        }
                    }

                    // Subtle architectural dot grid (ultra-low opacity, matte minimalism)
                    using (var dotBrush = new SolidBrush(Color.FromArgb(26, border)))
                    {
                        for (int x = 96; x < 3840; x += 96)
                        {
                            for (int y = 96; y < 2160; y += 96)
                            {
                                g.FillEllipse(dotBrush, x - 1, y - 1, 3, 3);
                            }
                        }
                    }

                    // Minimalist geometric Omarchy emblem centered cleanly
                    int cx = 1920;
                    int cy = 1080;

                    using (var glowPath = new GraphicsPath())
                    {
                        glowPath.AddEllipse(cx - 420, cy - 420, 840, 840);
                        using (var glow = new PathGradientBrush(glowPath))
                        {
                            glow.CenterColor = Color.FromArgb(24, accent);
                            glow.SurroundColors = new[] { Color.FromArgb(0, accent) };
                            g.FillEllipse(glow, cx - 420, cy - 420, 840, 840);
                        }
                    }

                    // Outer crisp ring
                    using (var ringPen = new Pen(Color.FromArgb(95, border), 3f))
                    {
                        g.DrawEllipse(ringPen, cx - 150, cy - 150, 300, 300);
                    }

                    // Minimalist A / chevron monogram (Omarchy / Arch inspired)
                    using (var accentPen = new Pen(Color.FromArgb(210, accent), 6f))
                    {
                        accentPen.StartCap = LineCap.Flat;
                        accentPen.EndCap = LineCap.Flat;
                        accentPen.LineJoin = LineJoin.Miter;
                        var pts = new[]
                        {
                            new PointF(cx - 68, cy + 56),
                            new PointF(cx, cy - 72),
                            new PointF(cx + 68, cy + 56)
                        };
                        g.DrawLines(accentPen, pts);
                    }

                    // Subtle horizontal accent bar underneath
                    using (var barPen = new Pen(Color.FromArgb(150, cyan), 3f))
                    {
                        g.DrawLine(barPen, cx - 32, cy + 20, cx + 32, cy + 20);
                    }

                    bmp.Save(path, ImageFormat.Png);
                }

                NativeMethods.SystemParametersInfo(
                    NativeMethods.SPI_SETDESKWALLPAPER,
                    0,
                    path,
                    NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDWININICHANGE);
            }
            catch { }
        }

        public void EnsureOriginalBackup()
        {
            try
            {
                Directory.CreateDirectory(BackupDir);
                string regBackup = Path.Combine(BackupDir, "windows-theme-backup.json");
                if (!File.Exists(regBackup))
                {
                    var state = new Dictionary<string, object>();
                    state["AppsUseLightTheme"] = ReadRegInt(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0);
                    state["SystemUsesLightTheme"] = ReadRegInt(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0);
                    state["ColorPrevalence"] = ReadRegInt(@"Software\Microsoft\Windows\DWM", "ColorPrevalence", 0);
                    state["AccentColor"] = ReadRegInt(@"Software\Microsoft\Windows\DWM", "AccentColor", 0);
                    state["AccentColorInactive"] = ReadRegInt(@"Software\Microsoft\Windows\DWM", "AccentColorInactive", -1);
                    state["ColorizationColor"] = ReadRegInt(@"Software\Microsoft\Windows\DWM", "ColorizationColor", 0);
                    state["WallPaper"] = ReadRegString(@"Control Panel\Desktop", "WallPaper", string.Empty);
                    state["Explorer_UseCompactMode"] = ReadRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", 0);
                    state["Explorer_HideFileExt"] = ReadRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 1);

                    var ser = new JavaScriptSerializer();
                    File.WriteAllText(regBackup, ser.Serialize(state), Encoding.UTF8);
                }

                string wtPath = FindWindowsTerminalSettingsPath();
                string wtBackup = Path.Combine(BackupDir, "wt-settings.backup.json");
                if (!string.IsNullOrEmpty(wtPath) && File.Exists(wtPath) && !File.Exists(wtBackup))
                {
                    File.Copy(wtPath, wtBackup, false);
                }
            }
            catch { }
        }

        public bool RestoreOriginalTheme()
        {
            bool restoredAny = false;
            try
            {
                string regBackup = Path.Combine(BackupDir, "windows-theme-backup.json");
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
                        if (state.ContainsKey("AccentColorInactive"))
                        {
                            int inactiveVal = Convert.ToInt32(state["AccentColorInactive"]);
                            if (inactiveVal == -1) DeleteRegValue(@"Software\Microsoft\Windows\DWM", "AccentColorInactive");
                            else WriteRegInt(@"Software\Microsoft\Windows\DWM", "AccentColorInactive", inactiveVal);
                        }
                        if (state.ContainsKey("ColorizationColor") && Convert.ToInt32(state["ColorizationColor"]) != 0)
                            WriteRegInt(@"Software\Microsoft\Windows\DWM", "ColorizationColor", Convert.ToInt32(state["ColorizationColor"]));

                        if (state.ContainsKey("WallPaper"))
                        {
                            string wp = state["WallPaper"] as string;
                            if (!string.IsNullOrEmpty(wp) && File.Exists(wp))
                            {
                                NativeMethods.SystemParametersInfo(
                                    NativeMethods.SPI_SETDESKWALLPAPER, 0, wp,
                                    NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDWININICHANGE);
                            }
                        }

                        int origCompact = state.ContainsKey("Explorer_UseCompactMode") ? Convert.ToInt32(state["Explorer_UseCompactMode"]) : 0;
                        int origHideExt = state.ContainsKey("Explorer_HideFileExt") ? Convert.ToInt32(state["Explorer_HideFileExt"]) : 1;
                        WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "UseCompactMode", origCompact);
                        WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", origHideExt);

                        NativeMethods.BroadcastThemeChange();
                        restoredAny = true;
                    }
                }

                string wtPath = FindWindowsTerminalSettingsPath();
                string wtBackup = Path.Combine(BackupDir, "wt-settings.backup.json");
                if (!string.IsNullOrEmpty(wtPath) && File.Exists(wtBackup))
                {
                    File.Copy(wtBackup, wtPath, true);
                    restoredAny = true;
                }

                UnhookPowerShellProfiles();
            }
            catch { }

            return restoredAny;
        }

        public void OpenPresetsFolder(ThemePalette theme)
        {
            WritePresets(theme);
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = PresetsDir,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private void ApplyWindowsAccentAndDarkMode(ThemePalette theme)
        {
            try
            {
                Color accent = ColorTranslator.FromHtml(theme.Accent);
                int abgrAccent = unchecked((int)(0xFF000000u | ((uint)accent.B << 16) | ((uint)accent.G << 8) | accent.R));
                int lightVal = theme.IsLight ? 1 : 0;

                WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", lightVal);
                WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", lightVal);
                WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 1);

                // Keep ColorPrevalence = 0 so Windows NEVER tints titlebar headers (mRemoteNG, etc.)
                // or frameless browser margins (Zen). Only Winmarchy's ActiveBorderService draws the
                // active 2px border in the active theme's accent color!
                WriteRegInt(@"Software\Microsoft\Windows\DWM", "ColorPrevalence", 0);
                DeleteRegValue(@"Software\Microsoft\Windows\DWM", "AccentColorInactive");
                WriteRegInt(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "AccentColorMenu", abgrAccent);

                NativeMethods.BroadcastThemeChange();
            }
            catch { }
        }

        public void WriteAlacrittyConfig(ThemePalette theme)
        {
            if (theme == null) return;
            theme = theme.ResolveDarkPalette();
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "alacritty");
                Directory.CreateDirectory(dir);
                string tomlPath = Path.Combine(dir, "alacritty.toml");

                string shell = FindPreferredShell();
                string shellEscaped = shell.Replace("\\", "\\\\");

                var sb = new StringBuilder();
                sb.AppendLine("# Winmarchy Auto-Synced Alacritty Config (" + theme.Name + ")");
                sb.AppendLine("# Generado automáticamente por Winmarchy");
                sb.AppendLine();
                sb.AppendLine("[terminal.shell]");
                sb.AppendLine("program = \"" + shellEscaped + "\"");
                sb.AppendLine("args = [\"-NoLogo\"]");
                sb.AppendLine();
                sb.AppendLine("[window]");
                sb.AppendLine("padding = { x = 14, y = 12 }");
                sb.AppendLine("decorations = \"Full\"");
                sb.AppendLine("opacity = 0.97");
                sb.AppendLine("dynamic_title = true");
                sb.AppendLine("decorations_theme_variant = \"" + (theme.IsLight ? "Light" : "Dark") + "\"");
                sb.AppendLine();
                sb.AppendLine("[scrolling]");
                sb.AppendLine("history = 10000");
                sb.AppendLine("multiplier = 3");
                sb.AppendLine();
                sb.AppendLine("[font]");
                sb.AppendLine("size = 10.5");
                sb.AppendLine("normal = { family = \"FiraCode Nerd Font\", style = \"Regular\" }");
                sb.AppendLine("bold = { family = \"FiraCode Nerd Font\", style = \"Bold\" }");
                sb.AppendLine("italic = { family = \"FiraCode Nerd Font\", style = \"Italic\" }");
                sb.AppendLine();
                sb.AppendLine("[cursor]");
                sb.AppendLine("style = { shape = \"Beam\", blinking = \"On\" }");
                sb.AppendLine();
                sb.AppendLine("[colors.primary]");
                sb.AppendLine("background = \"" + theme.Background + "\"");
                sb.AppendLine("foreground = \"" + theme.Foreground + "\"");
                sb.AppendLine();
                sb.AppendLine("[colors.cursor]");
                sb.AppendLine("text = \"" + theme.Background + "\"");
                sb.AppendLine("cursor = \"" + theme.Accent + "\"");
                sb.AppendLine();
                sb.AppendLine("[colors.selection]");
                sb.AppendLine("text = \"" + theme.Foreground + "\"");
                sb.AppendLine("background = \"" + theme.SurfaceHover + "\"");
                sb.AppendLine();
                sb.AppendLine("[colors.normal]");
                sb.AppendLine("black = \"" + (theme.IsLight ? theme.Foreground : theme.Surface) + "\"");
                sb.AppendLine("red = \"" + theme.Red + "\"");
                sb.AppendLine("green = \"" + theme.Green + "\"");
                sb.AppendLine("yellow = \"" + theme.Yellow + "\"");
                sb.AppendLine("blue = \"" + theme.Accent + "\"");
                sb.AppendLine("magenta = \"" + theme.Purple + "\"");
                sb.AppendLine("cyan = \"" + theme.Cyan + "\"");
                sb.AppendLine("white = \"" + (theme.IsLight ? theme.Surface : theme.Foreground) + "\"");
                sb.AppendLine();
                sb.AppendLine("[colors.bright]");
                sb.AppendLine("black = \"" + theme.Muted + "\"");
                sb.AppendLine("red = \"" + theme.Red + "\"");
                sb.AppendLine("green = \"" + theme.Green + "\"");
                sb.AppendLine("yellow = \"" + theme.Yellow + "\"");
                sb.AppendLine("blue = \"" + theme.Accent + "\"");
                sb.AppendLine("magenta = \"" + theme.Purple + "\"");
                sb.AppendLine("cyan = \"" + theme.Cyan + "\"");
                sb.AppendLine("white = \"" + (theme.IsLight ? theme.Background : "#ffffff") + "\"");

                File.WriteAllText(tomlPath, sb.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        public bool SyncWindowsTerminal(ThemePalette theme)
        {
            if (theme == null) return false;
            theme = theme.ResolveDarkPalette();
            try
            {
                string settingsPath = FindWindowsTerminalSettingsPath();
                if (string.IsNullOrEmpty(settingsPath) || !File.Exists(settingsPath)) return false;

                string raw = File.ReadAllText(settingsPath, Encoding.UTF8);
                var ser = new JavaScriptSerializer { MaxJsonLength = 10 * 1024 * 1024 };
                var root = ser.Deserialize<Dictionary<string, object>>(raw);
                if (root == null) return false;

                string schemeName = "Winmarchy - " + theme.Name;

                // Ensure schemes array contains our Omarchy scheme
                var schemesObj = root.ContainsKey("schemes") ? root["schemes"] as System.Collections.ArrayList : null;
                var schemesList = new List<object>();
                if (schemesObj != null)
                {
                    foreach (var s in schemesObj)
                    {
                        var dict = s as Dictionary<string, object>;
                        if (dict != null && dict.ContainsKey("name") &&
                            string.Equals(dict["name"] as string, schemeName, StringComparison.OrdinalIgnoreCase))
                        {
                            continue; // Replace with fresh definition
                        }
                        schemesList.Add(s);
                    }
                }

                var newScheme = new Dictionary<string, object>
                {
                    { "name", schemeName },
                    { "background", theme.Background },
                    { "foreground", theme.Foreground },
                    { "cursorColor", theme.Accent },
                    { "selectionBackground", theme.SurfaceHover },
                    { "black", theme.IsLight ? theme.Foreground : theme.Surface },
                    { "red", theme.Red },
                    { "green", theme.Green },
                    { "yellow", theme.Yellow },
                    { "blue", theme.Accent },
                    { "purple", theme.Purple },
                    { "cyan", theme.Cyan },
                    { "white", theme.IsLight ? theme.Surface : theme.Foreground },
                    { "brightBlack", theme.Muted },
                    { "brightRed", theme.Red },
                    { "brightGreen", theme.Green },
                    { "brightYellow", theme.Yellow },
                    { "brightBlue", theme.Accent },
                    { "brightPurple", theme.Purple },
                    { "brightCyan", theme.Cyan },
                    { "brightWhite", theme.IsLight ? theme.Background : "#ffffff" }
                };
                schemesList.Add(newScheme);
                root["schemes"] = schemesList;

                // Minimal Omarchy window styling
                root["theme"] = theme.IsLight ? "light" : "dark";
                root["alwaysShowTabs"] = false;
                root["showTabsInTitlebar"] = true;
                root["tabWidthMode"] = "compact";

                // Apply to profiles.defaults cleanly without breaking existing profiles
                var profiles = root.ContainsKey("profiles") ? root["profiles"] as Dictionary<string, object> : null;
                if (profiles == null)
                {
                    profiles = new Dictionary<string, object>();
                    root["profiles"] = profiles;
                }

                var defaults = profiles.ContainsKey("defaults") ? profiles["defaults"] as Dictionary<string, object> : null;
                if (defaults == null)
                {
                    defaults = new Dictionary<string, object>();
                    profiles["defaults"] = defaults;
                }

                defaults["colorScheme"] = schemeName;
                defaults["padding"] = "14, 12, 14, 12";
                defaults["opacity"] = 97;
                defaults["useAcrylic"] = false;
                defaults["cursorShape"] = "bar";
                defaults["scrollbarState"] = "hidden";
                defaults["font"] = new Dictionary<string, object>
                {
                    { "face", "FiraCode Nerd Font" },
                    { "size", 10.5 }
                };

                string updatedJson = PrettyJson(ser.Serialize(root));
                File.WriteAllText(settingsPath, updatedJson, new UTF8Encoding(false));
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void WriteOhMyPoshTheme(ThemePalette theme)
        {
            if (theme == null) return;
            theme = theme.ResolveDarkPalette();
            try
            {
                Directory.CreateDirectory(BarConfig.ConfigDirectory);
                string json = "{\n" +
                    "  \"$schema\": \"https://raw.githubusercontent.com/JanDeDobbeleer/oh-my-posh/main/themes/schema.json\",\n" +
                    "  \"version\": 2,\n" +
                    "  \"final_space\": true,\n" +
                    "  \"blocks\": [\n" +
                    "    {\n" +
                    "      \"type\": \"prompt\",\n" +
                    "      \"alignment\": \"left\",\n" +
                    "      \"segments\": [\n" +
                    "        {\n" +
                    "          \"type\": \"path\",\n" +
                    "          \"style\": \"plain\",\n" +
                    "          \"foreground\": \"" + theme.Accent + "\",\n" +
                    "          \"properties\": { \"style\": \"agnoster_short\", \"max_depth\": 3 },\n" +
                    "          \"template\": \"{{ .Path }} \"\n" +
                    "        },\n" +
                    "        {\n" +
                    "          \"type\": \"git\",\n" +
                    "          \"style\": \"plain\",\n" +
                    "          \"foreground\": \"" + theme.Purple + "\",\n" +
                    "          \"properties\": { \"fetch_status\": true },\n" +
                    "          \"template\": \"󰘬 {{ .HEAD }}{{ if .Working.Changed }} *{{ end }}{{ if .Staging.Changed }} +{{ end }} \"\n" +
                    "        },\n" +
                    "        {\n" +
                    "          \"type\": \"text\",\n" +
                    "          \"style\": \"plain\",\n" +
                    "          \"foreground\": \"" + theme.Green + "\",\n" +
                    "          \"foreground_templates\": [\"{{ if gt .Code 0 }}" + theme.Red + "{{ end }}\"],\n" +
                    "          \"template\": \"❯\"\n" +
                    "        }\n" +
                    "      ]\n" +
                    "    }\n" +
                    "  ]\n" +
                    "}\n";

                File.WriteAllText(OhMyPoshPath, json, new UTF8Encoding(false));
            }
            catch { }
        }

        public void WriteAndHookPowerShellProfile(ThemePalette theme)
        {
            if (theme == null) return;
            theme = theme.ResolveDarkPalette();
            try
            {
                Directory.CreateDirectory(BarConfig.ConfigDirectory);
                string profileScript =
                    "# Auto-generated by Winmarchy (" + theme.Name + ")\r\n" +
                    "$esc = [char]27\r\n" +
                    "$ompConfig = Join-Path $env:APPDATA 'Winmarchy\\winmarchy.omp.json'\r\n" +
                    "$ompCmd = Get-Command oh-my-posh -ErrorAction SilentlyContinue\r\n" +
                    "if ($ompCmd -and (Test-Path $ompConfig)) {\r\n" +
                    "    try { oh-my-posh init pwsh --config $ompConfig | Invoke-Expression } catch { }\r\n" +
                    "}\r\n" +
                    "if (Get-Module -ListAvailable -Name PSReadLine) {\r\n" +
                    "    try {\r\n" +
                    "        Set-PSReadLineOption -Colors @{\r\n" +
                    "            Command = '" + theme.Accent + "'; Parameter = '" + theme.Foreground + "'; Operator = '" + theme.Cyan + "';\r\n" +
                    "            Variable = '" + theme.Yellow + "'; String = '" + theme.Green + "'; Number = '" + theme.Yellow + "';\r\n" +
                    "            Type = '" + theme.Yellow + "'; Comment = '" + theme.Muted + "'; Keyword = '" + theme.Purple + "';\r\n" +
                    "            Error = '" + theme.Red + "'; InlinePrediction = '" + theme.Muted + "'; Selection = '" + theme.SurfaceHover + "'\r\n" +
                    "        }\r\n" +
                    "        Set-PSReadLineOption -PredictionSource History -ErrorAction SilentlyContinue\r\n" +
                    "        Set-PSReadLineOption -PredictionViewStyle InlineView -ErrorAction SilentlyContinue\r\n" +
                    "    } catch { }\r\n" +
                    "}\r\n" +
                    "function global:ll { Get-ChildItem -Force @args }\r\n" +
                    "function global:.. { Set-Location .. }\r\n" +
                    "function global:... { Set-Location ..\\.. }\r\n" +
                    "function global:which($cmd) { (Get-Command $cmd -ErrorAction SilentlyContinue).Source }\r\n" +
                    "function global:winmarchy-fetch {\r\n" +
                    "    $os = Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue\r\n" +
                    "    $cpu = (Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1).Name\r\n" +
                    "    $memT = if ($os) { [math]::Round($os.TotalVisibleMemorySize / 1MB, 1) } else { 0 }\r\n" +
                    "    $memU = if ($os) { [math]::Round($memT - ($os.FreePhysicalMemory / 1MB), 1) } else { 0 }\r\n" +
                    "    Write-Host ''\r\n" +
                    "    Write-Host ('  ' + $env:USERNAME + '@' + $env:COMPUTERNAME) -ForegroundColor Cyan\r\n" +
                    "    Write-Host '  ------------------------' -ForegroundColor DarkGray\r\n" +
                    "    Write-Host ('  OS     : Windows 11 (' + $os.Version + ')') -ForegroundColor Gray\r\n" +
                    "    Write-Host ('  Shell  : PowerShell ' + $PSVersionTable.PSVersion) -ForegroundColor Gray\r\n" +
                    "    Write-Host ('  Theme  : " + theme.Name + " (Winmarchy)') -ForegroundColor Green\r\n" +
                    "    Write-Host ('  RAM    : ' + $memU + ' / ' + $memT + ' GB') -ForegroundColor Gray\r\n" +
                    "    if ($cpu) { Write-Host ('  CPU    : ' + $cpu.Trim()) -ForegroundColor Gray }\r\n" +
                    "    Write-Host ''\r\n" +
                    "}\r\n" +
                    "Set-Alias -Name wfetch -Value winmarchy-fetch -Scope Global -ErrorAction SilentlyContinue\r\n" +
                    "Set-Alias -Name omarchy-fetch -Value winmarchy-fetch -Scope Global -ErrorAction SilentlyContinue\r\n" +
                    "Set-Alias -Name ofetch -Value winmarchy-fetch -Scope Global -ErrorAction SilentlyContinue\r\n";

                File.WriteAllText(ShellProfilePath, profileScript, new UTF8Encoding(false));

                string markerStart = "# >>> OMARCHY-THEME-START >>>";
                string markerEnd = "# <<< OMARCHY-THEME-END <<<";
                string snippet = markerStart + "\r\nif (Test-Path \"" + ShellProfilePath + "\") { . \"" + ShellProfilePath + "\" }\r\n" + markerEnd;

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
                        string dir = Path.GetDirectoryName(target);
                        if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                        string content = File.Exists(target) ? File.ReadAllText(target, Encoding.UTF8) : string.Empty;

                        int sIdx = content.IndexOf(markerStart, StringComparison.Ordinal);
                        int eIdx = content.IndexOf(markerEnd, StringComparison.Ordinal);
                        if (sIdx >= 0 && eIdx > sIdx)
                        {
                            content = content.Substring(0, sIdx) + snippet + content.Substring(eIdx + markerEnd.Length);
                        }
                        else
                        {
                            content = content.TrimEnd() + "\r\n\r\n" + snippet + "\r\n";
                        }

                        File.WriteAllText(target, content, Encoding.UTF8);
                    }
                    catch { }
                }
            }
            catch { }
        }

        private void UnhookPowerShellProfiles()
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

        public void WritePresets(ThemePalette theme)
        {
            try
            {
                Directory.CreateDirectory(PresetsDir);

                // 1. Windhawk: Windows 11 File Explorer Styler preset
                string explorerWindhawk = "{\n" +
                    "  \"theme\": \"\",\n" +
                    "  \"controlStyles[0].target\": \"Grid#RootGrid\",\n" +
                    "  \"controlStyles[0].styles[0]\": \"Background=" + theme.Background + "\",\n" +
                    "  \"controlStyles[1].target\": \"Border#NavigationPaneBorder\",\n" +
                    "  \"controlStyles[1].styles[0]\": \"Background=" + theme.Surface + "\",\n" +
                    "  \"controlStyles[2].target\": \"Grid#CommandBarGrid\",\n" +
                    "  \"controlStyles[2].styles[0]\": \"Background=" + theme.Background + "\",\n" +
                    "  \"controlStyles[3].target\": \"Grid#TabContainerGrid\",\n" +
                    "  \"controlStyles[3].styles[0]\": \"Background=" + theme.Surface + "\",\n" +
                    "  \"controlStyles[4].target\": \"Border#StatusBarBorder\",\n" +
                    "  \"controlStyles[4].styles[0]\": \"Background=" + theme.Surface + "\",\n" +
                    "  \"controlStyles[5].target\": \"TextBlock\",\n" +
                    "  \"controlStyles[5].styles[0]\": \"Foreground=" + theme.Foreground + "\",\n" +
                    "  \"styleConstants[0]\": \"Accent=" + theme.Accent + "\"\n" +
                    "}\n";
                File.WriteAllText(Path.Combine(PresetsDir, "windhawk-file-explorer-styler.json"), explorerWindhawk, new UTF8Encoding(false));

                // 2. Windhawk: Windows 11 Notification Center Styler preset
                string notifWindhawk = "{\n" +
                    "  \"theme\": \"\",\n" +
                    "  \"controlStyles[0].target\": \"Grid#NotificationCenterGrid\",\n" +
                    "  \"controlStyles[0].styles[0]\": \"Background=" + theme.Surface + "\",\n" +
                    "  \"controlStyles[0].styles[1]\": \"BorderBrush=" + theme.Border + "\",\n" +
                    "  \"controlStyles[0].styles[2]\": \"CornerRadius=0\",\n" +
                    "  \"controlStyles[1].target\": \"Grid#CalendarCenterGrid\",\n" +
                    "  \"controlStyles[1].styles[0]\": \"Background=" + theme.Surface + "\",\n" +
                    "  \"controlStyles[1].styles[1]\": \"CornerRadius=0\",\n" +
                    "  \"controlStyles[2].target\": \"Grid#ToastCenterGrid\",\n" +
                    "  \"controlStyles[2].styles[0]\": \"Background=" + theme.Background + "\",\n" +
                    "  \"controlStyles[2].styles[1]\": \"BorderBrush=" + theme.Accent + "\",\n" +
                    "  \"controlStyles[2].styles[2]\": \"CornerRadius=0\"\n" +
                    "}\n";
                File.WriteAllText(Path.Combine(PresetsDir, "windhawk-notification-styler.json"), notifWindhawk, new UTF8Encoding(false));

                // 3. Obsidian CSS Snippet
                string obsidianCss = "/* Winmarchy Synced Obsidian Snippet (" + theme.Name + ") */\n" +
                    (theme.IsLight ? ".theme-light {\n" : ".theme-dark {\n") +
                    "  --background-primary: " + theme.Background + ";\n" +
                    "  --background-primary-alt: " + theme.Surface + ";\n" +
                    "  --background-secondary: " + theme.Surface + ";\n" +
                    "  --background-secondary-alt: " + theme.Border + ";\n" +
                    "  --background-modifier-hover: " + theme.SurfaceHover + ";\n" +
                    "  --background-modifier-border: " + theme.SurfaceHover + ";\n" +
                    "  --text-normal: " + theme.Foreground + ";\n" +
                    "  --text-muted: " + theme.Muted + ";\n" +
                    "  --text-accent: " + theme.Accent + ";\n" +
                    "  --interactive-accent: " + theme.Accent + ";\n" +
                    "}\n";
                File.WriteAllText(Path.Combine(PresetsDir, "obsidian-omarchy.css"), obsidianCss, new UTF8Encoding(false));

                // 4. VS Code workbench color customizations
                string vscodeJson = "{\n" +
                    "  \"workbench.colorCustomizations\": {\n" +
                    "    \"titleBar.activeBackground\": \"" + theme.Surface + "\",\n" +
                    "    \"titleBar.inactiveBackground\": \"" + theme.Surface + "\",\n" +
                    "    \"titleBar.activeForeground\": \"" + theme.Foreground + "\",\n" +
                    "    \"activityBar.background\": \"" + theme.Surface + "\",\n" +
                    "    \"sideBar.background\": \"" + theme.Surface + "\",\n" +
                    "    \"editor.background\": \"" + theme.Background + "\",\n" +
                    "    \"editorGroupHeader.tabsBackground\": \"" + theme.Surface + "\",\n" +
                    "    \"tab.activeBackground\": \"" + theme.Background + "\",\n" +
                    "    \"tab.activeBorderTop\": \"" + theme.Accent + "\",\n" +
                    "    \"statusBar.background\": \"" + theme.Surface + "\",\n" +
                    "    \"statusBar.foreground\": \"" + theme.Foreground + "\",\n" +
                    "    \"panel.background\": \"" + theme.Background + "\",\n" +
                    "    \"terminal.background\": \"" + theme.Background + "\",\n" +
                    "    \"focusBorder\": \"" + theme.Accent + "\"\n" +
                    "  }\n" +
                    "}\n";
                File.WriteAllText(Path.Combine(PresetsDir, "vscode-omarchy-colors.json"), vscodeJson, new UTF8Encoding(false));
            }
            catch { }
        }

        public static string FindWindowsTerminalSettingsPath()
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

        private string FindPreferredShell()
        {
            string pwsh = @"C:\Program Files\PowerShell\7\pwsh.exe";
            if (File.Exists(pwsh)) return pwsh;
            return "powershell.exe";
        }

        private int ReadRegInt(string subKey, string valueName, int fallback)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(subKey, false))
                {
                    if (key != null)
                    {
                        object v = key.GetValue(valueName);
                        if (v != null) return Convert.ToInt32(v);
                    }
                }
            }
            catch { }
            return fallback;
        }

        private string ReadRegString(string subKey, string valueName, string fallback)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(subKey, false))
                {
                    if (key != null)
                    {
                        string v = key.GetValue(valueName) as string;
                        if (v != null) return v;
                    }
                }
            }
            catch { }
            return fallback;
        }

        private void WriteRegInt(string subKey, string valueName, int value)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(subKey))
            {
                if (key != null) key.SetValue(valueName, value, RegistryValueKind.DWord);
            }
        }

        private void DeleteRegValue(string subKey, string valueName)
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

        private static string PrettyJson(string json)
        {
            var sb = new StringBuilder(json.Length + 512);
            bool inQuotes = false;
            int indent = 0;
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || json[i - 1] != '\\'))
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                }
                else if (!inQuotes)
                {
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        indent++;
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == '}' || ch == ']')
                    {
                        sb.AppendLine();
                        indent = Math.Max(0, indent - 1);
                        sb.Append(new string(' ', indent * 2));
                        sb.Append(ch);
                    }
                    else if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == ':')
                    {
                        sb.Append(": ");
                    }
                    else if (!char.IsWhiteSpace(ch))
                    {
                        sb.Append(ch);
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }
}
