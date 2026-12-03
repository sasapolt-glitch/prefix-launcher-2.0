using System.Windows;

namespace PrefixLauncher.Services;

/// Запуск игры из любого места лаунчера (большая кнопка "Играть" внизу).
public static class LaunchController
{
    public static bool Running { get; private set; }
    public static string Status { get; private set; } = "";
    public static double Progress { get; private set; }
    public static event Action? Changed;

    static void Set(string status, double? progress = null)
    {
        Status = status;
        if (progress != null) Progress = progress.Value;
        Application.Current?.Dispatcher.Invoke(() => Changed?.Invoke());
    }

    public static async Task PlayAsync(string? server = null)
    {
        if (Running) return;
        var s = AppSettings.Current;
        var acc = s.Selected;
        if (acc == null) { Set("Сначала добавь аккаунт во вкладке «Профиль»"); return; }
        if (string.IsNullOrEmpty(s.LastVersion)) { Set("Выбери версию игры на главной странице"); return; }

        Running = true;
        Set("Вход в аккаунт...", 0);
        try
        {
            var session = await AuthService.GetSessionAsync(acc);
            var proc = await GameService.LaunchAsync(s.LastVersion, s.Loader, session, (text, pct) => Set(text, pct), server);
            Set(GameService.LastNote == null ? "Игра запущена" : "Игра запущена. " + GameService.LastNote, 100);
            await Task.Run(() => proc.WaitForExit());
            Set("Игра закрыта", 0);
        }
        catch (Exception ex) { Set("Ошибка: " + ex.Message, 0); }
        finally { Running = false; Set(Status); }
    }
}
