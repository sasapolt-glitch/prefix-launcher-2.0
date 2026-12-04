using System.Diagnostics;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Windows;

namespace PrefixLauncher.Services;

/// <summary>Проверяет последний релиз на GitHub и ставит обновление поверх текущей версии.</summary>
public static class Updater
{
    // ВАЖНО: замени на свой репозиторий в формате "ник/репозиторий"
    public const string Repo = "sasapolt-glitch/prefix-launcher2.0";

    const string AssetName = "PrefixLauncher-Setup.exe";

    static readonly HttpClient Http = CreateHttp();

    static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("PrefixLauncher");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    public static Version Current
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
            return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
        }
    }

    public static async Task<(Version Version, string Url)?> CheckAsync()
    {
        if (Repo.Contains("OWNER")) return null; // репозиторий ещё не указан
        using var resp = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
        if (!resp.IsSuccessStatusCode) return null;

        using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString()?.TrimStart('v', 'V') ?? "";
        var dash = tag.IndexOf('-');
        if (dash >= 0) tag = tag[..dash];
        if (!Version.TryParse(tag, out var latest)) return null;
        latest = new Version(latest.Major, latest.Minor, Math.Max(latest.Build, 0));
        if (latest <= Current) return null;

        foreach (var a in root.GetProperty("assets").EnumerateArray())
            if (a.GetProperty("name").GetString() == AssetName)
                return (latest, a.GetProperty("browser_download_url").GetString()!);
        return null;
    }

    /// <summary>Вызывается при запуске: тихо проверяет, спрашивает и обновляет.</summary>
    public static async Task CheckAndPromptAsync(Window owner)
    {
        try
        {
            var found = await CheckAsync();
            if (found is null) return;
            var (version, url) = found.Value;

            var ask = MessageBox.Show(owner,
                $"Доступна новая версия {version} (у тебя {Current}).\nОбновить сейчас? Лаунчер перезапустится.",
                "Обновление Prefix Launcher", MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (ask != MessageBoxResult.Yes) return;

            Notifier.Show("Обновление", "Скачиваю новую версию...", null);
            var file = Path.Combine(Path.GetTempPath(), $"PrefixLauncher-Setup-{version}.exe");
            await using (var net = await Http.GetStreamAsync(url))
            await using (var fs = File.Create(file))
                await net.CopyToAsync(fs);

            Process.Start(new ProcessStartInfo(file, "/SILENT /SUPPRESSMSGBOXES /CLOSEAPPLICATIONS") { UseShellExecute = true });
            Application.Current.Shutdown();
        }
        catch { /* нет сети или лимит GitHub: просто пропускаем проверку */ }
    }
}
