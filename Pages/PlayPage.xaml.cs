using System.Windows;
using System.Windows.Controls;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class PlayPage : UserControl
{
    static readonly (string Label, string Key)[] LoaderList =
    {
        ("Vanilla", "vanilla"), ("Fabric", "fabric"), ("Quilt", "quilt"), ("Forge", "forge"), ("NeoForge", "neoforge")
    };

    bool _loading = true;

    public PlayPage()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            LaunchController.Changed += Refresh;
            Refresh();
            await Init();
        };
        Unloaded += (_, _) => LaunchController.Changed -= Refresh;
    }

    void Refresh()
    {
        Status.Text = LaunchController.Status;
        Bar.Value = LaunchController.Progress;

        var key = AppSettings.Current.Loader;
        var label = LoaderList.FirstOrDefault(l => l.Key == key).Label;
        if (label != null && !Equals(LoaderBox.SelectedItem, label) && LoaderBox.ItemsSource != null)
        {
            var was = _loading;
            _loading = true;
            LoaderBox.SelectedItem = label;
            _loading = was;
        }
    }

    void UpdatePackRow()
    {
        var pack = AppSettings.Current.ActivePack;
        PackRow.Visibility = string.IsNullOrEmpty(pack) ? Visibility.Collapsed : Visibility.Visible;
        PackLabel.Text = $"Сборка: {pack}";
    }

    async Task Init()
    {
        var s = AppSettings.Current;
        _loading = true;
        LoaderBox.ItemsSource = LoaderList.Select(l => l.Label).ToList();
        LoaderBox.SelectedItem = LoaderList.FirstOrDefault(l => l.Key == s.Loader).Label ?? "Vanilla";
        UpdatePackRow();

        var acc = s.Selected;
        AccLabel.Text = acc == null
            ? "Аккаунт не выбран — добавь его в «Профиль» (вверху справа)"
            : $"{acc.Name} • {acc.Label}";

        try
        {
            if (string.IsNullOrEmpty(LaunchController.Status)) Status.Text = "Загрузка списка версий...";
            var list = (await GameService.GetVersionsAsync()).ToList();
            if (!string.IsNullOrEmpty(s.LastVersion) && !list.Contains(s.LastVersion)) list.Insert(0, s.LastVersion);
            VersionBox.ItemsSource = list;
            VersionBox.SelectedItem = list.Contains(s.LastVersion) ? s.LastVersion : list.FirstOrDefault();
            if (!LaunchController.Running && Status.Text.StartsWith("Загрузка списка")) Status.Text = "";
        }
        catch (Exception ex) { Status.Text = "Не удалось получить версии (нет сети?): " + ex.Message; }

        if (VersionBox.SelectedItem is string sel) s.LastVersion = sel;
        s.Save();
        _loading = false;
    }

    void LeaveToManual()
    {
        var s = AppSettings.Current;
        if (string.IsNullOrEmpty(s.ActivePack)) return;
        s.ActivePack = "";
        s.Save();
        UpdatePackRow();
    }

    void Version_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || VersionBox.SelectedItem is not string v) return;
        AppSettings.Current.LastVersion = v;
        AppSettings.Current.Save();
        LeaveToManual();
    }

    void Loader_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LoaderBox.SelectedItem is not string label) return;
        AppSettings.Current.Loader = LoaderList.First(l => l.Label == label).Key;
        AppSettings.Current.Save();
        LeaveToManual();
    }

    void LeavePack_Click(object sender, RoutedEventArgs e) => LeaveToManual();
}
