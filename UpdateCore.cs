using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace PrefixLauncher.Services;

public record UpdateInfo(Version Version, string Tag, string Notes, string PageUrl, string SetupUrl, string? SetupSha256, long SetupSize);

/// Проверка релизов на GitHub и скачивание установщика (без окон: вся логика отдельно от интерфейса).
public static class UpdateCore
{
    public const string Repo = "sasapolt-glitch/prefix-launcher-2.0";
    public const string SetupAsset = "PrefixLauncher-Setup.exe";

    // Подменяются только в тестах
    public static string ApiBase = "https://api.github.com";
    public static string DownloadPrefix = $"https://github.com/{Repo}/releases/download/";
    public static Version Current { get; set; } = ReadCurrent();

    /// Короткое объяснение, почему обновления нет (показывается в настройках).
    public static string LastStatus { get; private set; } = "";

    static readonly HttpClient Http = CreateHttp();

    static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("PrefixLauncher-Updater");
        return c;
    }

    static Version ReadCurrent()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
        return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
    }

    /// Возвращает описание новой версии или null, если обновления нет. Сетевые ошибки выбрасываются.
    public static async Task<UpdateInfo?> CheckAsync()
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"{ApiBase}/repos/{Repo}/releases/latest");
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var resp = await Http.SendAsync(req);

        if (resp.StatusCode == HttpStatusCode.NotFound)
        {
            LastStatus = "В репозитории пока нет опубликованных релизов";
            return null;
        }
        if (resp.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            throw new Exception("GitHub временно ограничил запросы, попробуй позже");
        resp.EnsureSuccessStatusCode();

        return Parse(await resp.Content.ReadAsStringAsync(), Current);
    }

    public static UpdateInfo? Parse(string json, Version current)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var tagRaw = root.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
        var tag = tagRaw.TrimStart('v', 'V');
        var dash = tag.IndexOf('-');
        if (dash >= 0) tag = tag[..dash];
        if (!Version.TryParse(tag, out var latest))
        {
            LastStatus = $"Не удалось разобрать версию релиза «{tagRaw}»";
            return null;
        }
        latest = new Version(latest.Major, latest.Minor, Math.Max(latest.Build, 0));

        if (latest <= current)
        {
            LastStatus = $"У тебя последняя версия ({current})";
            return null;
        }

        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var a in assets.EnumerateArray())
            {
                if (a.GetProperty("name").GetString() != SetupAsset) continue;
                string? sha = null;
                if (a.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String)
                {
                    var s = d.GetString() ?? "";
                    if (s.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) sha = s[7..];
                }
                var size = a.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var n) ? n : 0;
                var notes = root.TryGetProperty("body", out var b) ? (b.GetString() ?? "").Trim() : "";
                if (notes.Length > 700) notes = notes[..700] + "...";
                var page = root.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "";
                LastStatus = $"Доступна версия {latest}";
                return new UpdateInfo(latest, tagRaw, notes, page, a.GetProperty("browser_download_url").GetString() ?? "", sha, size);
            }
        }
        LastStatus = $"В релизе {tagRaw} нет файла {SetupAsset}";
        return null;
    }

    /// Скачивает установщик и проверяет, что файл целый: размер и контрольная сумма из релиза.
    public static async Task DownloadAsync(UpdateInfo u, string dest, IProgress<double>? progress = null)
    {
        if (!u.SetupUrl.StartsWith(DownloadPrefix, StringComparison.Ordinal))
            throw new Exception("Ссылка на файл ведёт не в репозиторий обновлений");

        var tmp = dest + ".part";
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, u.SetupUrl);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/octet-stream"));
            using var resp = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();

            var total = resp.Content.Headers.ContentLength ?? u.SetupSize;
            await using (var net = await resp.Content.ReadAsStreamAsync())
            await using (var fs = File.Create(tmp))
            {
                var buf = new byte[81920];
                long done = 0;
                int n;
                while ((n = await net.ReadAsync(buf)) > 0)
                {
                    await fs.WriteAsync(buf.AsMemory(0, n));
                    done += n;
                    if (total > 0) progress?.Report((double)done / total);
                }
            }

            if (u.SetupSize > 0 && new FileInfo(tmp).Length != u.SetupSize)
                throw new Exception("Файл скачался не полностью");
            if (!string.IsNullOrEmpty(u.SetupSha256))
            {
                await using var fs = File.OpenRead(tmp);
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(fs));
                if (!hash.Equals(u.SetupSha256, StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Контрольная сумма не совпала, файл повреждён или подменён");
            }
            File.Move(tmp, dest, true);
        }
        finally
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
        }
    }
}
