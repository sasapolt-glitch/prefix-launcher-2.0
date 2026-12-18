using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class PlayPage : UserControl
{
    static readonly (string Label, string Key)[] LoaderList =
    {
        ("Vanilla", "vanilla"), ("Fabric", "fabric"), ("Quilt", "quilt"), ("Forge", "forge"), ("NeoForge", "neoforge")
    };

    bool _loading = true;
    readonly ObservableCollection<ServerVm> _servers = new();

    public PlayPage()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            LaunchController.Changed += Refresh;
            Refresh();
            LoadServers();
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

    // ---------- серверы ----------

    void LoadServers()
    {
        _servers.Clear();
        foreach (var e in AppSettings.Current.Servers) _servers.Add(new ServerVm(e));
        ServerList.ItemsSource = _servers;
        ServersHint.Visibility = _servers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _ = PingAll();
    }

    async Task PingAll()
    {
        await Task.WhenAll(_servers.ToList().Select(PingOne));
    }

    static async Task PingOne(ServerVm v)
    {
        v.Checking();
        v.Apply(await ServerPinger.PingAsync(v.Address));
    }

    void RefreshServers_Click(object sender, RoutedEventArgs e) => _ = PingAll();

    void ToggleAdd_Click(object sender, RoutedEventArgs e)
    {
        AddPanel.Visibility = AddPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
        if (AddPanel.Visibility == Visibility.Visible) SrvName.Focus();
    }

    void SrvAddr_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) AddServer_Click(sender, e);
    }

    void AddServer_Click(object sender, RoutedEventArgs e)
    {
        var address = SrvAddr.Text.Trim();
        if (address.Length == 0) return;
        var name = SrvName.Text.Trim();
        var entry = new ServerEntry { Name = name.Length == 0 ? address : name, Address = address };

        var s = AppSettings.Current;
        s.Servers.Add(entry);
        s.Save();

        var vm = new ServerVm(entry);
        _servers.Add(vm);
        ServersHint.Visibility = Visibility.Collapsed;
        SrvName.Text = "";
        SrvAddr.Text = "";
        AddPanel.Visibility = Visibility.Collapsed;
        _ = PingOne(vm);
    }

    void Server_Click(object sender, MouseButtonEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not ServerVm v) return;
        _ = LaunchController.PlayAsync(v.Address);
    }

    void DeleteServer_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not ServerVm v) return;
        var s = AppSettings.Current;
        s.Servers.Remove(v.Entry);
        s.Save();
        _servers.Remove(v);
        ServersHint.Visibility = _servers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void LeavePack_Click(object sender, RoutedEventArgs e) => LeaveToManual();
}
