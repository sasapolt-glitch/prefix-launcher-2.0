using System.Windows;
using System.Windows.Controls;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class PlayPage : UserControl
{
    public PlayPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await Init();
    }

    async Task Init()
    {
        var s = AppSettings.Current;
        LoaderBox.ItemsSource = new[] { "Vanilla", "Fabric" };
        LoaderBox.SelectedItem = s.Loader == "fabric" ? "Fabric" : "Vanilla";

        var acc = s.Selected;
        AccLabel.Text = acc == null ? "Аккаунт не выбран — добавь его во вкладке «Профиль»" : $"{acc.Name} • {acc.Label}";

        try
        {
            Status.Text = "Загрузка списка версий...";
            var v = await GameService.GetVersionsAsync();
            VersionBox.ItemsSource = v;
            VersionBox.SelectedItem = v.Contains(s.LastVersion) ? s.LastVersion : v.FirstOrDefault();
            Status.Text = "";
        }
        catch (Exception ex) { Status.Text = "Не удалось получить версии (нет сети?): " + ex.Message; }
    }

    async void Play_Click(object sender, RoutedEventArgs e)
    {
        var s = AppSettings.Current;
        var acc = s.Selected;
        if (acc == null) { Status.Text = "Сначала добавь аккаунт во вкладке «Профиль»"; return; }
        if (VersionBox.SelectedItem is not string ver) { Status.Text = "Выбери версию игры"; return; }

        var loader = (string?)LoaderBox.SelectedItem == "Fabric" ? "fabric" : "vanilla";
        s.LastVersion = ver; s.Loader = loader; s.Save();

        PlayBtn.IsEnabled = false;
        try
        {
            Status.Text = "Вход в аккаунт...";
            var session = await AuthService.GetSessionAsync(acc);
            var proc = await GameService.LaunchAsync(ver, loader, session,
                (text, pct) => Dispatcher.Invoke(() => { Status.Text = text; Bar.Value = pct; }));
            Status.Text = "Игра запущена";
            Bar.Value = 100;
            await Task.Run(() => proc.WaitForExit());
            Status.Text = "Игра закрыта";
            Bar.Value = 0;
        }
        catch (Exception ex) { Status.Text = "Ошибка: " + ex.Message; }
        finally { PlayBtn.IsEnabled = true; }
    }
}
