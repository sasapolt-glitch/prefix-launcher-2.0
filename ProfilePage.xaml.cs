using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class ProfilePage : UserControl
{
    bool _loading;

    public ProfilePage()
    {
        InitializeComponent();
        Refresh();
        NameBox.Text = "";
    }

    void Refresh()
    {
        _loading = true;
        var s = AppSettings.Current;
        AccList.ItemsSource = null;
        AccList.ItemsSource = s.Accounts;
        AccList.SelectedIndex = s.SelectedAccount;
        Info.Text = s.Accounts.Count == 0 ? "Аккаунтов пока нет. Добавь Microsoft или офлайн." : "Выбери аккаунт, с которым запускать игру.";
        _loading = false;
    }

    async void Microsoft_Click(object sender, RoutedEventArgs e)
    {
        Info.Text = "Открываю вход Microsoft...";
        try
        {
            var acc = await AuthService.LoginMicrosoftAsync();
            var s = AppSettings.Current;
            if (!s.Accounts.Any(a => a.Type == "microsoft" && a.Name == acc.Name)) s.Accounts.Add(acc);
            s.SelectedAccount = s.Accounts.FindIndex(a => a.Type == "microsoft" && a.Name == acc.Name);
            s.Save();
            Refresh();
            Info.Text = $"Вход выполнен: {acc.Name}";
        }
        catch (Exception ex) { Info.Text = "Не удалось войти: " + ex.Message; }
    }

    void Offline_Click(object sender, RoutedEventArgs e)
    {
        var name = NameBox.Text.Trim();
        if (!Regex.IsMatch(name, "^[A-Za-z0-9_]{3,16}$")) { Info.Text = "Ник: 3–16 символов, латиница, цифры и _"; return; }
        var s = AppSettings.Current;
        s.Accounts.Add(new Account { Type = "offline", Name = name });
        s.SelectedAccount = s.Accounts.Count - 1;
        s.Save();
        NameBox.Text = "";
        Refresh();
    }

    void AccList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || AccList.SelectedIndex < 0) return;
        AppSettings.Current.SelectedAccount = AccList.SelectedIndex;
        AppSettings.Current.Save();
    }

    void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not Account acc) return;
        var s = AppSettings.Current;
        s.Accounts.Remove(acc);
        s.SelectedAccount = s.Accounts.Count > 0 ? 0 : -1;
        s.Save();
        Refresh();
    }
}
