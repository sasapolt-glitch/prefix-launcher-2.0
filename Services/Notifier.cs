using System.Windows;

namespace PrefixLauncher.Services;

/// Всплывающие уведомления внутри лаунчера (с картинкой).
public static class Notifier
{
    public static event Action<string, string, string?>? Shown;

    public static void Show(string title, string text, string? iconUrl = null) =>
        Application.Current?.Dispatcher.Invoke(() => Shown?.Invoke(title, text, iconUrl));
}
