using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class ModsPage : UserControl
{
    bool _packs;

    public ModsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => { UpdateTabs(); await Search(); };
    }

    static string Pretty(string loader) => loader switch
    {
        "fabric" => "Fabric", "quilt" => "Quilt", "forge" => "Forge", "neoforge" => "NeoForge", _ => "Vanilla"
    };

    void UpdateTabs()
    {
        TabMods.Style = (Style)FindResource(_packs ? "GhostButton" : "PrimaryButton");
        TabPacks.Style = (Style)FindResource(_packs ? "PrimaryButton" : "GhostButton");
        var s = AppSettings.Current;
        var pack = string.IsNullOrEmpty(s.ActivePack) ? "" : $" · сборка {s.ActivePack}";
        Profile.Text = _packs
            ? "Сборка сама выберет версию игры и загрузчик"
            : $"Профиль: {s.LastVersion} · {Pretty(s.Loader)}{pack}";
    }

    void TabMods_Click(object sender, RoutedEventArgs e) { _packs = false; UpdateTabs(); _ = Search(); }
    void TabPacks_Click(object sender, RoutedEventArgs e) { _packs = true; UpdateTabs(); _ = Search(); }
    void Search_Click(object sender, RoutedEventArgs e) => _ = Search();
    void Search_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) _ = Search(); }

    async Task Search()
    {
        var s = AppSettings.Current;
        if (!_packs)
        {
            if (s.Loader == "vanilla")
            {
                List.ItemsSource = null;
                Info.Text = "Для Vanilla моды не работают. Выбери Fabric, Quilt, Forge или NeoForge на главной странице";
                return;
            }
            if (string.IsNullOrEmpty(s.LastVersion))
            {
                Info.Text = "Сначала выбери версию игры на главной странице";
                return;
            }
        }

        Info.Text = "Поиск на Modrinth...";
        try
        {
            var hits = await Modrinth.SearchAsync(SearchBox.Text, s.LastVersion, s.Loader, _packs);
            foreach (var h in hits) h.IsPack = _packs;

            if (_packs)
            {
                foreach (var h in hits) h.IsInstalled = !string.IsNullOrEmpty(s.ActivePack) && h.Slug == s.ActivePack;
            }
            else
            {
                var installed = await ModStore.InstalledAsync();
                foreach (var h in hits)
                    if (installed.TryGetValue(h.ProjectId, out var path)) { h.IsInstalled = true; h.InstalledPath = path; }
            }

            List.ItemsSource = hits;
            Info.Text = hits.Count == 0 ? "Ничего не найдено" : "";
        }
        catch (Exception ex) { Info.Text = "Ошибка: " + ex.Message; }
    }

    async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not ModHit m) return;
        var s = AppSettings.Current;
        m.Busy = true;
        try
        {
            if (m.IsPack)
            {
                await ModpackService.InstallAsync(m, t => Dispatcher.Invoke(() => Info.Text = t));
                m.IsInstalled = true;
                Info.Text = "";
                UpdateTabs();
                Notifier.Show("Сборка установлена", $"{m.Title}: Minecraft {s.LastVersion}, {Pretty(s.Loader)}", m.IconUrl);
            }
            else
            {
                var before = await ModStore.InstalledAsync();
                await Modrinth.InstallAsync(m.ProjectId, s.LastVersion, s.Loader, ModStore.StoreDir, new HashSet<string>(before.Keys));
                var after = await ModStore.InstalledAsync();
                if (after.TryGetValue(m.ProjectId, out var path)) m.InstalledPath = path;
                m.IsInstalled = true;
                Notifier.Show("Мод установлен", m.Title, m.IconUrl);
            }
        }
        catch (Exception ex)
        {
            Info.Text = "";
            Notifier.Show("Не удалось скачать", $"{m.Title}: {ex.Message}", m.IconUrl);
        }
        finally { m.Busy = false; }
    }

    void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not ModHit m) return;
        var s = AppSettings.Current;
        try
        {
            if (m.IsPack)
            {
                var dir = Path.Combine(s.GameDir, "mods-store", "pack-" + m.Slug);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                if (s.ActivePack == m.Slug) { s.ActivePack = ""; s.Save(); }
                m.IsInstalled = false;
                UpdateTabs();
                Notifier.Show("Сборка удалена", m.Title, m.IconUrl);
            }
            else
            {
                if (File.Exists(m.InstalledPath)) File.Delete(m.InstalledPath);
                m.IsInstalled = false;
                Notifier.Show("Мод удалён", m.Title, m.IconUrl);
            }
        }
        catch (Exception ex) { Notifier.Show("Не удалось удалить", $"{m.Title}: {ex.Message}", m.IconUrl); }
    }
}
