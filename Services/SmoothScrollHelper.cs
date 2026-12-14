using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace OmarchyBar.Services
{
    /// <summary>
    /// Rock-solid 120fps hardware-paced smooth scrolling for WPF ScrollViewers.
    /// Uses a monotonic generation ID so rapid consecutive wheel spins accumulate velocity
    /// seamlessly without ever being interrupted by a replaced animation's Completed event.
    /// </summary>
    public static class SmoothScrollHelper
    {
        public static readonly DependencyProperty IsEnabledProperty =
            DependencyProperty.RegisterAttached(
                "IsEnabled",
                typeof(bool),
                typeof(SmoothScrollHelper),
                new PropertyMetadata(false, OnIsEnabledChanged));

        private static readonly DependencyProperty AnimatedOffsetProperty =
            DependencyProperty.RegisterAttached(
                "AnimatedOffset",
                typeof(double),
                typeof(SmoothScrollHelper),
                new PropertyMetadata(0.0, OnAnimatedOffsetChanged));

        private static readonly DependencyProperty CachedScrollViewerProperty =
            DependencyProperty.RegisterAttached(
                "CachedScrollViewer",
                typeof(ScrollViewer),
                typeof(SmoothScrollHelper),
                new PropertyMetadata(null));

        private static readonly DependencyProperty TargetOffsetProperty =
            DependencyProperty.RegisterAttached(
                "TargetOffset",
                typeof(double),
                typeof(SmoothScrollHelper),
                new PropertyMetadata(double.NaN));

        private static readonly DependencyProperty AnimGenProperty =
            DependencyProperty.RegisterAttached(
                "AnimGen",
                typeof(int),
                typeof(SmoothScrollHelper),
                new PropertyMetadata(0));

        private static readonly DependencyProperty IsAnimatingProperty =
            DependencyProperty.RegisterAttached(
                "IsAnimating",
                typeof(bool),
                typeof(SmoothScrollHelper),
                new PropertyMetadata(false));

        private static readonly IEasingFunction SmoothEase = CreateFrozenEase();

        private static IEasingFunction CreateFrozenEase()
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            ease.Freeze();
            return ease;
        }

        public static bool GetIsEnabled(DependencyObject obj)
        {
            return (bool)obj.GetValue(IsEnabledProperty);
        }

        public static void SetIsEnabled(DependencyObject obj, bool value)
        {
            obj.SetValue(IsEnabledProperty, value);
        }

        private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var elem = d as UIElement;
            if (elem == null) return;

            if ((bool)e.NewValue)
            {
                elem.PreviewMouseWheel += OnPreviewMouseWheel;
                elem.PreviewMouseDown += OnPreviewMouseDown;
            }
            else
            {
                elem.PreviewMouseWheel -= OnPreviewMouseWheel;
                elem.PreviewMouseDown -= OnPreviewMouseDown;
            }
        }

        private static ScrollViewer GetOrFindScrollViewer(DependencyObject dep)
        {
            var cached = dep.GetValue(CachedScrollViewerProperty) as ScrollViewer;
            if (cached != null) return cached;

            var found = FindScrollViewer(dep);
            if (found != null)
            {
                dep.SetValue(CachedScrollViewerProperty, found);
            }
            return found;
        }

        private static void CancelAnimation(ScrollViewer sv)
        {
            int nextGen = (int)sv.GetValue(AnimGenProperty) + 1;
            sv.SetValue(AnimGenProperty, nextGen);
            sv.SetValue(IsAnimatingProperty, false);

            double cur = sv.VerticalOffset;
            sv.BeginAnimation(AnimatedOffsetProperty, null);
            sv.SetValue(TargetOffsetProperty, cur);
            sv.ScrollToVerticalOffset(cur);
        }

        private static void OnPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            var dep = sender as DependencyObject;
            if (dep == null) return;
            var sv = GetOrFindScrollViewer(dep);
            if (sv != null && (bool)sv.GetValue(IsAnimatingProperty))
            {
                CancelAnimation(sv);
            }
        }

        private static void OnAnimatedOffsetChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var sv = d as ScrollViewer;
            if (sv != null)
            {
                sv.ScrollToVerticalOffset((double)e.NewValue);
            }
        }

        private static void OnPreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            var dep = sender as DependencyObject;
            if (dep == null) return;

            var sv = GetOrFindScrollViewer(dep);
            if (sv == null || sv.ScrollableHeight <= 0) return;

            // High-resolution wheels / precision touchpads send small rapid deltas: apply directly 1:1
            if (Math.Abs(e.Delta) < 60)
            {
                CancelAnimation(sv);
                double direct = Math.Max(0.0, Math.Min(sv.ScrollableHeight, sv.VerticalOffset - e.Delta * 0.9));
                sv.SetValue(TargetOffsetProperty, direct);
                sv.ScrollToVerticalOffset(direct);
                e.Handled = true;
                return;
            }

            double current = sv.VerticalOffset;
            bool isAnimating = (bool)sv.GetValue(IsAnimatingProperty);
            double prevTarget = (double)sv.GetValue(TargetOffsetProperty);
            double baseOffset = (isAnimating && !double.IsNaN(prevTarget)) ? prevTarget : current;

            // Smooth 78px per notch, accumulating cleanly across consecutive spins
            double delta = -(e.Delta / 120.0) * 78.0;
            double newTarget = Math.Max(0.0, Math.Min(sv.ScrollableHeight, baseOffset + delta));

            if (Math.Abs(newTarget - current) < 0.5)
            {
                e.Handled = true;
                return;
            }

            int myGen = (int)sv.GetValue(AnimGenProperty) + 1;
            sv.SetValue(AnimGenProperty, myGen);
            sv.SetValue(TargetOffsetProperty, newTarget);
            sv.SetValue(IsAnimatingProperty, true);

            // Sync cleanly to the monitor's native DWM VSync (no artificial 120fps vs 60Hz beat judder)
            var anim = new DoubleAnimation
            {
                From = current,
                To = newTarget,
                Duration = TimeSpan.FromMilliseconds(150),
                EasingFunction = SmoothEase
            };

            // Guard with generation ID so replacing an in-flight animation NEVER clears IsAnimating!
            anim.Completed += (s, args) =>
            {
                if ((int)sv.GetValue(AnimGenProperty) == myGen)
                {
                    sv.SetValue(IsAnimatingProperty, false);
                }
            };

            sv.BeginAnimation(AnimatedOffsetProperty, anim, HandoffBehavior.SnapshotAndReplace);
            e.Handled = true;
        }

        private static ScrollViewer FindScrollViewer(DependencyObject root)
        {
            var sv = root as ScrollViewer;
            if (sv != null) return sv;

            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(root, i);
                var found = FindScrollViewer(child);
                if (found != null) return found;
            }
            return null;
        }
    }
}
