using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PrefixLauncher.Services;

namespace PrefixLauncher;

/// Красивое окно обновления: что нового, кнопки «Обновить» и «Позже», полоса прогресса при скачивании.
public partial class UpdateDialog : Window
{
    readonly UpdateInfo _u;
    readonly bool _installed;
    bool _busy;

    public UpdateDialog(UpdateInfo u, bool installed)
    {
        InitializeComponent();
        _u = u;
        _installed = installed;

        TitleText.Text = "Доступно обновление";
        SubText.Text = installed
            ? "Скачаем новую версию и перезапустим лаунчер."
            : "Это портативная копия: новую версию нужно скачать вручную.";
        VersionText.Text = $"{UpdateCore.Current}   →   {u.Version}";
        NotesText.Text = string.IsNullOrWhiteSpace(u.Notes) ? "Улучшения и исправления." : u.Notes;
        OkBtn.Content = installed ? "Обновить" : "Открыть страницу";

        MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed && !_busy) { try { DragMove(); } catch { } }
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape && !_busy) Close(); };
    }

    void Later_Click(object sender, RoutedEventArgs e) => Close();

    void ClipRound(object sender, SizeChangedEventArgs e) =>
        ((UIElement)sender).Clip = new RectangleGeometry(new Rect(e.NewSize), 21, 21);

    async void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (!_installed)
        {
            if (_u.PageUrl.StartsWith("https://github.com/", StringComparison.Ordinal))
                Process.Start(new ProcessStartInfo(_u.PageUrl) { UseShellExecute = true });
            Close();
            return;
        }

        _busy = true;
        ButtonsPanel.Visibility = Visibility.Collapsed;
        ProgressPanel.Visibility = Visibility.Visible;
        Bar.Visibility = Visibility.Visible;
        Bar.Value = 0;
        PercentText.Text = "0%";
        StatusText.Foreground = (Brush)FindResource("TextBrush");
        StatusText.Text = "Скачиваю обновление...";

        try
        {
            var file = Path.Combine(Path.GetTempPath(), $"PrefixLauncher-Setup-{_u.Version}.exe");
            var progress = new Progress<double>(p =>
            {
                Bar.Value = p * 100;
                PercentText.Text = $"{(int)(p * 100)}%";
            });
            await UpdateCore.DownloadAsync(_u, file, progress);

            Bar.Value = 100;
            PercentText.Text = "100%";
            StatusText.Text = "Устанавливаю, лаунчер перезапустится...";
            await Task.Delay(400);

            // Установщик сам закроет лаунчер и после обновления запустит его снова
            Process.Start(new ProcessStartInfo(file, "/SILENT /SUPPRESSMSGBOXES /SP- /CLOSEAPPLICATIONS") { UseShellExecute = true });
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            _busy = false;
            Bar.Visibility = Visibility.Collapsed;
            PercentText.Text = "";
            StatusText.Foreground = new SolidColorBrush(Color.FromRgb(248, 113, 113));
            StatusText.Text = "Не удалось обновиться: " + ex.Message;
            OkBtn.Content = "Повторить";
            ButtonsPanel.Visibility = Visibility.Visible;
        }
    }
}
