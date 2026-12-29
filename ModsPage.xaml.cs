using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class ModsPage : UserControl
{
    string _kind = "mod";     // mod, resourcepack, shader, modpack
    bool _curse;
    int _searchId;

    bool Packs => _kind == "modpack";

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
        foreach (var b in new[] { TabMods, TabRes, TabShaders, TabPacks })
            b.Style = (Style)FindResource((string)b.Tag == _kind ? "PrimaryButton" : "GhostButton");
        SrcModrinth.Style = (Style)FindResource(_curse ? "GhostButton" : "PrimaryButton");
        SrcCurse.Style = (Style)FindResource(_curse ? "PrimaryButton" : "GhostButton");
        SrcModrinth.Visibility = SrcCurse.Visibility = Packs ? Visibility.Collapsed : Visibility.Visible;

        var s = AppSettings.Current;
        var pack = string.IsNullOrEmpty(s.ActivePack) ? "" : $" · {s.ActivePack}";
        Profile.Text = Packs ? "" : $"{s.LastVersion} · {Pretty(s.Loader)}{pack}";
    }

    void Kind_Click(object sender, RoutedEventArgs e) { _kind = (string)((Button)sender).Tag; UpdateTabs(); _ = Search(); }
    void Source_Click(object sender, RoutedEventArgs e) { _curse = (string)((Button)sender).Tag == "cf"; UpdateTabs(); _ = Search(); }
    void Search_Click(object sender, RoutedEventArgs e) => _ = Search();
    void Search_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) _ = Search(); }

    async Task Search()
    {
        var id = ++_searchId;
        var s = AppSettings.Current;
        var kind = _kind;
        var curse = _curse && !Packs;
        List.ItemsSource = null;

        if (kind == "mod" && s.Loader == "vanilla")
        {
            Info.Text = Loc.T("Для Vanilla моды не работают. Выбери Fabric, Quilt, Forge или NeoForge на главной странице");
            return;
        }
        if (kind == "mod" && string.IsNullOrEmpty(s.LastVersion))
        {
            Info.Text = Loc.T("Сначала выбери версию игры на главной странице");
            return;
        }

        Info.Text = Loc.T("Загрузка...");
        try
        {
            List<ModHit> hits;
            if (curse) hits = await CurseForge.SearchAsync(SearchBox.Text, s.LastVersion, s.Loader, kind);
            else if (kind is "resourcepack" or "shader") hits = await Modrinth.SearchContentAsync(SearchBox.Text, s.LastVersion, kind);
            else hits = await Modrinth.SearchAsync(SearchBox.Text, s.LastVersion, s.Loader, kind == "modpack");

            var installed = kind == "mod" && !curse ? await ModStore.InstalledAsync() : new Dictionary<string, string>();
            foreach (var h in hits)
            {
                h.IsPack = kind == "modpack";
                h.Kind = kind;
                if (h.IsPack) h.IsInstalled = !string.IsNullOrEmpty(s.ActivePack) && h.Slug == s.ActivePack;
                else
                {
                    var path = installed.TryGetValue(h.ProjectId, out var p) ? p : ContentStore.Find(kind, h.ProjectId);
                    if (path != null) { h.IsInstalled = true; h.InstalledPath = path; }
                }
            }
            if (id != _searchId) return;   // пока искали, открыли другую вкладку
            List.ItemsSource = hits;
            Info.Text = hits.Count == 0 ? Loc.T("Ничего не найдено") : "";
        }
        catch (Exception ex) { if (id == _searchId) Info.Text = ex.Message; }
    }

    async void Download_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not ModHit m) return;
        var s = AppSettings.Current;
        var curse = m.ProjectId.StartsWith("cf-", StringComparison.Ordinal);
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
                return;
            }

            if (curse) m.InstalledPath = await CurseForge.InstallAsync(m.ProjectId, s.LastVersion, s.Loader, m.Kind);
            else if (m.Kind == "mod")
            {
                var before = await ModStore.InstalledAsync();
                await Modrinth.InstallAsync(m.ProjectId, s.LastVersion, s.Loader, ModStore.StoreDir, new HashSet<string>(before.Keys));
                var after = await ModStore.InstalledAsync();
                if (after.TryGetValue(m.ProjectId, out var path)) m.InstalledPath = path;
            }
            else
            {
                m.InstalledPath = await Modrinth.InstallContentAsync(m.ProjectId, s.LastVersion, m.Kind);
                ContentStore.Remember(m.Kind, m.ProjectId, m.InstalledPath);
            }
            m.IsInstalled = true;

            var hint = m.Kind switch
            {
                "resourcepack" => "Включи в игре: Настройки → Пакеты ресурсов",
                "shader" => await EnsureIrisAsync(),
                _ => m.Title
            };
            Notifier.Show("Установлено: " + m.Title, hint, m.IconUrl);
        }
        catch (Exception ex)
        {
            Info.Text = "";
            Notifier.Show("Не удалось скачать", $"{m.Title}: {ex.Message}", m.IconUrl);
        }
        finally { m.Busy = false; }
    }

    /// Шейдерам нужен мод Iris. Для Fabric и Quilt ставим его сами.
    static async Task<string> EnsureIrisAsync()
    {
        var s = AppSettings.Current;
        if (s.Loader is not ("fabric" or "quilt")) return "Для шейдеров выбери Fabric на главной странице и скачай шейдер ещё раз";
        try
        {
            var dir = ModStore.StoreDir;
            var has = Directory.Exists(dir) && Directory.EnumerateFiles(dir, "*.jar").Any(f => Path.GetFileName(f).StartsWith("iris", StringComparison.OrdinalIgnoreCase));
            if (!has)
            {
                var installed = await ModStore.InstalledAsync();
                await Modrinth.InstallAsync("iris", s.LastVersion, s.Loader, dir, new HashSet<string>(installed.Keys));
            }
            return "Iris установлен. Включи в игре: Настройки → Графика → Шейдеры";
        }
        catch (Exception ex) { return "Iris не установился: " + ex.Message; }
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
                UpdateTabs();
            }
            else
            {
                ContentStore.Delete(m.Kind, m.ProjectId);
                if (File.Exists(m.InstalledPath)) File.Delete(m.InstalledPath);
            }
            m.IsInstalled = false;
            Notifier.Show("Удалено", m.Title, m.IconUrl);
        }
        catch (Exception ex) { Notifier.Show("Не удалось удалить", $"{m.Title}: {ex.Message}", m.IconUrl); }
    }
}
