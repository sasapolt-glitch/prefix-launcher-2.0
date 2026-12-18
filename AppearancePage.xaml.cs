using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class AppearancePage : UserControl
{
    static readonly string[] Colors = { "#A855F7", "#3B82F6", "#EC4899", "#22C55E", "#F59E0B", "#EF4444", "#06B6D4" };

    public AppearancePage()
    {
        InitializeComponent();
        foreach (var hex in Colors)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var circle = new Border
            {
                Width = 56, Height = 56, CornerRadius = new CornerRadius(28), Margin = new Thickness(0, 0, 14, 14),
                Background = new SolidColorBrush(color), Cursor = System.Windows.Input.Cursors.Hand,
                BorderBrush = Brushes.White, BorderThickness = new Thickness(AppSettings.Current.Accent == hex ? 3 : 0),
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(1, 1)
            };
            circle.MouseEnter += (_, _) => Scale(circle, 1.15);
            circle.MouseLeave += (_, _) => Scale(circle, 1);
            circle.MouseLeftButtonUp += (_, _) =>
            {
                Theme.Apply(hex);
                AppSettings.Current.Accent = hex;
                AppSettings.Current.Save();
                foreach (Border b in Swatches.Children) b.BorderThickness = new Thickness(0);
                circle.BorderThickness = new Thickness(3);
            };
            Swatches.Children.Add(circle);
        }
    }

    static void Scale(Border b, double to)
    {
        var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(140));
        var t = (ScaleTransform)b.RenderTransform;
        t.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        t.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }
}
