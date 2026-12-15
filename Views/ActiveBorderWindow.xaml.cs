using System;
using System.Windows;
using System.Windows.Interop;
using Winmarchy.Services;

namespace Winmarchy.Views
{
    public partial class ActiveBorderWindow : Window
    {
        public IntPtr Hwnd { get; private set; }

        public ActiveBorderWindow()
        {
            InitializeComponent();
        }

        private void Window_SourceInitialized(object sender, EventArgs e)
        {
            Hwnd = new WindowInteropHelper(this).Handle;
            if (Hwnd == IntPtr.Zero) return;

            // Completely click-through, non-activating, invisible in Alt+Tab/Win+Tab, visible on all virtual desktops
            int exStyle = NativeMethods.GetWindowLong(Hwnd, NativeMethods.GWL_EXSTYLE);
            exStyle |= NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
            exStyle &= ~NativeMethods.WS_EX_APPWINDOW;
            NativeMethods.SetWindowLong(Hwnd, NativeMethods.GWL_EXSTYLE, exStyle);
        }

        internal void PositionAround(NativeMethods.RECT targetRect, int borderThicknessPx)
        {
            if (Hwnd == IntPtr.Zero) return;

            int x = targetRect.left - borderThicknessPx;
            int y = targetRect.top - borderThicknessPx;
            int w = (targetRect.right - targetRect.left) + (borderThicknessPx * 2);
            int h = (targetRect.bottom - targetRect.top) + (borderThicknessPx * 2);
            if (w < 20 || h < 20) return;

            if (Visibility != Visibility.Visible)
            {
                Visibility = Visibility.Visible;
            }

            // Place at top of regular window Z-order (always below Topmost Winmarchy & popups)
            NativeMethods.SetWindowPos(
                Hwnd,
                NativeMethods.HWND_TOP,
                x, y, w, h,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);
        }

        public void HideBorder()
        {
            if (Visibility != Visibility.Hidden)
            {
                Visibility = Visibility.Hidden;
            }
        }
    }
}
