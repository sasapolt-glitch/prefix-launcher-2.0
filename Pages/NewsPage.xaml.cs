using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class NewsPage : UserControl
{
    string _url = "";
    int _req;

    public NewsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await Load();
    }

    async Task Load()
    {
        Info.Text = "Загрузка...";
        try
        {
            var list = await MinecraftNews.LoadAsync();
            List.ItemsSource = list;
            Info.Text = list.Count == 0 ? "Ничего не найдено" : "Список изменений на английском, как его публикует Mojang";
            if (list.Count > 0) List.SelectedIndex = 0;
        }
        catch (Exception ex) { Info.Text = "Нет связи с сервером Mojang: " + ex.Message; }
    }

    async void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (List.SelectedItem is not NewsEntry item) return;
        DetailTitle.Text = item.Title;
        Body.Text = "Загрузка...";
        _url = item.Url;
        var id = ++_req;
        var text = await MinecraftNews.LoadBodyAsync(item);
        if (id != _req) return;
        Body.Text = text;
    }

    void Open_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(_url)) return;
        Process.Start(new ProcessStartInfo(_url) { UseShellExecute = true });
    }
}
