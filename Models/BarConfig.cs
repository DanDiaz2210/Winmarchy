using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace Winmarchy.Models
{
    [DataContract]
    public class BarConfig
    {
        [DataMember]
        public int ConfigVersion { get; set; }

        [DataMember]
        public string Theme { get; set; }

        [DataMember]
        public int Height { get; set; }

        [DataMember]
        public string Position { get; set; }

        [DataMember]
        public bool ReserveScreenSpace { get; set; }

        [DataMember]
        public bool ShowOnAllMonitors { get; set; }

        [DataMember]
        public bool ShowClockSeconds { get; set; }

        [DataMember]
        public bool Use24HourClock { get; set; }

        [DataMember]
        public bool ShowCpuPercent { get; set; }

        [DataMember]
        public bool ShowBatteryPercent { get; set; }

        [DataMember]
        public bool ShowVolumePercent { get; set; }

        [DataMember]
        public bool ShowBluetoothBatteryPercent { get; set; }

        [DataMember]
        public bool ShowMusicModule { get; set; }

        [DataMember]
        public bool ShowPomodoroModule { get; set; }

        [DataMember]
        public bool ShowWhatsAppModule { get; set; }

        [DataMember]
        public int PomodoroFocusMinutes { get; set; }

        [DataMember]
        public int PomodoroBreakMinutes { get; set; }

        [DataMember]
        public bool PomodoroAutoStart { get; set; }

        [DataMember]
        public bool ExpandBackgroundApps { get; set; }

        [DataMember]
        public bool ExpandForegroundApps { get; set; }

        [DataMember]
        public bool CaptureTaskbarFlashes { get; set; }

        [DataMember]
        public bool HideWindowsTaskbar { get; set; }

        [DataMember]
        public bool SyncSystemTheme { get; set; }

        [DataMember]
        public bool ShowActiveWindowBorder { get; set; }

        [DataMember]
        public bool CompactExplorer { get; set; }

        [DataMember]
        public int MaxInlineApps { get; set; }

        [DataMember]
        public double Opacity { get; set; }

        public BarConfig()
        {
            ApplyDefaults();
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context)
        {
            // DataContractJsonSerializer skips constructors; initialize defaults before JSON populates fields
            ApplyDefaults();
        }

        private void ApplyDefaults()
        {
            ConfigVersion = 0;
            Theme = "one-dark-pro";
            Height = 26;
            Position = "top";
            ReserveScreenSpace = true;
            ShowOnAllMonitors = false;
            ShowClockSeconds = false;
            Use24HourClock = true;
            ShowCpuPercent = false;
            ShowBatteryPercent = true;
            ShowVolumePercent = false;
            ShowBluetoothBatteryPercent = true;
            ShowMusicModule = true;
            ShowPomodoroModule = true;
            ShowWhatsAppModule = IsWhatsAppWidgetInstalled();
            PomodoroFocusMinutes = 25;
            PomodoroBreakMinutes = 5;
            PomodoroAutoStart = true;
            ExpandBackgroundApps = false;
            ExpandForegroundApps = false;
            CaptureTaskbarFlashes = true;
            HideWindowsTaskbar = true;
            SyncSystemTheme = false;
            ShowActiveWindowBorder = true;
            CompactExplorer = false;
            MaxInlineApps = 6;
            Opacity = 1.0;
        }

        private static bool IsWhatsAppWidgetInstalled()
        {
            try
            {
                string exe = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "whatsapp-widget-win",
                    "WhatsAppTray.exe");
                return File.Exists(exe);
            }
            catch
            {
                return false;
            }
        }

        public static string ConfigDirectory
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Winmarchy"); }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(ConfigDirectory, "config.json"); }
        }

        private static void MigrateLegacyConfigIfNeeded()
        {
            try
            {
                string legacyDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OmarchyBar");
                if (!Directory.Exists(ConfigDirectory) && Directory.Exists(legacyDir))
                {
                    Directory.CreateDirectory(ConfigDirectory);
                    string legacyCfg = Path.Combine(legacyDir, "config.json");
                    if (File.Exists(legacyCfg) && !File.Exists(ConfigPath))
                    {
                        File.Copy(legacyCfg, ConfigPath, false);
                    }
                    string legacyBak = Path.Combine(legacyDir, "backup");
                    string newBak = Path.Combine(ConfigDirectory, "backup");
                    if (Directory.Exists(legacyBak) && !Directory.Exists(newBak))
                    {
                        Directory.CreateDirectory(newBak);
                        foreach (var f in Directory.GetFiles(legacyBak))
                        {
                            File.Copy(f, Path.Combine(newBak, Path.GetFileName(f)), false);
                        }
                    }
                }
            }
            catch { }
        }

        public static BarConfig Load()
        {
            MigrateLegacyConfigIfNeeded();
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    {
                        var ser = new DataContractJsonSerializer(typeof(BarConfig));
                        var cfg = ser.ReadObject(ms) as BarConfig;
                        if (cfg != null)
                        {
                            if (cfg.Height < 20 || cfg.Height > 48) cfg.Height = 26;
                            if (!string.Equals(cfg.Position, "bottom", StringComparison.OrdinalIgnoreCase)) cfg.Position = "top";
                            if (cfg.MaxInlineApps < 1 || cfg.MaxInlineApps > 15) cfg.MaxInlineApps = 6;
                            if (cfg.Opacity < 0.5 || cfg.Opacity > 1.0) cfg.Opacity = 1.0;

                            if (cfg.PomodoroFocusMinutes < 1 || cfg.PomodoroFocusMinutes > 180) cfg.PomodoroFocusMinutes = 25;
                            if (cfg.PomodoroBreakMinutes < 1 || cfg.PomodoroBreakMinutes > 60) cfg.PomodoroBreakMinutes = 5;

                            // Migrate older config files cleanly
                            if (cfg.ConfigVersion < 6)
                            {
                                if (cfg.ConfigVersion < 2)
                                {
                                    cfg.ExpandForegroundApps = false;
                                    cfg.ExpandBackgroundApps = false;
                                    cfg.CaptureTaskbarFlashes = true;
                                    cfg.HideWindowsTaskbar = true;
                                }
                                if (cfg.ConfigVersion < 3)
                                {
                                    cfg.ShowActiveWindowBorder = true;
                                }
                                if (cfg.ConfigVersion < 4)
                                {
                                    cfg.ShowMusicModule = true;
                                }
                                if (cfg.ConfigVersion < 5)
                                {
                                    cfg.ShowPomodoroModule = true;
                                }
                                cfg.ShowWhatsAppModule = IsWhatsAppWidgetInstalled();
                                cfg.ConfigVersion = 6;
                                cfg.Save();
                            }

                            return cfg;
                        }
                    }
                }
            }
            catch
            {
                // Fall back to defaults on corrupted config
            }

            var defaults = new BarConfig { ConfigVersion = 6 };
            defaults.Save();
            return defaults;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(ConfigDirectory);
                using (var ms = new MemoryStream())
                {
                    var ser = new DataContractJsonSerializer(typeof(BarConfig));
                    ser.WriteObject(ms, this);
                    var raw = Encoding.UTF8.GetString(ms.ToArray());
                    File.WriteAllText(ConfigPath, FormatJson(raw), Encoding.UTF8);
                }
            }
            catch
            {
                // Ignore save errors
            }
        }

        private static string FormatJson(string json)
        {
            var sb = new StringBuilder();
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
                        indent--;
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
