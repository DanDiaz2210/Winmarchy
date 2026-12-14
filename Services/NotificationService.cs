using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Media;

namespace OmarchyBar.Services
{
    public class AppNotificationItem
    {
        public IntPtr WindowHandle { get; set; }
        public string AppName { get; set; }
        public string Title { get; set; }
        public DateTime Timestamp { get; set; }
        public int Count { get; set; }
        public bool FromTitleBadge { get; set; }
        public ImageSource Icon { get; set; }
    }

    /// <summary>
    /// Captures taskbar attention/flash alerts (e.g. Microsoft Teams, Slack, Outlook) via
    /// Win32 RegisterShellHookWindow (HSHELL_FLASH), displays them inside OmarchyBar, and
    /// immediately calls FlashWindowEx(FLASHW_STOP) so Windows 11's auto-hide taskbar
    /// doesn't stay stuck open!
    /// </summary>
    public class NotificationService
    {
        private static readonly Regex UnreadPrefixRegex = new Regex(@"^\((\d+)\)\s*", RegexOptions.Compiled);
        private static readonly HashSet<string> BadgeAwareApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Microsoft Teams", "Outlook", "Slack", "Discord", "WhatsApp", "Telegram"
        };

        private readonly List<AppNotificationItem> _notifications = new List<AppNotificationItem>();

        public event Action Changed;

