using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Interop;

namespace OmarchyBar.Services
{
    /// <summary>
    /// Manages docking the WPF bar at the top edge of a monitor using Windows SHAppBarMessage
    /// so maximized windows never overlap the bar, with full Per-Monitor DPI awareness.
    /// </summary>
    public class AppBarManager : IDisposable
    {
        private readonly Window _window;
        private readonly Screen _screen;
        private IntPtr _hwnd;
        private HwndSource _hwndSource;
        private int _callbackMessageId;
        private int _shellHookMessageId;
        private bool _shellHookRegistered;
        private bool _isRegistered;
        private bool _reserveSpace;
        private bool _dockBottom;
        private int _logicalHeight;
        private bool _isFullscreenHidden;

        public event Action<bool> FullscreenChanged;
        public event Action<IntPtr> WindowFlashed;
        public event Action<IntPtr> WindowActivated;

        public AppBarManager(Window window, Screen screen, int logicalHeight, bool reserveSpace, bool dockBottom)
        {
            _window = window;
            _screen = screen;
            _logicalHeight = logicalHeight;
            _reserveSpace = reserveSpace;
            _dockBottom = dockBottom;
        }

        public void Attach()
        {
            var helper = new WindowInteropHelper(_window);
            _hwnd = helper.Handle;
            if (_hwnd == IntPtr.Zero) return;

            // Hide from Alt+Tab and Win+Tab, pin automatically to all virtual desktops, keep sharp flat corners
            NativeMethods.PreparePopupWindow(_hwnd);

            _hwndSource = HwndSource.FromHwnd(_hwnd);
            if (_hwndSource != null)
            {
                _callbackMessageId = NativeMethods.RegisterWindowMessage("OmarchyBar_AppBarMessage_" + _hwnd.ToInt64());
                _shellHookMessageId = NativeMethods.RegisterWindowMessage("SHELLHOOK");
                _shellHookRegistered = NativeMethods.RegisterShellHookWindow(_hwnd);
                _hwndSource.AddHook(WndProc);
            }

            ApplyPosition(_logicalHeight, _reserveSpace);
        }

        public void UpdateSettings(int logicalHeight, bool reserveSpace)
        {
            _logicalHeight = logicalHeight;
            bool wasReserved = _reserveSpace;
            _reserveSpace = reserveSpace;

            if (wasReserved && !_reserveSpace)
            {
                UnregisterAppBar();
            }

            ApplyPosition(_logicalHeight, _reserveSpace);
        }

        public void ApplyPosition(int logicalHeight, bool reserveSpace)
        {
            if (_hwnd == IntPtr.Zero) return;

            double scale = GetDpiScale();
            int physicalHeight = Math.Max(20, (int)Math.Round(logicalHeight * scale));
            var bounds = _screen.Bounds;

            if (reserveSpace)
            {
                RegisterAppBarIfNeeded();

                var abd = new NativeMethods.APPBARDATA
                {
                    cbSize = Marshal.SizeOf(typeof(NativeMethods.APPBARDATA)),
                    hWnd = _hwnd,
                    uEdge = _dockBottom ? NativeMethods.ABE_BOTTOM : NativeMethods.ABE_TOP,
                    rc = new NativeMethods.RECT
                    {
                        left = bounds.Left,
                        top = _dockBottom ? (bounds.Bottom - physicalHeight) : bounds.Top,
                        right = bounds.Right,
                        bottom = _dockBottom ? bounds.Bottom : (bounds.Top + physicalHeight)
                    }
                };

                NativeMethods.SHAppBarMessage(NativeMethods.ABM_QUERYPOS, ref abd);
                if (_dockBottom)
                {
                    abd.rc.top = abd.rc.bottom - physicalHeight;
                }
                else
                {
                    abd.rc.bottom = abd.rc.top + physicalHeight;
                }
                NativeMethods.SHAppBarMessage(NativeMethods.ABM_SETPOS, ref abd);

                PositionPhysical(abd.rc.left, abd.rc.top, abd.rc.right - abd.rc.left, abd.rc.bottom - abd.rc.top);
            }
            else
            {
                UnregisterAppBar();
                int y = _dockBottom ? (bounds.Bottom - physicalHeight) : bounds.Top;
                PositionPhysical(bounds.Left, y, bounds.Width, physicalHeight);
            }
        }

