using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace PrefixLauncher.Services;

/// Общие эффекты для всего окна: анимация кнопок при наведении и нажатии, перевод текста.
public static class Ui
{
    static readonly DependencyProperty AnimatedProperty =
        DependencyProperty.RegisterAttached("Animated", typeof(bool), typeof(Ui), new PropertyMetadata(false));

    public static void Attach(Window window)
    {
        var dirty = true;
        window.LayoutUpdated += (_, _) => dirty = true;
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(150) };
        timer.Tick += (_, _) =>
        {
            if (!dirty) return;
            dirty = false;
            Walk(window);
        };
        timer.Start();
        window.Closed += (_, _) => timer.Stop();
    }

    static void Walk(DependencyObject o)
    {
        Loc.Translate(o);
        if (o is ButtonBase b && o is not RepeatButton && b.TemplatedParent is not ComboBox) Animate(b);
        var n = VisualTreeHelper.GetChildrenCount(o);
        for (var i = 0; i < n; i++) Walk(VisualTreeHelper.GetChild(o, i));
    }

    static void Animate(FrameworkElement el)
    {
        if ((bool)el.GetValue(AnimatedProperty)) return;
        el.SetValue(AnimatedProperty, true);

        // не трогаем кнопки, у которых своя трансформация задана стилем
        var source = DependencyPropertyHelper.GetValueSource(el, UIElement.RenderTransformProperty).BaseValueSource;
        if (source != BaseValueSource.Default && source != BaseValueSource.Local) return;

        // у некоторых кнопок (например, выбор цвета) уже есть своя анимация: их не трогаем
        if (el.RenderTransform != null && el.RenderTransform != Transform.Identity && el.RenderTransform is not TranslateTransform) return;

        var scale = new ScaleTransform(1, 1);
        if (el.RenderTransform == null || el.RenderTransform == Transform.Identity) el.RenderTransform = scale;
        else el.RenderTransform = new TransformGroup { Children = { el.RenderTransform, scale } };
        el.RenderTransformOrigin = new Point(0.5, 0.5);

        void To(double v, int ms)
        {
            if (!AppSettings.Current.Animations) v = 1;
            var a = new DoubleAnimation(v, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
        }
        el.MouseEnter += (_, _) => To(1.035, 160);
        el.MouseLeave += (_, _) => To(1, 200);
        el.PreviewMouseLeftButtonDown += (_, _) => To(0.95, 80);
        el.PreviewMouseLeftButtonUp += (_, _) => To(1.035, 140);
    }

    /// Плавное появление раздела (вкладки, списка).
    public static void FadeIn(FrameworkElement el)
    {
        if (!AppSettings.Current.Animations) { el.BeginAnimation(UIElement.OpacityProperty, null); el.Opacity = 1; return; }
        var shift = new TranslateTransform(0, 16);
        el.RenderTransform = shift;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, TimeSpan.FromMilliseconds(320)) { EasingFunction = ease });
        el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(320)));
    }
}
