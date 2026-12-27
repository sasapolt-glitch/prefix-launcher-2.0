using System.Diagnostics;
using System.Windows;

namespace PrefixLauncher.Services;

/// Обновление лаунчера из релизов GitHub: проверка при запуске, вопрос, скачивание и тихая установка.
public static class Updater
{
    public static Version Current => UpdateCore.Current;

    /// Установленная версия имеет деинсталлятор от Inno Setup, портативная копия его не имеет.
    public static bool IsInstalled => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    /// Вызывается при запуске лаунчера.
    public static async Task CheckAndPromptAsync(Window owner)
    {
        if (!AppSettings.Current.AutoUpdate || LaunchController.Running) return;
        try
        {
            var u = await UpdateCore.CheckAsync();
            if (u != null) await PromptAndInstallAsync(owner, u);
        }
        catch { /* нет сети или лимит GitHub: при запуске просто пропускаем */ }
    }

    public static async Task PromptAndInstallAsync(Window owner, UpdateInfo u)
    {
        var notes = string.IsNullOrWhiteSpace(u.Notes) ? "" : "\n\nЧто нового:\n" + u.Notes;

        if (!IsInstalled)
        {
            // Портативная копия: установщик поставил бы вторую копию рядом, поэтому просто открываем страницу загрузки
            var open = MessageBox.Show(owner,
                $"Доступна новая версия {u.Version} (у тебя {Current}).\nЭто портативная копия лаунчера. Открыть страницу загрузки?" + notes,
                "Обновление Prefix Launcher", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (open == MessageBoxResult.Yes && u.PageUrl.StartsWith("https://github.com/", StringComparison.Ordinal))
                Process.Start(new ProcessStartInfo(u.PageUrl) { UseShellExecute = true });
            return;
        }

        var ask = MessageBox.Show(owner,
            $"Доступна новая версия {u.Version} (у тебя {Current}).\nОбновить сейчас? Лаунчер перезапустится." + notes,
            "Обновление Prefix Launcher", MessageBoxButton.YesNo, MessageBoxImage.Information);
        if (ask != MessageBoxResult.Yes) return;

        try
        {
            Notifier.Show("Обновление", "Скачиваю новую версию...", null);
            var file = Path.Combine(Path.GetTempPath(), $"PrefixLauncher-Setup-{u.Version}.exe");
            await UpdateCore.DownloadAsync(u, file);

            // Установщик закроет лаунчер сам и после обновления запустит его снова (запись в [Run] у установщика)
            Process.Start(new ProcessStartInfo(file, "/SILENT /SUPPRESSMSGBOXES /SP- /CLOSEAPPLICATIONS") { UseShellExecute = true });
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            MessageBox.Show(owner, "Не удалось обновиться: " + ex.Message, "Обновление Prefix Launcher",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
