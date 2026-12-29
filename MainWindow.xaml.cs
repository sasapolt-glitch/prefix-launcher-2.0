using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using PrefixLauncher.Pages;
using PrefixLauncher.Services;

namespace PrefixLauncher;

public record NavItem(string Icon, string Title, Func<UserControl>? Page, Action? Act);

public partial class MainWindow : Window
{
    RadioButton? _active;
    Button? _playBtn;
    RadioButton? _notifBtn;
    int _navId;

    public MainWindow()
    {
        InitializeComponent();
        BuildNav();
        ApplyLayout();
        Ui.Attach(this);
        LaunchController.Changed += OnLaunchChanged;
        Notifier.Shown += ShowToast;
        FriendsService.Changed += UpdateBadge;
        FriendsService.Start();
        Closed += (_, _) =>
        {
            LaunchController.Changed -= OnLaunchChanged; Notifier.Shown -= ShowToast;
            FriendsService.Changed -= UpdateBadge; FriendsService.Stop();
        };
        _ = Navigate(new PlayPage());
        Loaded += async (_, _) => { await Task.Delay(2000); await Updater.CheckAndPromptAsync(this); };
    }

    /// Готовые расположения кнопок: снизу, сверху, боковая панель, компактное.
    public void ApplyLayout()
    {
        var layout = AppSettings.Current.Layout;
        var rows = Shell.RowDefinitions;
        var left = layout == "left";

        rows[1].Height = new GridLength(1, GridUnitType.Star);
        rows[2].Height = new GridLength(112);
        foreach (FrameworkElement el in new FrameworkElement[] { Host, Toasts })
        {
            Grid.SetRow(el, 1); Grid.SetColumn(el, 0); Grid.SetColumnSpan(el, 2);
        }
        Grid.SetRow(Dock, 2); Grid.SetColumn(Dock, 0); Grid.SetColumnSpan(Dock, 2);
        Dock.Orientation = Orientation.Horizontal;
        Dock.LayoutTransform = Transform.Identity;
        Dock.Margin = new Thickness(0);

        if (layout == "top")
        {
            rows[1].Height = new GridLength(100);
            rows[2].Height = new GridLength(1, GridUnitType.Star);
            Grid.SetRow(Dock, 1);
            Grid.SetRow(Host, 2);
            Grid.SetRow(Toasts, 2);
        }
        else if (left)
        {
            rows[2].Height = new GridLength(0);
            Grid.SetRow(Dock, 1);
            Grid.SetColumnSpan(Dock, 1);
            Grid.SetColumn(Host, 1); Grid.SetColumnSpan(Host, 1);
            Grid.SetColumn(Toasts, 1); Grid.SetColumnSpan(Toasts, 1);
            Dock.Orientation = Orientation.Vertical;
            Dock.LayoutTransform = new ScaleTransform(0.82, 0.82);
            Dock.Margin = new Thickness(10, 0, 0, 0);
        }
        else if (layout == "compact")
        {
            rows[2].Height = new GridLength(80);
            Dock.LayoutTransform = new ScaleTransform(0.72, 0.72);
        }

        foreach (FrameworkElement child in Dock.Children)
        {
            if (child == _playBtn) { child.Width = left ? 110 : 230; child.Margin = left ? new Thickness(0, 6, 0, 6) : new Thickness(14, 0, 14, 0); }
            else child.Margin = left ? new Thickness(6, 3, 6, 3) : new Thickness(6, 0, 6, 0);
        }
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
            new("👥", "Друзья", () => new FriendsPage(), null),
            new("", "", null, null), // место для кнопки "Играть"
            new("🔔", "Уведомления", () => new NotificationsPage(), null),
            new("📰", "Новости", () => new NewsPage(), null),
            new("⚙", "Настройки", () => new SettingsPage(), null),
        };
        for (int i = 0; i < dock.Length; i++)
        {
            if (dock[i].Page == null && dock[i].Act == null) { AddPlay(i); continue; }
            var rb = AddNav(Dock, "DockButton", dock[i], i, fromTop: false);
            if (dock[i].Title == "Уведомления") { _notifBtn = rb; _notifItem = dock[i]; }
        }
    }

    NavItem? _notifItem;

    // Число непрочитанного на значке колокольчика
    void UpdateBadge()
    {
        if (_notifBtn == null || _notifItem == null) return;
        var n = FriendsService.Badge;
        _notifBtn.DataContext = _notifItem with { Icon = n > 0 ? $"🔔 {n}" : "🔔", Title = Loc.T(_notifItem.Title) };
    }

    RadioButton AddNav(Panel target, string style, NavItem it, int index, bool fromTop)
    {
        var rb = new RadioButton
        {
            Style = (Style)FindResource(style),
            DataContext = it with { Title = Loc.T(it.Title) },
            GroupName = "nav",
            Opacity = 0,
            RenderTransform = new TranslateTransform(0, fromTop ? -20 : 30)
        };
        rb.Click += (_, _) => OnNav(rb, it);
        target.Children.Add(rb);
        Reveal(rb, index);
        return rb;
    }

    void AddPlay(int index)
    {
        _playBtn = new Button
        {
            Content = Loc.T("Играть"),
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
        e.Handled = true; // не даём родителю начать перетаскивание окна
        if (_active != null) { _active.IsChecked = false; _active = null; }
        if (Host.Content is not PlayPage) _ = Navigate(new PlayPage());
    }

    void OnLaunchChanged()
    {
        if (_playBtn != null) _playBtn.IsEnabled = !LaunchController.Running;
    }

    async void ShowToast(string title, string text, string? iconUrl)
    {
        var iconBox = new Border
        {
            Width = 44, Height = 44, CornerRadius = new CornerRadius(10), ClipToBounds = true,
            Background = new SolidColorBrush(Color.FromRgb(0x1F, 0x18, 0x30)), Margin = new Thickness(0, 0, 12, 0)
        };
        void Fallback() => iconBox.Child = new TextBlock
        {
            Text = "🧩", FontFamily = new FontFamily("Segoe UI Emoji"), FontSize = 22,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };

        if (string.IsNullOrEmpty(iconUrl)) Fallback();
        else
        {
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit();
                bi.UriSource = new Uri(iconUrl);
                bi.DownloadFailed += (_, _) => Fallback();
                bi.DecodeFailed += (_, _) => Fallback();
                bi.EndInit();
                iconBox.Child = new Image { Source = bi, Stretch = Stretch.UniformToFill };
            }
            catch { Fallback(); }
        }

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 14, Foreground = (Brush)FindResource("TextBrush") });
        stack.Children.Add(new TextBlock
        {
            Text = text, FontSize = 12, Foreground = (Brush)FindResource("MutedBrush"),
            TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 290
        });
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(iconBox);
        row.Children.Add(stack);

        var card = new Border
        {
            CornerRadius = new CornerRadius(14), Background = (Brush)FindResource("CardBrush"),
            BorderThickness = new Thickness(1), Padding = new Thickness(12), Margin = new Thickness(0, 0, 0, 10),
            MinWidth = 300, Child = row, Opacity = 0, RenderTransform = new TranslateTransform(60, 0),
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 0, Opacity = 0.6 }
        };
        card.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        Toasts.Children.Add(card);

        card.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(250)));
        ((TranslateTransform)card.RenderTransform).BeginAnimation(TranslateTransform.XProperty,
            new DoubleAnimation(60, 0, TimeSpan.FromMilliseconds(350)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });

        await Task.Delay(4500);
        var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(300));
        fade.Completed += (_, _) => Toasts.Children.Remove(card);
        card.BeginAnimation(OpacityProperty, fade);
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

    // Свечение не должно вылезать за скруглённые углы окна (ClipToBounds обрезает только прямоугольником)
    void ClipRound(object sender, SizeChangedEventArgs e)
    {
        ((UIElement)sender).Clip = new System.Windows.Media.RectangleGeometry(new Rect(e.NewSize), 21, 21);
    }
}
