using System.Windows;
using System.Windows.Media;

namespace PrefixLauncher.Services;

public static class Theme
{
    public static void Apply(string hex)
    {
        Color c;
        try { c = (Color)ColorConverter.ConvertFromString(hex); }
        catch { c = Color.FromRgb(0xA8, 0x55, 0xF7); }
        var r = Application.Current.Resources;
        r["AccentColor"] = c;
        r["AccentColor2"] = Mix(c, Colors.Black, 0.38);
        r["AccentLight"] = Mix(c, Colors.White, 0.35);
        r["AccentClear"] = Color.FromArgb(0, c.R, c.G, c.B);
    }

    static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
}
