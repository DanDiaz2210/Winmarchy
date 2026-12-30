using System;
using System.Collections.Generic;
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
        private readonly Action _onClockFormatChanged;
        private DateTime _displayMonth;

        public CalendarPopup(Action onClockFormatChanged = null)
        {
            InitializeComponent();
            _onClockFormatChanged = onClockFormatChanged;
            _displayMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            UpdateClockFormatButton();
            RenderCalendar();
        }

        private void UpdateClockFormatButton()
        {
            var app = Application.Current as App;
            bool use24h = app == null || app.Config == null || app.Config.Use24HourClock;
            ClockFormatButton.Content = use24h ? "24h" : "12h";
        }

        private void ClockFormatButton_Click(object sender, RoutedEventArgs e)
        {
            var app = Application.Current as App;
            if (app != null && app.Config != null)
            {
                app.Config.Use24HourClock = !app.Config.Use24HourClock;
                app.Config.Save();
            }
            UpdateClockFormatButton();
            if (_onClockFormatChanged != null) _onClockFormatChanged();
        }

        private static DateTime MoveToNextMonday(DateTime date)
        {
            if (date.DayOfWeek == DayOfWeek.Monday) return date;
            int daysUntilMonday = ((int)DayOfWeek.Monday - (int)date.DayOfWeek + 7) % 7;
            return date.AddDays(daysUntilMonday);
        }

        private static DateTime ComputeEasterSunday(int year)
        {
            int a = year % 19;
            int b = year / 100;
            int c = year % 100;
            int d = b / 4;
            int e = b % 4;
            int f = (b + 8) / 25;
            int g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4;
            int k = c % 4;
            int l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451;
            int month = (h + l - 7 * m + 114) / 31;
            int day = ((h + l - 7 * m + 114) % 31) + 1;
            return new DateTime(year, month, day);
        }

        private static Dictionary<DateTime, string> GetColombianHolidays(int year)
        {
            var holidays = new Dictionary<DateTime, string>();

            // Festivos fijos
            holidays[new DateTime(year, 1, 1)] = "Año Nuevo";
            holidays[new DateTime(year, 5, 1)] = "Día del Trabajo";
            holidays[new DateTime(year, 7, 20)] = "Día de la Independencia";
            holidays[new DateTime(year, 8, 7)] = "Batalla de Boyacá";
            holidays[new DateTime(year, 12, 8)] = "Inmaculada Concepción";
            holidays[new DateTime(year, 12, 25)] = "Navidad";

            // Ley Emiliani (se trasladan al lunes siguiente)
            holidays[MoveToNextMonday(new DateTime(year, 1, 6))] = "Día de los Reyes Magos";
            holidays[MoveToNextMonday(new DateTime(year, 3, 19))] = "Día de San José";
            holidays[MoveToNextMonday(new DateTime(year, 6, 29))] = "San Pedro y San Pablo";
            holidays[MoveToNextMonday(new DateTime(year, 7, 9))] = "Virgen de Chiquinquirá";
            holidays[MoveToNextMonday(new DateTime(year, 8, 15))] = "Asunción de la Virgen";
            holidays[MoveToNextMonday(new DateTime(year, 10, 12))] = "Día de la Raza";
            holidays[MoveToNextMonday(new DateTime(year, 11, 1))] = "Todos los Santos";
            holidays[MoveToNextMonday(new DateTime(year, 11, 11))] = "Independencia de Cartagena";

            // Basados en Pascua
            DateTime easter = ComputeEasterSunday(year);
            holidays[easter.AddDays(-3)] = "Jueves Santo";
            holidays[easter.AddDays(-2)] = "Viernes Santo";
            holidays[easter.AddDays(43)] = "Ascensión del Señor";
            holidays[easter.AddDays(64)] = "Corpus Christi";
            holidays[easter.AddDays(71)] = "Sagrado Corazón de Jesús";

            return holidays;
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

            var holidaysCache = new Dictionary<int, Dictionary<DateTime, string>>();

            var bgAccent = (Brush)Application.Current.Resources["ThemeAccent"];
            var fgNormal = (Brush)Application.Current.Resources["ThemeFg"];
            var fgMuted = (Brush)Application.Current.Resources["ThemeMuted"];
            var bgDark = (Brush)Application.Current.Resources["ThemeSurface"];
            var font = (FontFamily)Application.Current.Resources["OmarchyFont"];

            var saturdayBrush = (Brush)Application.Current.TryFindResource("ThemeBlue")
                ?? new SolidColorBrush(Color.FromRgb(96, 165, 250));
            var sundayBrush = (Brush)Application.Current.TryFindResource("ThemeYellow")
                ?? new SolidColorBrush(Color.FromRgb(250, 179, 135));
            var holidayBrush = (Brush)Application.Current.TryFindResource("ThemeRed")
                ?? new SolidColorBrush(Color.FromRgb(243, 139, 168));
            var holidayBg = new SolidColorBrush(Color.FromArgb(40, 243, 139, 168));

            for (int i = 0; i < 42; i++)
            {
                DateTime day = startDate.AddDays(i);
                bool isCurrentMonth = day.Month == _displayMonth.Month;
                bool isToday = day.Date == today;

                Dictionary<DateTime, string> yearHolidays;
                if (!holidaysCache.TryGetValue(day.Year, out yearHolidays))
                {
                    yearHolidays = GetColombianHolidays(day.Year);
                    holidaysCache[day.Year] = yearHolidays;
                }

                string holidayName;
                bool isHoliday = yearHolidays.TryGetValue(day.Date, out holidayName);
                bool isSaturday = day.DayOfWeek == DayOfWeek.Saturday;
                bool isSunday = day.DayOfWeek == DayOfWeek.Sunday;

                Brush fg = fgNormal;
                Brush bg = Brushes.Transparent;
                FontWeight weight = FontWeights.Normal;

                if (isToday)
                {
                    bg = bgAccent;
                    fg = bgDark;
                    weight = FontWeights.Bold;
                }
                else if (isHoliday)
                {
                    bg = holidayBg;
                    fg = holidayBrush;
                    weight = FontWeights.Bold;
                }
                else if (isSunday)
                {
                    fg = sundayBrush;
                    weight = FontWeights.SemiBold;
                }
                else if (isSaturday)
                {
                    fg = saturdayBrush;
                }
                else if (!isCurrentMonth)
                {
                    fg = fgMuted;
                }

                var cell = new Border
                {
                    Height = 24,
                    Margin = new Thickness(1),
                    CornerRadius = new CornerRadius(3),
                    Background = bg,
                    Opacity = isCurrentMonth || isToday ? 1.0 : 0.45,
                    ToolTip = isHoliday ? ("Festivo: " + holidayName) : null
                };

                var tb = new TextBlock
                {
                    Text = day.Day.ToString(),
                    FontFamily = font,
                    FontSize = 11,
                    FontWeight = weight,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = fg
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
