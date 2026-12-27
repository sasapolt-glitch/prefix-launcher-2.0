using System.Windows;

namespace PrefixLauncher.Services;

/// Обновление лаунчера из релизов GitHub: проверка при запуске и красивое окно с выбором.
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

    /// Показывает окно обновления. Для установленной версии кнопка «Обновить» сама скачивает и ставит новую.
    public static Task PromptAndInstallAsync(Window owner, UpdateInfo u)
    {
        var dlg = new UpdateDialog(u, IsInstalled);
        if (owner != null) dlg.Owner = owner;
        dlg.ShowDialog();
        return Task.CompletedTask;
    }
}
