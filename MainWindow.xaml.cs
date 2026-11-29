using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using PrefixLauncher.Pages;
using PrefixLauncher.Services;

namespace PrefixLauncher;

public record NavItem(string Icon, string Title, Func<UserControl>? Page, Action? Act);

public partial class MainWindow : Window
{
    RadioButton? _active;
    int _navId;

    public MainWindow()
    {
        InitializeComponent();
        var s = AppSettings.Current;
        UserLabel.Text = s.AuthRole == "admin" ? $"{s.AuthName} · админ" : s.AuthName;
        BuildNav();
    }

    void BuildNav()
    {
        var items = new NavItem[]
        {
            new("▶", "Играть", () => new PlayPage(), null),
            new("🧩", "Моды", () => new ModsPage(), null),
            new("👤", "Профиль", () => new ProfilePage(), null),
            new("⚙", "Настройки", () => new SettingsPage(), null),
            new("🎨", "Внешний вид", () => new AppearancePage(), null),
            new("📰", "Новости", () => new NewsPage(), null),
            new("🛒", "Магазин", () => new StubPage("Магазин"), null),
            new("🎁", "Подарки", () => new StubPage("Подарки"), null),
            new("🏆", "Достижения", () => new StubPage("Достижения"), null),
            new("🗄", "Сервера", () => new StubPage("Сервера"), null),
            new("📊", "Статистика", () => new StubPage("Статистика"), null),
            new("📖", "Руководство", () => new StubPage("Руководство"), null),
            new("❓", "Помощь", () => new StubPage("Помощь"), null),
            new("🔄", "Обновления", () => new StubPage("Обновления"), null),
            new("📁", "Папка с игрой", null, OpenGameFolder),
            new("💬", "Discord", null, () => OpenUrl("https://discord.com")), // вставь свою ссылку-приглашение
            new("🔑", "Сменить аккаунт", null, Logout),
            new("🚪", "Выход", null, () => Close()),
        };

        for (int i = 0; i < items.Length; i++)
        {
            var it = items[i];
            var rb = new RadioButton
            {
                Style = (Style)FindResource("NavButton"),
                DataContext = it,
                GroupName = "nav",
                Opacity = 0,
                RenderTransform = new TranslateTransform(-30, 0)
            };
            rb.Click += (_, _) => OnNav(rb, it);
            Nav.Children.Add(rb);

            // каскадное появление кнопок
            var delay = TimeSpan.FromMilliseconds(70 * i);
            rb.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(350)) { BeginTime = delay });
            ((TranslateTransform)rb.RenderTransform).BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(-30, 0, TimeSpan.FromMilliseconds(400)) { BeginTime = delay, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

            if (i == 0) { rb.IsChecked = true; _active = rb; _ = Navigate(it.Page!()); }
        }
    }

    void OnNav(RadioButton rb, NavItem it)
    {
        if (it.Act != null)
        {
            it.Act();
            if (_active != null) _active.IsChecked = true; else rb.IsChecked = false;
            return;
        }
        _active = rb;
        _ = Navigate(it.Page!());
    }

    async Task Navigate(UserControl page)
    {
        var id = ++_navId;
        if (Host.Content != null)
        {
            var tcs = new TaskCompletionSource();
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(140));
            fade.Completed += (_, _) => tcs.TrySetResult();
            Host.BeginAnimation(OpacityProperty, fade);
            HostShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-30, TimeSpan.FromMilliseconds(140)));
            await tcs.Task;
            if (id != _navId) return;
        }

        Host.Content = page;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        HostShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(50, 0, TimeSpan.FromMilliseconds(380)) { EasingFunction = ease });
        Host.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(380)));
    }

    static void OpenGameFolder()
    {
        var dir = AppSettings.Current.GameDir;
        Directory.CreateDirectory(dir);
        Process.Start("explorer.exe", dir);
    }

    static void Logout()
    {
        var s = AppSettings.Current;
        s.Token = ""; s.AuthRole = "";
        s.Save();
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true });
        Application.Current.Shutdown();
    }

    static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    void Drag(object sender, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }
    void Min_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Close_Click(object sender, RoutedEventArgs e) => Close();
}