        public int UnreadCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _notifications.Count; i++)
                {
                    total += Math.Max(1, _notifications[i].Count);
                }
                return total;
            }
        }

        /// <summary>
        /// Syncs unread badge counts like "(1) Chat | Microsoft Teams" from open foreground windows
        /// so alerts appear in OmarchyBar even if they arrived before OmarchyBar started or without HSHELL_FLASH.
        /// </summary>
        public void SyncFromForegroundApps(List<RunningAppInfo> fgApps, bool suppressTaskbarFlash)
        {
            if (fgApps == null) return;
            bool changed = false;
            var activeBadgeHandles = new HashSet<IntPtr>();

            foreach (var app in fgApps)
            {
                if (app == null || string.IsNullOrEmpty(app.Title)) continue;
                bool isMessaging = BadgeAwareApps.Contains(app.Name) ||
                                   (app.ProcessName != null && app.ProcessName.IndexOf("teams", StringComparison.OrdinalIgnoreCase) >= 0);
                if (!isMessaging) continue;

                var match = UnreadPrefixRegex.Match(app.Title);
                if (!match.Success) continue;

                int badgeCount;
                if (!int.TryParse(match.Groups[1].Value, out badgeCount) || badgeCount <= 0) continue;

                activeBadgeHandles.Add(app.WindowHandle);
                if (suppressTaskbarFlash)
                {
                    NativeMethods.StopWindowFlash(app.WindowHandle);
                }

                var existing = _notifications.FirstOrDefault(n => n.WindowHandle == app.WindowHandle);
                if (existing != null)
                {
                    if (existing.Count != badgeCount || existing.Title != app.Title)
                    {
                        existing.Count = badgeCount;
                        existing.Title = app.Title;
                        existing.FromTitleBadge = true;
                        if (app.Icon != null) existing.Icon = app.Icon;
                        changed = true;
                    }
                }
                else
                {
                    _notifications.Insert(0, new AppNotificationItem
                    {
                        WindowHandle = app.WindowHandle,
                        AppName = app.Name,
                        Title = app.Title,
                        Timestamp = DateTime.Now,
                        Count = badgeCount,
                        FromTitleBadge = true,
                        Icon = app.Icon
                    });
                    changed = true;
                }
            }

            // Clear title-badge notifications whose unread "(N)" disappeared (user read the messages)
            int removed = _notifications.RemoveAll(n => n.FromTitleBadge && !activeBadgeHandles.Contains(n.WindowHandle));
            if (removed > 0) changed = true;

            if (changed) RaiseChanged();
        }

        public List<AppNotificationItem> GetAll()
        {
            return new List<AppNotificationItem>(_notifications);
        }

        public bool HasUnreadForWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            return _notifications.Any(n => n.WindowHandle == hwnd);
        }

        public void HandleWindowFlash(IntPtr hwnd, bool suppressTaskbarFlash, BackgroundAppsService appsService)
        {
            if (hwnd == IntPtr.Zero) return;

            // If that window is already active in the foreground, ignore
            if (NativeMethods.GetForegroundWindow() == hwnd) return;

            // Stop the Windows taskbar from staying stuck visible!
            if (suppressTaskbarFlash)
            {
                NativeMethods.StopWindowFlash(hwnd);
                // Teams sometimes re-asserts the flash right after; clear once more shortly after
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    Thread.Sleep(150);
                    NativeMethods.StopWindowFlash(hwnd);
                });
            }

            string appName = "Notificación";
            string title = string.Empty;
            ImageSource icon = null;

            try
            {
                int len = NativeMethods.GetWindowTextLength(hwnd);
                if (len > 0)
                {
                    var sb = new StringBuilder(len + 1);
                    NativeMethods.GetWindowText(hwnd, sb, sb.Capacity);
                    title = sb.ToString();
                }

                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (pid != 0)
                {
                    using (var proc = Process.GetProcessById((int)pid))
                    {
                        appName = FormatFriendlyAppName(proc.ProcessName);
                        if (string.IsNullOrWhiteSpace(title)) title = appName;
                    }
                }

                // Reuse cached icon from BackgroundAppsService if available
                var fg = appsService.GetForegroundApps(IntPtr.Zero);
                var match = fg.FirstOrDefault(a => a.WindowHandle == hwnd);
                if (match != null)
                {
                    icon = match.Icon;
                    if (!string.IsNullOrEmpty(match.Name)) appName = match.Name;
                }
            }
            catch { }

            var existing = _notifications.FirstOrDefault(n => n.WindowHandle == hwnd);
            if (existing != null)
            {
                existing.Title = string.IsNullOrWhiteSpace(title) ? existing.Title : title;
                existing.Timestamp = DateTime.Now;
                existing.Count++;
                if (icon != null) existing.Icon = icon;
                // Move to top
                _notifications.Remove(existing);
                _notifications.Insert(0, existing);
            }
            else
            {
                _notifications.Insert(0, new AppNotificationItem
                {
                    WindowHandle = hwnd,
                    AppName = appName,
                    Title = string.IsNullOrWhiteSpace(title) ? appName : title,
                    Timestamp = DateTime.Now,
                    Count = 1,
                    Icon = icon
                });
            }

            RaiseChanged();
        }

        public void HandleWindowActivated(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int removed = _notifications.RemoveAll(n => n.WindowHandle == hwnd);
            if (removed > 0) RaiseChanged();
        }

        public void Dismiss(AppNotificationItem item)
        {
            if (item == null) return;
            if (_notifications.Remove(item))
            {
                NativeMethods.StopWindowFlash(item.WindowHandle);
                RaiseChanged();
            }
        }

        public void ClearAll()
        {
            if (_notifications.Count == 0) return;
            foreach (var n in _notifications)
            {
                NativeMethods.StopWindowFlash(n.WindowHandle);
            }
            _notifications.Clear();
            RaiseChanged();
        }

        public void ActivateNotification(AppNotificationItem item)
        {
            if (item == null) return;
            Dismiss(item);

            try
            {
                if (item.WindowHandle != IntPtr.Zero)
                {
                    if (NativeMethods.IsIconic(item.WindowHandle))
                    {
                        NativeMethods.ShowWindow(item.WindowHandle, NativeMethods.SW_RESTORE);
                    }
                    else
                    {
                        NativeMethods.ShowWindow(item.WindowHandle, NativeMethods.SW_SHOW);
                    }
                    NativeMethods.SetForegroundWindow(item.WindowHandle);
                }
            }
            catch { }
        }

        private string FormatFriendlyAppName(string pname)
        {
            if (string.IsNullOrEmpty(pname)) return "App";
            if (pname.IndexOf("teams", StringComparison.OrdinalIgnoreCase) >= 0) return "Microsoft Teams";
            if (string.Equals(pname, "olk", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(pname, "OUTLOOK", StringComparison.OrdinalIgnoreCase)) return "Outlook";
            if (string.Equals(pname, "Slack", StringComparison.OrdinalIgnoreCase)) return "Slack";
            if (string.Equals(pname, "Discord", StringComparison.OrdinalIgnoreCase)) return "Discord";
            if (string.Equals(pname, "WhatsApp", StringComparison.OrdinalIgnoreCase)) return "WhatsApp";
            if (string.Equals(pname, "Telegram", StringComparison.OrdinalIgnoreCase)) return "Telegram";
            if (string.Equals(pname, "Code", StringComparison.OrdinalIgnoreCase)) return "VS Code";
            return char.ToUpper(pname[0]) + pname.Substring(1);
        }

        private void RaiseChanged()
        {
            var h = Changed;
            if (h != null) h();
        }
    }
}
