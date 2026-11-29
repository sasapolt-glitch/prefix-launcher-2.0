using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class ModsPage : UserControl
{
    public ModsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await Search();
    }

    void Search_Click(object sender, RoutedEventArgs e) => _ = Search();
    void Search_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) _ = Search(); }

    async Task Search()
    {
        var s = AppSettings.Current;
        if (string.IsNullOrEmpty(s.LastVersion)) { Info.Text = "Сначала выбери версию игры во вкладке «Играть»"; return; }
        Info.Text = "Поиск на Modrinth...";
        try
        {
            var hits = await Modrinth.SearchAsync(SearchBox.Text, s.LastVersion);
            List.ItemsSource = hits;
            Info.Text = hits.Count == 0 ? "Ничего не найдено" : $"Версия {s.LastVersion} • Fabric. Моды ставятся в папку mods.";
        }
        catch (Exception ex) { Info.Text = "Ошибка: " + ex.Message; }
    }

    async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not ModHit mod) return;
        var s = AppSettings.Current;
        mod.ButtonText = "Загрузка...";
        try
        {
            await Modrinth.InstallAsync(mod.ProjectId, s.LastVersion, "fabric", Path.Combine(s.GameDir, "mods"));
            mod.ButtonText = "Установлено ✓";
        }
        catch (Exception ex) { mod.ButtonText = "Ошибка"; Info.Text = ex.Message; }
    }
}
