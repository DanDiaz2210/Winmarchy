using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OmarchyBar.Services
{
    public class InstalledAppItem
    {
        public string Name { get; set; }
        public string ShortcutPath { get; set; }
        public string Category { get; set; }
        public ImageSource Icon { get; set; }
    }

    /// <summary>
    /// Scans Windows Start Menu shortcuts (All Users + Current User) and caches app icons
    /// for OmarchyBar's built-in Start Menu / App Launcher without ever invoking the Windows taskbar.
    /// </summary>
    public class InstalledAppsService
    {
        private readonly object _lock = new object();
        private List<InstalledAppItem> _cachedApps;
        private bool _isLoading;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_SMALLICON = 0x000000001;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(
            string pszPath,
            uint dwFileAttributes,
            ref SHFILEINFO psfi,
            uint cbFileInfo,
            uint uFlags);

        private static readonly string[] IgnoredNameKeywords = new[]
        {
            "uninstall", "desinstalar", "remove", "readme", "léeme", "leeme",
            "help", "ayuda", "manual", "documentation", "documentación",
            "website", "license", "licencia", "release notes", "changelog",
            "visit ", "register ", "update ", "repair "
        };

        public void PreloadAsync()
        {
            lock (_lock)
            {
                if (_cachedApps != null || _isLoading) return;
                _isLoading = true;
            }

            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    var items = ScanStartMenuApps();
                    lock (_lock)
                    {
                        _cachedApps = items;
                        _isLoading = false;
                    }
                }
                catch
                {
                    lock (_lock) { _isLoading = false; }
                }
            });
        }

        public List<InstalledAppItem> GetApps(bool forceRefresh = false)
        {
            lock (_lock)
            {
                if (!forceRefresh && _cachedApps != null)
                {
                    return new List<InstalledAppItem>(_cachedApps);
                }
            }

            var scanned = ScanStartMenuApps();
            lock (_lock)
            {
                _cachedApps = scanned;
                _isLoading = false;
            }
            return new List<InstalledAppItem>(scanned);
        }

        public void LaunchApp(InstalledAppItem item)
        {
            if (item == null || string.IsNullOrEmpty(item.ShortcutPath)) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = item.ShortcutPath,
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private List<InstalledAppItem> ScanStartMenuApps()
        {
            var results = new List<InstalledAppItem>();
            var seenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu)
            };

            foreach (var root in roots)
            {
                if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                ScanDirectorySafe(root, root, results, seenNames);
            }

            // Add useful built-in Windows quick tools if not already present
            AddBuiltinIfMissing(results, seenNames, "Explorador de archivos", "explorer.exe", "Sistema");
            AddBuiltinIfMissing(results, seenNames, "Configuración", "ms-settings:", "Sistema");
            AddBuiltinIfMissing(results, seenNames, "Administrador de tareas", "taskmgr.exe", "Sistema");
            AddBuiltinIfMissing(results, seenNames, "Bloc de notas", "notepad.exe", "Sistema");
            AddBuiltinIfMissing(results, seenNames, "Calculadora", "calc.exe", "Sistema");
            AddBuiltinIfMissing(results, seenNames, "Símbolo del sistema", "cmd.exe", "Sistema");
            AddBuiltinIfMissing(results, seenNames, "PowerShell", "powershell.exe", "Sistema");

            results.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
            return results;
        }

        private void AddBuiltinIfMissing(List<InstalledAppItem> list, HashSet<string> seen, string name, string target, string category)
        {
            if (seen.Contains(name)) return;
            seen.Add(name);

            string iconPath = target;
            if (!target.Contains(":") && !target.Contains("\\"))
            {
                string sysPath = Path.Combine(Environment.SystemDirectory, target);
                if (File.Exists(sysPath)) iconPath = sysPath;
            }

            list.Add(new InstalledAppItem
            {
                Name = name,
                ShortcutPath = target,
                Category = category,
                Icon = File.Exists(iconPath) ? ExtractShellIcon(iconPath) : null
            });
        }

        private void ScanDirectorySafe(string rootDir, string currentDir, List<InstalledAppItem> results, HashSet<string> seenNames)
        {
            try
            {
                foreach (var file in Directory.GetFiles(currentDir, "*.lnk"))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    if (IsIgnoredName(name)) continue;
                    if (seenNames.Contains(name)) continue;

                    seenNames.Add(name);

                    string parent = Path.GetFileName(currentDir);
                    if (string.Equals(parent, "Programs", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(parent, "Start Menu", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(parent, "Programas", StringComparison.OrdinalIgnoreCase))
                    {
                        parent = "Aplicaciones";
                    }

                    results.Add(new InstalledAppItem
                    {
                        Name = name,
                        ShortcutPath = file,
                        Category = parent,
                        Icon = ExtractShellIcon(file)
                    });
                }

                foreach (var sub in Directory.GetDirectories(currentDir))
                {
                    string folderName = Path.GetFileName(sub);
                    if (string.Equals(folderName, "Startup", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(folderName, "Inicio", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    ScanDirectorySafe(rootDir, sub, results, seenNames);
                }
            }
            catch { }
        }

        private bool IsIgnoredName(string name)
        {
            string lower = name.ToLowerInvariant();
            for (int i = 0; i < IgnoredNameKeywords.Length; i++)
            {
                if (lower.Contains(IgnoredNameKeywords[i])) return true;
            }
            return false;
        }

        private ImageSource ExtractShellIcon(string path)
        {
            try
            {
                var shfi = new SHFILEINFO();
                IntPtr res = SHGetFileInfo(path, 0, ref shfi, (uint)Marshal.SizeOf(shfi), SHGFI_ICON | SHGFI_SMALLICON);
                if (res != IntPtr.Zero && shfi.hIcon != IntPtr.Zero)
                {
                    try
                    {
                        var bmp = Imaging.CreateBitmapSourceFromHIcon(
                            shfi.hIcon,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromWidthAndHeight(16, 16));
                        bmp.Freeze();
                        return bmp;
                    }
                    finally
                    {
                        NativeMethods.DestroyIcon(shfi.hIcon);
                    }
                }
            }
            catch { }

            try
            {
                using (Icon ico = Icon.ExtractAssociatedIcon(path))
                {
                    if (ico != null)
                    {
                        var bmp = Imaging.CreateBitmapSourceFromHIcon(
                            ico.Handle,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromWidthAndHeight(16, 16));
                        bmp.Freeze();
                        return bmp;
                    }
                }
            }
            catch { }

            return null;
        }
    }
}
