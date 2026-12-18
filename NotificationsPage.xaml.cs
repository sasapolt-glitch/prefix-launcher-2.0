using System.Windows;
using System.Windows.Controls;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class NotificationsPage : UserControl
{
    string _msg = "";
    bool _marked;

    public NotificationsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            FriendsService.Changed += Render;
            Render();
            await FriendsService.RefreshAsync();
            // всё, кроме неотвеченных заявок, считаем прочитанным при открытии вкладки
            if (!_marked && FriendsService.Notifications.Any(n => !n.Read && n.Type != "friend_request"))
            {
                _marked = true;
                try { await FriendsService.MarkAllReadAsync(); } catch { }
            }
        };
        Unloaded += (_, _) => FriendsService.Changed -= Render;
    }

    void Render()
    {
        List.ItemsSource = FriendsService.Notifications.Select(n => new NotifVm(n)).ToList();
        if (!FriendsService.Connected && FriendsService.LastError != "") Info.Text = FriendsService.LastError;
        else if (_msg != "") Info.Text = _msg;
        else Info.Text = FriendsService.Notifications.Count == 0 ? "Пока ничего нового" : "";
    }

    async Task Run(object sender, Func<NotifVm, Task> action)
    {
        if (((FrameworkElement)sender).DataContext is not NotifVm v) return;
        try { _msg = ""; await action(v); }
        catch (Exception ex) { _msg = ex.Message; }
        Render();
    }

    void Accept_Click(object sender, RoutedEventArgs e) => _ = Run(sender, v => FriendsService.RespondAsync(v.Dto.Id, true));
    void Decline_Click(object sender, RoutedEventArgs e) => _ = Run(sender, v => FriendsService.RespondAsync(v.Dto.Id, false));
    void Delete_Click(object sender, RoutedEventArgs e) => _ = Run(sender, v => FriendsService.DeleteNotificationAsync(v.Dto.Id));
}
