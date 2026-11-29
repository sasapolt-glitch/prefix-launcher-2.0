using System.Windows;
using System.Windows.Controls;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class NewsPage : UserControl
{
    public Visibility AdminVisibility => AppSettings.Current.AuthRole == "admin" ? Visibility.Visible : Visibility.Collapsed;

    public NewsPage()
    {
        DataContext = this;
        InitializeComponent();
        Loaded += async (_, _) => await Load();
    }

    async Task Load()
    {
        Info.Text = "Загрузка...";
        try
        {
            var news = await ApiService.NewsAsync();
            List.ItemsSource = news;
            Info.Text = news.Count == 0 ? "Пока новостей нет" : "";
        }
        catch (Exception ex) { Info.Text = ex.Message; }
    }

    async void Publish_Click(object sender, RoutedEventArgs e)
    {
        var title = TitleBox.Text.Trim(); var text = BodyBox.Text.Trim();
        if (title.Length == 0 || text.Length == 0) { Info.Text = "Заполни заголовок и текст"; return; }
        try
        {
            await ApiService.PostNewsAsync(title, text);
            TitleBox.Text = ""; BodyBox.Text = "";
            await Load();
        }
        catch (Exception ex) { Info.Text = ex.Message; }
    }

    async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not NewsItem item) return;
        try { await ApiService.DeleteNewsAsync(item.Id); await Load(); }
        catch (Exception ex) { Info.Text = ex.Message; }
    }
}
