using System.Windows;
using System.Windows.Controls;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class SettingsPage : UserControl
{
    public SettingsPage()
    {
        InitializeComponent();
        RamSlider.Value = AppSettings.Current.RamMb;
        DirBox.Text = AppSettings.Current.GameDir;
        VisualsBox.ItemsSource = new[] { "Включён", "Выключен" };
        VisualsBox.SelectedIndex = AppSettings.Current.VisualsEnabled ? 0 : 1;
        Ram_Changed(null!, null!);
    }

    void Ram_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (RamLabel != null) RamLabel.Text = $"Оперативная память: {RamSlider.Value / 1024.0:0.#} ГБ";
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        var s = AppSettings.Current;
        s.RamMb = (int)RamSlider.Value;
        if (!string.IsNullOrWhiteSpace(DirBox.Text) && s.GameDir != DirBox.Text.Trim())
        {
            s.GameDir = DirBox.Text.Trim();
            GameService.CachedVersions = null;
        }
        s.VisualsEnabled = VisualsBox.SelectedIndex == 0;
        s.Save();
        Info.Text = "Сохранено ✓";
    }
}
