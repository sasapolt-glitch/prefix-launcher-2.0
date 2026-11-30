using System.Windows.Controls;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class PlayPage : UserControl
{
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
    }

    async Task Init()
    {
        var s = AppSettings.Current;
        _loading = true;
        LoaderBox.ItemsSource = new[] { "Vanilla", "Fabric" };
        LoaderBox.SelectedItem = s.Loader == "fabric" ? "Fabric" : "Vanilla";

        var acc = s.Selected;
        AccLabel.Text = acc == null
            ? "Аккаунт не выбран — добавь его в «Профиль» (вверху справа)"
            : $"{acc.Name} • {acc.Label}";

        try
        {
            if (string.IsNullOrEmpty(LaunchController.Status)) Status.Text = "Загрузка списка версий...";
            var v = await GameService.GetVersionsAsync();
            VersionBox.ItemsSource = v;
            VersionBox.SelectedItem = v.Contains(s.LastVersion) ? s.LastVersion : v.FirstOrDefault();
            if (!LaunchController.Running && Status.Text.StartsWith("Загрузка списка")) Status.Text = "";
        }
        catch (Exception ex) { Status.Text = "Не удалось получить версии (нет сети?): " + ex.Message; }

        if (VersionBox.SelectedItem is string sel) s.LastVersion = sel;
        s.Save();
        _loading = false;
    }

    void Version_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || VersionBox.SelectedItem is not string v) return;
        AppSettings.Current.LastVersion = v;
        AppSettings.Current.Save();
    }

    void Loader_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LoaderBox.SelectedItem is not string l) return;
        AppSettings.Current.Loader = l == "Fabric" ? "fabric" : "vanilla";
        AppSettings.Current.Save();
    }
}
