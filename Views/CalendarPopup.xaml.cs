using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Winmarchy.Services;

namespace Winmarchy.Views
{
    public partial class CalendarPopup : Window
    {
        private static readonly CultureInfo SpanishCulture = new CultureInfo("es-ES");
        private DateTime _displayMonth;

        public CalendarPopup()
        {
            InitializeComponent();
            _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            RenderCalendar();
        }

        private void RenderCalendar()
        {
            var today = DateTime.Today;
            string monthText = _displayMonth.ToString("MMMM yyyy", SpanishCulture);
            MonthTitle.Text = char.ToUpper(monthText[0]) + monthText.Substring(1);

            string footer = DateTime.Now.ToString("dddd, d 'de' MMMM 'de' yyyy", SpanishCulture);
            FullDateFooter.Text = char.ToUpper(footer[0]) + footer.Substring(1);

            DaysGrid.Children.Clear();

            // Monday = 0 ... Sunday = 6
            int firstDow = ((int)_displayMonth.DayOfWeek + 6) % 7;
            DateTime startDate = _displayMonth.AddDays(-firstDow);

            var bgAccent = (Brush)Application.Current.Resources["ThemeAccent"];
            var fgNormal = (Brush)Application.Current.Resources["ThemeFg"];
            var fgMuted = (Brush)Application.Current.Resources["ThemeMuted"];
            var bgDark = (Brush)Application.Current.Resources["ThemeSurface"];
            var font = (FontFamily)Application.Current.Resources["OmarchyFont"];

            for (int i = 0; i < 42; i++)
            {
                DateTime day = startDate.AddDays(i);
                bool isCurrentMonth = day.Month == _displayMonth.Month;
                bool isToday = day.Date == today;

                var cell = new Border
                {
                    Height = 24,
                    Margin = new Thickness(1),
                    Background = isToday ? bgAccent : Brushes.Transparent
                };

                var tb = new TextBlock
                {
                    Text = day.Day.ToString(),
                    FontFamily = font,
                    FontSize = 11,
                    FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = isToday ? bgDark : (isCurrentMonth ? fgNormal : fgMuted)
                };

                cell.Child = tb;
                DaysGrid.Children.Add(cell);
            }
        }

        private void PrevMonth_Click(object sender, RoutedEventArgs e)
        {
            _displayMonth = _displayMonth.AddMonths(-1);
            RenderCalendar();
        }

        private void NextMonth_Click(object sender, RoutedEventArgs e)
        {
            _displayMonth = _displayMonth.AddMonths(1);
            RenderCalendar();
        }

        private void TodayTitle_Click(object sender, MouseButtonEventArgs e)
        {
            _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            RenderCalendar();
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            NativeMethods.PreparePopupWindow(new WindowInteropHelper(this).Handle);
        }

        private void Window_Deactivated(object sender, EventArgs e)
        {
            var app = Application.Current as App;
            if (app != null) app.HandlePopupDeactivated(this);
            else { try { Close(); } catch { } }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) Close();
        }
    }
}
