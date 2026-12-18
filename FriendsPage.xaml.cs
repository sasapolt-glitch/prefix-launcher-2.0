using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class FriendsPage : UserControl
{
    string _msg = "";

    public FriendsPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            FriendsService.Changed += Render;
            Render();
            _ = FriendsService.RefreshAsync();
        };
        Unloaded += (_, _) => FriendsService.Changed -= Render;
    }

    void UpdateOffline()
    {
        var on = AppSettings.Current.AllowOfflineFriends;
        OfflineBtn.Content = on ? "Друзья без Microsoft: включено" : "Друзья без Microsoft: выключено";
        OfflineHint.Text = on ? "В твой открытый мир зайдёт друг с любым ником" : "";
    }

    void Offline_Click(object sender, RoutedEventArgs e)
    {
        var s = AppSettings.Current;
        s.AllowOfflineFriends = !s.AllowOfflineFriends;
        s.Save();
        FriendsService.WriteModFile();
        UpdateOffline();
        _msg = s.AllowOfflineFriends
            ? "Включено. Закрой мир для сети и открой заново, если он уже был открыт. Скины друзей без лицензии не загрузятся."
            : "Выключено: заходить смогут только игроки с Microsoft-аккаунтом.";
        Render();
    }

    void Render()
    {
        UpdateOffline();
        MyCode.Text = string.IsNullOrEmpty(FriendsService.MyCode) ? "получаю ID..." : FriendsService.MyCode;
        List.ItemsSource = FriendsService.Friends.Select(f => new FriendVm(f)).ToList();

        if (!FriendsService.Connected && FriendsService.LastError != "") Info.Text = FriendsService.LastError;
        else if (_msg != "") Info.Text = _msg;
        else Info.Text = FriendsService.Friends.Count == 0 ? "Друзей пока нет. Введи ID друга и отправь заявку." : "";
    }

    // PX-7F3K-92QD можно вводить в любом регистре, с дефисами или без
    static string Normalize(string s)
    {
        var t = Regex.Replace(s.ToUpperInvariant(), "[^A-Z0-9]", "");
        if (t.StartsWith("PX")) t = t[2..];
        return t.Length == 8 ? $"PX-{t[..4]}-{t[4..]}" : s.Trim().ToUpperInvariant();
    }

    void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(FriendsService.MyCode)) return;
        try { Clipboard.SetText(FriendsService.MyCode); _msg = "ID скопирован"; } catch { _msg = "Не удалось скопировать"; }
        Render();
    }

    void CodeBox_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) Add_Click(sender, e); }

    async void Add_Click(object sender, RoutedEventArgs e)
    {
        var raw = CodeBox.Text.Trim();
        if (raw.Length == 0) return;
        AddBtn.IsEnabled = false;
        try
        {
            var friendsNow = await FriendsService.SendRequestAsync(Normalize(raw));
            _msg = friendsNow ? "Вы теперь друзья!" : "Заявка отправлена. Друг увидит её во вкладке «Уведомления».";
            CodeBox.Text = "";
        }
        catch (Exception ex) { _msg = ex.Message; }
        finally { AddBtn.IsEnabled = true; }
        Render();
    }

    void Join_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is FriendVm v) FriendsService.Join(v.Dto);
    }

    async void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not FriendVm v) return;
        try { await FriendsService.RemoveFriendAsync(v.Code); _msg = ""; }
        catch (Exception ex) { _msg = ex.Message; }
        Render();
    }
}
