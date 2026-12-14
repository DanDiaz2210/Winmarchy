using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OmarchyBar.Services
{
    public class RunningAppInfo
    {
        public string Key { get; set; }
        public string Name { get; set; }
        public string Title { get; set; }
        public string ProcessName { get; set; }
        public string ExecutablePath { get; set; }
        public IntPtr WindowHandle { get; set; }
        public bool IsBackgroundTray { get; set; }
        public bool IsActive { get; set; }
        public bool IsMinimized { get; set; }
        public ImageSource Icon { get; set; }
    }

    /// <summary>
    /// Discovers both:
    /// 1) Foreground open windows (for the left-side OmarchyBar switcher/dropdown), and
    /// 2) Background / system-tray apps (for the right-side OmarchyBar tray strip/dropdown).
    /// </summary>
    public class BackgroundAppsService
    {
        private class ProcMeta
        {
            public string ProcessName;
            public string ExecutablePath;
        }

        private static readonly object _orderLock = new object();
        private static readonly Dictionary<IntPtr, long> _windowOrder = new Dictionary<IntPtr, long>();
        private static long _nextWindowSeq;

        private readonly object _cacheLock = new object();
        private readonly Dictionary<string, ImageSource> _iconCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<uint, ProcMeta> _pidCache = new Dictionary<uint, ProcMeta>();

        // Well-known background/tray apps that commonly run in Windows System Tray
        private static readonly Dictionary<string, string> KnownTrayApps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "OneDrive", "OneDrive" },
            { "Discord", "Discord" },
            { "Spotify", "Spotify" },
            { "ms-teams", "Microsoft Teams" },
            { "Teams", "Microsoft Teams" },
            { "Slack", "Slack" },
            { "Telegram", "Telegram" },
            { "WhatsApp", "WhatsApp" },
            { "Steam", "Steam" },
            { "steamwebhelper", "Steam" },
            { "Docker Desktop", "Docker Desktop" },
            { "PowerToys", "PowerToys" },
            { "ShareX", "ShareX" },
            { "obs64", "OBS Studio" },
            { "Dropbox", "Dropbox" },
            { "Everything", "Everything" },
            { "Notion", "Notion" },
            { "Figma", "Figma" },
            { "Postman", "Postman" },
            { "NordVPN", "NordVPN" },
            { "tailscale-ipn", "Tailscale" },
            { "wireguard", "WireGuard" },
            { "AnyDesk", "AnyDesk" },
            { "TeamViewer", "TeamViewer" },
            { "Bitwarden", "Bitwarden" },
            { "1Password", "1Password" },
            { "KeePassXC", "KeePassXC" },
            { "Syncthing", "Syncthing" },
            { "qbittorrent", "qBittorrent" },
            { "AutoHotkey64", "AutoHotkey" },
            { "AutoHotkey", "AutoHotkey" },
            { "lghub_agent", "Logitech G HUB" },
            { "logioptionsplus_agent", "Logi Options+" },
            { "RazerAppEngine", "Razer Synapse" },
            { "SecurityHealthSystray", "Windows Security" },
            { "PhoneExperienceHost", "Enlace Móvil" },
            { "GoogleDriveFS", "Google Drive" },
            { "Creative Cloud", "Creative Cloud" },
            { "Greenshot", "Greenshot" },
            { "Flameshot", "Flameshot" }
        };

        private static readonly HashSet<string> IgnoredClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
            "Windows.UI.Core.CoreWindow",
            "EdgeUiInputTopWndClass", "TopLevelWindowForOverflowXamlIsland",
            "NotifyIconOverflowWindow", "ForegroundStaging"
        };

        private static readonly HashSet<string> IgnoredProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Winmarchy", "OmarchyBar", "TextInputHost", "ShellExperienceHost", "StartMenuExperienceHost",
            "SearchHost", "LockApp", "svchost", "dwm", "conhost",
            "RuntimeBroker", "Widgets", "WidgetService"
        };

        /// <summary>
        /// Returns currently open foreground windows (apps en primer plano) for the left bar section.
        /// </summary>
        public List<RunningAppInfo> GetForegroundApps(IntPtr ownWindowHandle)
        {
            var apps = new List<RunningAppInfo>();
            IntPtr activeHwnd = NativeMethods.GetForegroundWindow();

            try
            {
                NativeMethods.EnumWindows((hwnd, lParam) =>
                {
                    if (hwnd == ownWindowHandle) return true;
                    if (!NativeMethods.IsWindowVisible(hwnd)) return true;

                    int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
                    if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0) return true;

                    // Skip cloaked UWP background frames (e.g. windows on other desktops or suspended UWP apps)
                    int cloaked = 0;
                    if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out cloaked, sizeof(int)) == 0 && cloaked != 0)
                        return true;

                    int titleLen = NativeMethods.GetWindowTextLength(hwnd);
                    if (titleLen <= 0) return true;

                    var classSb = new StringBuilder(128);
                    NativeMethods.GetClassName(hwnd, classSb, classSb.Capacity);
                    string className = classSb.ToString();
                    if (IgnoredClasses.Contains(className)) return true;

                    uint pid;
                    NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                    if (pid == 0) return true;

                    try
                    {
                        ProcMeta meta = GetCachedProcMeta(pid);
                        if (meta == null) return true;

                        string pname = meta.ProcessName;
                        if (IgnoredProcesses.Contains(pname)) return true;

                        // Skip Explorer desktop/shell windows without real folder windows
                        if (string.Equals(pname, "explorer", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(className, "CabinetWClass", StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }

                        var titleSb = new StringBuilder(titleLen + 1);
                        NativeMethods.GetWindowText(hwnd, titleSb, titleSb.Capacity);
                        string title = titleSb.ToString();
                        if (string.IsNullOrWhiteSpace(title)) return true;

                        string displayName = KnownTrayApps.ContainsKey(pname) ? KnownTrayApps[pname] : FormatProcessName(pname);
                        string exePath = meta.ExecutablePath;
                        ImageSource icon = GetCachedIcon(exePath, hwnd, displayName);

                        apps.Add(new RunningAppInfo
                        {
                            Key = "fg:" + hwnd.ToInt64() + ":" + (hwnd == activeHwnd ? "1" : "0"),
                            Name = displayName,
                            Title = title,
                            ProcessName = pname,
                            ExecutablePath = exePath,
                            WindowHandle = hwnd,
                            IsBackgroundTray = false,
                            IsActive = hwnd == activeHwnd,
                            IsMinimized = NativeMethods.IsIconic(hwnd),
                            Icon = icon
                        });
                    }
                    catch { }

                    return true;
                }, IntPtr.Zero);
            }
            catch { }

            // Preserve stable creation/first-seen order instead of Windows Z-order (shared across all monitors)
            lock (_orderLock)
            {
                var alive = new HashSet<IntPtr>();
                for (int i = 0; i < apps.Count; i++)
                {
                    IntPtr h = apps[i].WindowHandle;
                    alive.Add(h);
                    if (!_windowOrder.ContainsKey(h))
                    {
                        _windowOrder[h] = ++_nextWindowSeq;
                    }
                }

                // Prune closed windows from the order map
                var stale = new List<IntPtr>();
                foreach (var kv in _windowOrder)
                {
                    if (!alive.Contains(kv.Key)) stale.Add(kv.Key);
                }
                for (int i = 0; i < stale.Count; i++)
                {
                    _windowOrder.Remove(stale[i]);
                }

                apps.Sort((a, b) =>
                {
                    long oa, ob;
                    _windowOrder.TryGetValue(a.WindowHandle, out oa);
                    _windowOrder.TryGetValue(b.WindowHandle, out ob);
                    return oa.CompareTo(ob);
                });
            }

            return apps;
        }

        /// <summary>
        /// Returns background / tray apps (apps en segundo plano) for the right bar section.
        /// </summary>
        public List<RunningAppInfo> GetBackgroundApps(IntPtr ownWindowHandle)
        {
            var apps = new List<RunningAppInfo>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                foreach (var proc in Process.GetProcesses())
                {
                    try
                    {
                        string pname = proc.ProcessName;
                        if (!KnownTrayApps.ContainsKey(pname)) continue;

                        string displayName = KnownTrayApps[pname];
                        if (seenKeys.Contains(displayName)) continue;

                        string exePath = SafeGetProcessPath(proc);
                        IntPtr hwnd = proc.MainWindowHandle;
                        ImageSource icon = GetCachedIcon(exePath, hwnd, displayName);
                        if (icon == null) continue;

                        seenKeys.Add(displayName);
                        apps.Add(new RunningAppInfo
                        {
                            Key = "tray:" + displayName,
                            Name = displayName,
                            Title = string.IsNullOrWhiteSpace(proc.MainWindowTitle) ? displayName + " (segundo plano)" : proc.MainWindowTitle,
                            ProcessName = pname,
                            ExecutablePath = exePath,
                            WindowHandle = hwnd,
                            IsBackgroundTray = true,
                            Icon = icon
                        });
                    }
                    catch { }
                    finally
                    {
                        proc.Dispose();
                    }
                }
            }
            catch { }

            // Stable alphabetical order for background tray icons
            apps.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));

            return apps;
        }

        public void ActivateOrToggleForegroundApp(RunningAppInfo app)
        {
            if (app == null) return;
            try
            {
                if (app.WindowHandle != IntPtr.Zero)
                {
                    IntPtr currentFg = NativeMethods.GetForegroundWindow();
                    if (currentFg == app.WindowHandle && !NativeMethods.IsIconic(app.WindowHandle))
                    {
                        NativeMethods.ShowWindow(app.WindowHandle, NativeMethods.SW_MINIMIZE);
                        return;
                    }

                    if (NativeMethods.IsIconic(app.WindowHandle))
                    {
                        NativeMethods.ShowWindow(app.WindowHandle, NativeMethods.SW_RESTORE);
                    }
                    else
                    {
                        NativeMethods.ShowWindow(app.WindowHandle, NativeMethods.SW_SHOW);
                    }
                    NativeMethods.SetForegroundWindow(app.WindowHandle);
                    return;
                }
            }
            catch { }

            ActivateApp(app);
        }

        public void CloseWindow(RunningAppInfo app)
        {
            if (app == null || app.WindowHandle == IntPtr.Zero) return;
            try
            {
                NativeMethods.PostMessage(app.WindowHandle, NativeMethods.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
            catch { }
        }

        public void ActivateApp(RunningAppInfo app)
        {
            if (app == null) return;

            try
            {
                if (app.WindowHandle != IntPtr.Zero && NativeMethods.IsWindowVisible(app.WindowHandle))
                {
                    if (NativeMethods.IsIconic(app.WindowHandle))
                    {
                        NativeMethods.ShowWindow(app.WindowHandle, NativeMethods.SW_RESTORE);
                    }
                    else
                    {
                        NativeMethods.ShowWindow(app.WindowHandle, NativeMethods.SW_SHOW);
                    }
                    NativeMethods.SetForegroundWindow(app.WindowHandle);
                    return;
                }

                if (!string.IsNullOrEmpty(app.ProcessName))
                {
                    foreach (var p in Process.GetProcessesByName(app.ProcessName))
                    {
                        try
                        {
                            if (p.MainWindowHandle != IntPtr.Zero)
                            {
                                NativeMethods.ShowWindow(p.MainWindowHandle, NativeMethods.SW_RESTORE);
                                NativeMethods.SetForegroundWindow(p.MainWindowHandle);
                                return;
                            }
                        }
                        finally { p.Dispose(); }
                    }
                }

                if (!string.IsNullOrEmpty(app.ExecutablePath) && File.Exists(app.ExecutablePath))
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = app.ExecutablePath,
                        UseShellExecute = true
                    });
                }
            }
            catch { }
        }

        private ProcMeta GetCachedProcMeta(uint pid)
        {
            ProcMeta cached;
            lock (_cacheLock)
            {
                if (_pidCache.TryGetValue(pid, out cached))
                    return cached;
            }

            try
            {
                using (var proc = Process.GetProcessById((int)pid))
                {
                    var meta = new ProcMeta
                    {
                        ProcessName = proc.ProcessName,
                        ExecutablePath = SafeGetProcessPath(proc)
                    };
                    lock (_cacheLock)
                    {
                        if (_pidCache.Count > 256) _pidCache.Clear();
                        _pidCache[pid] = meta;
                    }
                    return meta;
                }
            }
            catch
            {
                return null;
            }
        }

        private string SafeGetProcessPath(Process proc)
        {
            try
            {
                return proc.MainModule != null ? proc.MainModule.FileName : null;
            }
            catch
            {
                return null;
            }
        }

        private string FormatProcessName(string pname)
        {
            if (string.IsNullOrEmpty(pname)) return "App";
            if (string.Equals(pname, "Code", StringComparison.OrdinalIgnoreCase)) return "VS Code";
            if (string.Equals(pname, "msedge", StringComparison.OrdinalIgnoreCase)) return "Edge";
            if (string.Equals(pname, "chrome", StringComparison.OrdinalIgnoreCase)) return "Chrome";
            if (string.Equals(pname, "firefox", StringComparison.OrdinalIgnoreCase)) return "Firefox";
            if (string.Equals(pname, "WindowsTerminal", StringComparison.OrdinalIgnoreCase)) return "Terminal";
            if (string.Equals(pname, "OUTLOOK", StringComparison.OrdinalIgnoreCase)) return "Outlook";
            if (string.Equals(pname, "olk", StringComparison.OrdinalIgnoreCase)) return "Outlook";
            if (string.Equals(pname, "WINWORD", StringComparison.OrdinalIgnoreCase)) return "Word";
            if (string.Equals(pname, "EXCEL", StringComparison.OrdinalIgnoreCase)) return "Excel";
            if (string.Equals(pname, "POWERPNT", StringComparison.OrdinalIgnoreCase)) return "PowerPoint";
            if (string.Equals(pname, "explorer", StringComparison.OrdinalIgnoreCase)) return "Explorador";
            if (string.Equals(pname, "ApplicationFrameHost", StringComparison.OrdinalIgnoreCase)) return "App";
            return char.ToUpper(pname[0]) + pname.Substring(1);
        }

        private ImageSource GetCachedIcon(string exePath, IntPtr hwnd, string cacheFallbackKey)
        {
            string key = !string.IsNullOrEmpty(exePath) ? exePath : cacheFallbackKey;
            ImageSource cached;
            lock (_cacheLock)
            {
                if (_iconCache.TryGetValue(key, out cached))
                    return cached;
            }

            ImageSource extracted = null;

            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                try
                {
                    using (Icon ico = Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (ico != null)
                        {
                            var bmp = Imaging.CreateBitmapSourceFromHIcon(
                                ico.Handle,
                                Int32Rect.Empty,
                                BitmapSizeOptions.FromWidthAndHeight(16, 16));
                            bmp.Freeze();
                            extracted = bmp;
                        }
                    }
                }
                catch { }
            }

            if (extracted == null && hwnd != IntPtr.Zero)
            {
                IntPtr hIcon = IntPtr.Zero;
                IntPtr result;
                NativeMethods.SendMessageTimeout(hwnd, NativeMethods.WM_GETICON, (IntPtr)NativeMethods.ICON_SMALL2, IntPtr.Zero, 2, 100, out result);
                hIcon = result;
                if (hIcon == IntPtr.Zero)
                {
                    NativeMethods.SendMessageTimeout(hwnd, NativeMethods.WM_GETICON, (IntPtr)NativeMethods.ICON_SMALL, IntPtr.Zero, 2, 100, out result);
                    hIcon = result;
                }
                if (hIcon == IntPtr.Zero)
                {
                    hIcon = NativeMethods.GetClassLongPtr(hwnd, NativeMethods.GCLP_HICONSM);
                }
                if (hIcon == IntPtr.Zero)
                {
                    hIcon = NativeMethods.GetClassLongPtr(hwnd, NativeMethods.GCLP_HICON);
                }

                if (hIcon != IntPtr.Zero)
                {
                    try
                    {
                        var bmp = Imaging.CreateBitmapSourceFromHIcon(
                            hIcon,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromWidthAndHeight(16, 16));
                        bmp.Freeze();
                        extracted = bmp;
                    }
                    catch { }
                }
            }

            if (extracted != null)
            {
                lock (_cacheLock)
                {
                    _iconCache[key] = extracted;
                }
            }
            return extracted;
        }
    }
}
