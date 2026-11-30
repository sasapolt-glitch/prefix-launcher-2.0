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
    Button? _playBtn;
    int _navId;

    public MainWindow()
    {
        InitializeComponent();
        BuildNav();
        LaunchController.Changed += OnLaunchChanged;
        Closed += (_, _) => LaunchController.Changed -= OnLaunchChanged;
        _ = Navigate(new PlayPage());
    }

    void BuildNav()
    {
        // Верхний правый угол: второстепенное и выход
        var top = new NavItem[]
        {
            new("👤", "Профиль", () => new ProfilePage(), null),
            new("🎨", "Внешний вид", () => new AppearancePage(), null),
            new("📁", "Папка с игрой", null, OpenGameFolder),
            new("🗕", "Свернуть", null, () => WindowState = WindowState.Minimized),
            new("🚪", "Выход", null, () => Close()),
        };
        for (int i = 0; i < top.Length; i++)
            AddNav(TopNav, "TopButton", top[i], i, fromTop: true);

        // Нижний центр: самое важное, "Играть" посередине
        var dock = new NavItem[]
        {
            new("🧩", "Моды", () => new ModsPage(), null),
            new("👕", "Скины", () => new SkinsPage(), null),
            new("", "", null, null), // место для кнопки "Играть"
            new("📰", "Новости", () => new NewsPage(), null),
            new("⚙", "Настройки", () => new SettingsPage(), null),
        };
        for (int i = 0; i < dock.Length; i++)
        {
            if (dock[i].Page == null && dock[i].Act == null) { AddPlay(i); continue; }
            AddNav(Dock, "DockButton", dock[i], i, fromTop: false);
        }
    }

    void AddNav(Panel target, string style, NavItem it, int index, bool fromTop)
    {
        var rb = new RadioButton
        {
            Style = (Style)FindResource(style),
            DataContext = it,
            GroupName = "nav",
            Opacity = 0,
            RenderTransform = new TranslateTransform(0, fromTop ? -20 : 30)
        };
        rb.Click += (_, _) => OnNav(rb, it);
        target.Children.Add(rb);
        Reveal(rb, index);
    }

    void AddPlay(int index)
    {
        _playBtn = new Button
        {
            Content = "Играть",
            Style = (Style)FindResource("PlayButton"),
            Width = 230,
            Height = 76,
            Margin = new Thickness(14, 0, 14, 0),
            Opacity = 0,
            RenderTransform = new TranslateTransform(0, 30)
        };
        _playBtn.Click += Play_Click;
        Dock.Children.Add(_playBtn);
        Reveal(_playBtn, index);
    }

    // Плавное появление кнопок по очереди
    static void Reveal(UIElement el, int index)
    {
        var delay = TimeSpan.FromMilliseconds(70 * index);
        el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(350)) { BeginTime = delay });
        ((TranslateTransform)el.RenderTransform).BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(((TranslateTransform)el.RenderTransform).Y, 0, TimeSpan.FromMilliseconds(420))
            { BeginTime = delay, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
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

    void Play_Click(object sender, RoutedEventArgs e)
    {
        if (_active != null) { _active.IsChecked = false; _active = null; }
        if (Host.Content is not PlayPage) _ = Navigate(new PlayPage());
        _ = LaunchController.PlayAsync();
    }

    void Logo_Click(object sender, MouseButtonEventArgs e)
    {
        if (_active != null) { _active.IsChecked = false; _active = null; }
        if (Host.Content is not PlayPage) _ = Navigate(new PlayPage());
    }

    void OnLaunchChanged()
    {
        if (_playBtn != null) _playBtn.IsEnabled = !LaunchController.Running;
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

    void Drag(object sender, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }
}