        public void SetFullscreenHidden(bool hidden)
        {
            if (_isFullscreenHidden == hidden || _hwnd == IntPtr.Zero) return;
            _isFullscreenHidden = hidden;

            if (hidden)
            {
                _window.Topmost = false;
                NativeMethods.SetWindowPos(_hwnd, NativeMethods.HWND_NOTOPMOST, 0, 0, 0, 0,
                    0x0001 | 0x0002 | NativeMethods.SWP_NOACTIVATE);
                _window.Visibility = Visibility.Hidden;
            }
            else
            {
                _window.Visibility = Visibility.Visible;
                _window.Topmost = true;
                ApplyPosition(_logicalHeight, _reserveSpace);
            }
        }

        private void PositionPhysical(int x, int y, int width, int height)
        {
            NativeMethods.SetWindowPos(
                _hwnd,
                NativeMethods.HWND_TOPMOST,
                x, y, width, height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        private double GetDpiScale()
        {
            try
            {
                uint dpi = NativeMethods.GetDpiForWindow(_hwnd);
                if (dpi >= 96) return dpi / 96.0;
            }
            catch { }
            return 1.0;
        }

        private void RegisterAppBarIfNeeded()
        {
            if (_isRegistered || _hwnd == IntPtr.Zero) return;

            var abd = new NativeMethods.APPBARDATA
            {
                cbSize = Marshal.SizeOf(typeof(NativeMethods.APPBARDATA)),
                hWnd = _hwnd,
                uCallbackMessage = _callbackMessageId
            };

            NativeMethods.SHAppBarMessage(NativeMethods.ABM_NEW, ref abd);
            _isRegistered = true;
        }

        public void UnregisterAppBar()
        {
            if (!_isRegistered || _hwnd == IntPtr.Zero) return;

            try
            {
                var abd = new NativeMethods.APPBARDATA
                {
                    cbSize = Marshal.SizeOf(typeof(NativeMethods.APPBARDATA)),
                    hWnd = _hwnd
                };
                NativeMethods.SHAppBarMessage(NativeMethods.ABM_REMOVE, ref abd);
            }
            catch { }
            finally
            {
                _isRegistered = false;
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == _callbackMessageId)
            {
                int code = wParam.ToInt32();
                if (code == NativeMethods.ABN_POSCHANGED)
                {
                    ApplyPosition(_logicalHeight, _reserveSpace);
                    handled = true;
                }
                else if (code == NativeMethods.ABN_FULLSCREENAPP)
                {
                    bool isFull = lParam != IntPtr.Zero;
                    var handler = FullscreenChanged;
                    if (handler != null) handler(isFull);
                    handled = true;
                }
            }
            else if (_shellHookMessageId != 0 && msg == _shellHookMessageId)
            {
                int shellEvent = wParam.ToInt32();
                if (shellEvent == NativeMethods.HSHELL_FLASH)
                {
                    var handler = WindowFlashed;
                    if (handler != null) handler(lParam);
                }
                else if (shellEvent == NativeMethods.HSHELL_WINDOWACTIVATED ||
                         shellEvent == NativeMethods.HSHELL_RUDEAPPACTIVATED)
                {
                    var handler = WindowActivated;
                    if (handler != null) handler(lParam);
                }
            }
            return IntPtr.Zero;
        }

        public void Dispose()
        {
            if (_shellHookRegistered && _hwnd != IntPtr.Zero)
            {
                try { NativeMethods.DeregisterShellHookWindow(_hwnd); } catch { }
                _shellHookRegistered = false;
            }
            if (_hwndSource != null)
            {
                _hwndSource.RemoveHook(WndProc);
                _hwndSource = null;
            }
            UnregisterAppBar();
        }
    }
}
