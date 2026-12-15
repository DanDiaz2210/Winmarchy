using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Windows.Threading;
using Winmarchy.Views;

namespace Winmarchy.Services
{
    /// <summary>
    /// Draws a crisp Hyprland-style active window border using Winmarchy's active theme accent color.
    /// Event-driven via Win32 SetWinEventHook (zero polling overhead) and immune to Zen Browser / Firefox
    /// ColorPrevalence margin glitches!
    /// </summary>
    public class ActiveBorderService : IDisposable
    {
        private static readonly HashSet<string> IgnoredClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
            "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow",
            "MultitaskingViewFrame", "ForegroundStaging", "NotifyIconOverflowWindow",
            "TopLevelWindowForOverflowXamlIsland", "#32768"
        };

        private readonly Dispatcher _dispatcher;
        private readonly uint _ownPid;
        private ActiveBorderWindow _overlay;
        private IntPtr _hookForeground;
        private IntPtr _hookMoveSize;
        private IntPtr _hookMinimize;
        private IntPtr _hookLocation;
        private NativeMethods.WinEventDelegate _winEventCallback;
        private IntPtr _trackedHwnd;
        private bool _enabled;
        private bool _disposed;

        public ActiveBorderService(Dispatcher dispatcher)
        {
            _dispatcher = dispatcher;
            _ownPid = (uint)Process.GetCurrentProcess().Id;
            _winEventCallback = OnWinEvent;
        }

        public void SetEnabled(bool enabled)
        {
            if (_disposed) return;
            if (_enabled == enabled)
            {
                if (_enabled) RefreshActiveWindow();
                return;
            }

            _enabled = enabled;
            if (_enabled)
            {
                Start();
            }
            else
            {
                Stop();
            }
        }

        public void RefreshActiveWindow()
        {
            if (!_enabled || _disposed) return;
            _dispatcher.BeginInvoke(new Action(() =>
            {
                if (!_enabled || _disposed) return;
                UpdateForWindow(NativeMethods.GetForegroundWindow());
            }), DispatcherPriority.Normal);
        }

        public void HideTemporarily()
        {
            if (_overlay != null)
            {
                _overlay.HideBorder();
            }
        }

        private void Start()
        {
            if (_overlay == null)
            {
                _overlay = new ActiveBorderWindow();
                _overlay.Show();
                _overlay.HideBorder();
            }

            uint flags = NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS;
            _hookForeground = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND, NativeMethods.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _winEventCallback, 0, 0, flags);
            _hookMoveSize = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_MOVESIZESTART, NativeMethods.EVENT_SYSTEM_MOVESIZEEND,
                IntPtr.Zero, _winEventCallback, 0, 0, flags);
            _hookMinimize = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_MINIMIZESTART, NativeMethods.EVENT_SYSTEM_MINIMIZEEND,
                IntPtr.Zero, _winEventCallback, 0, 0, flags);
            _hookLocation = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_OBJECT_LOCATIONCHANGE, NativeMethods.EVENT_OBJECT_LOCATIONCHANGE,
                IntPtr.Zero, _winEventCallback, 0, 0, flags);

            RefreshActiveWindow();
        }

        private void Stop()
        {
            UnhookAll();
            _trackedHwnd = IntPtr.Zero;
            if (_overlay != null)
            {
                try { _overlay.Close(); } catch { }
                _overlay = null;
            }
        }

        private void UnhookAll()
        {
            if (_hookForeground != IntPtr.Zero) { NativeMethods.UnhookWinEvent(_hookForeground); _hookForeground = IntPtr.Zero; }
            if (_hookMoveSize != IntPtr.Zero) { NativeMethods.UnhookWinEvent(_hookMoveSize); _hookMoveSize = IntPtr.Zero; }
            if (_hookMinimize != IntPtr.Zero) { NativeMethods.UnhookWinEvent(_hookMinimize); _hookMinimize = IntPtr.Zero; }
            if (_hookLocation != IntPtr.Zero) { NativeMethods.UnhookWinEvent(_hookLocation); _hookLocation = IntPtr.Zero; }
        }

        private void OnWinEvent(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (!_enabled || _disposed) return;

            // For LOCATIONCHANGE, only react to the window object itself (OBJID_WINDOW == 0) of our tracked foreground window
            if (eventType == NativeMethods.EVENT_OBJECT_LOCATIONCHANGE)
            {
                if (idObject != 0 || hwnd == IntPtr.Zero || hwnd != _trackedHwnd) return;
                UpdateForWindow(hwnd);
                return;
            }

            if (eventType == NativeMethods.EVENT_SYSTEM_MINIMIZESTART && hwnd == _trackedHwnd)
            {
                if (_overlay != null) _overlay.HideBorder();
                return;
            }

            IntPtr fg = NativeMethods.GetForegroundWindow();
            UpdateForWindow(fg);
        }

        private void UpdateForWindow(IntPtr hwnd)
        {
            if (_overlay == null || !_enabled) return;

            if (hwnd == IntPtr.Zero || hwnd == _overlay.Hwnd || !NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
            {
                _trackedHwnd = IntPtr.Zero;
                _overlay.HideBorder();
                return;
            }

            uint pid;
            NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0 || pid == _ownPid)
            {
                _trackedHwnd = IntPtr.Zero;
                _overlay.HideBorder();
                return;
            }

            // Skip maximized windows (clean edge-to-edge full workspace look)
            if (NativeMethods.IsZoomed(hwnd))
            {
                _trackedHwnd = hwnd;
                _overlay.HideBorder();
                return;
            }

            // Skip tool windows & shell/desktop frames
            int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0)
            {
                _trackedHwnd = IntPtr.Zero;
                _overlay.HideBorder();
                return;
            }

            var sb = new StringBuilder(128);
            NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
            if (IgnoredClasses.Contains(sb.ToString()))
            {
                _trackedHwnd = IntPtr.Zero;
                _overlay.HideBorder();
                return;
            }

            // Use DWMWA_EXTENDED_FRAME_BOUNDS so the border hugs the exact visible frame without invisible resize shadows
            NativeMethods.RECT rc;
            int hr = NativeMethods.DwmGetWindowAttribute(
                hwnd,
                NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
                out rc,
                System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.RECT)));

            if (hr != 0)
            {
                if (!NativeMethods.GetWindowRect(hwnd, out rc))
                {
                    _overlay.HideBorder();
                    return;
                }
            }

            int w = rc.right - rc.left;
            int h = rc.bottom - rc.top;
            if (w < 80 || h < 60)
            {
                _overlay.HideBorder();
                return;
            }

            // Skip fullscreen apps/videos covering the entire monitor
            var mon = Screen.FromPoint(new Point(rc.left + (w / 2), rc.top + (h / 2))).Bounds;
            if (rc.left <= mon.Left + 2 && rc.top <= mon.Top + 2 && rc.right >= mon.Right - 2 && rc.bottom >= mon.Bottom - 2)
            {
                _trackedHwnd = hwnd;
                _overlay.HideBorder();
                return;
            }

            _trackedHwnd = hwnd;
            _overlay.PositionAround(rc, 2);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _enabled = false;
            Stop();
        }
    }
}
