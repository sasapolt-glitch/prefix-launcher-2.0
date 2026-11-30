using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PrefixLauncher.Services;

public class NewsEntry
{
    public string Title { get; set; } = "";
    public string Version { get; set; } = "";
    public string Type { get; set; } = "";
    public DateTime? Date { get; set; }
    public string ShortText { get; set; } = "";
    public string ContentPath { get; set; } = "";

    public string TypeLabel => Type switch
    {
        "release" => "Релиз",
        "snapshot" => "Снапшот",
        "old_beta" => "Бета",
        "old_alpha" => "Альфа",
        _ => Type
    };
    public string DateText => Date?.ToLocalTime().ToString("dd.MM.yyyy") ?? "";
    public string Subtitle => string.IsNullOrEmpty(DateText) ? TypeLabel : $"{DateText} · {TypeLabel}";
    public string Url => "https://minecraft.wiki/w/Java_Edition_" + Uri.EscapeDataString(Version.Replace(' ', '_'));
}

public static class MinecraftNews
{
    static readonly HttpClient Http = CreateClient();

    static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("PrefixLauncher/1.0");
        return c;
    }

    static string Str(JsonElement el, string name) =>
        el.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";

    static DateTime? Date(JsonElement el, string name) =>
        DateTimeOffset.TryParse(Str(el, name), out var d) ? d.UtcDateTime : null;

    public static async Task<List<NewsEntry>> LoadAsync()
    {
        try
        {
            // Официальные заметки к обновлениям Java Edition
            var json = await Http.GetStringAsync("https://launchercontent.mojang.com/v2/javaPatchNotes.json");
            using var doc = JsonDocument.Parse(json);
            var list = new List<NewsEntry>();
            foreach (var el in doc.RootElement.GetProperty("entries").EnumerateArray())
            {
                list.Add(new NewsEntry
                {
                    Title = Str(el, "title"),
                    Version = Str(el, "version"),
                    Type = Str(el, "type"),
                    ShortText = Str(el, "shortText"),
                    ContentPath = Str(el, "contentPath"),
                    Date = Date(el, "date")
                });
            }
            if (list.Count > 0) return list.OrderByDescending(x => x.Date).Take(40).ToList();
        }
        catch { }

        // Запасной вариант: просто список вышедших версий
        var manifest = await Http.GetStringAsync("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json");
        using var md = JsonDocument.Parse(manifest);
        var res = new List<NewsEntry>();
        foreach (var el in md.RootElement.GetProperty("versions").EnumerateArray().Take(40))
        {
            var id = Str(el, "id");
            res.Add(new NewsEntry { Title = "Minecraft " + id, Version = id, Type = Str(el, "type"), Date = Date(el, "releaseTime") });
        }
        return res;
    }

    public static async Task<string> LoadBodyAsync(NewsEntry e)
    {
        var fallback = string.IsNullOrWhiteSpace(e.ShortText)
            ? "Подробный список изменений — на сайте (кнопка ниже)."
            : e.ShortText + "\n\nПолный список изменений — на сайте (кнопка ниже).";
        if (string.IsNullOrEmpty(e.ContentPath)) return fallback;

        var path = e.ContentPath.TrimStart('/');
        var candidates = e.ContentPath.StartsWith("http")
            ? new[] { e.ContentPath }
            : new[] { "https://launchercontent.mojang.com/" + path, "https://launchercontent.mojang.com/v2/" + path };

        foreach (var url in candidates)
        {
            try
            {
                var raw = await Http.GetStringAsync(url);
                string html = raw;
                try
                {
                    using var d = JsonDocument.Parse(raw);
                    var body = Str(d.RootElement, "body");
                    if (!string.IsNullOrEmpty(body)) html = body;
                }
                catch { }
                var text = ToText(html);
                if (text.Length > 20) return text;
            }
            catch { }
        }
        return fallback;
    }

    static string ToText(string html)
    {
        html = Regex.Replace(html, @"<\s*(br|/p|/div|/h[1-6]|/ul|/ol)\s*/?>", "\n", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"<\s*li[^>]*>", "• ", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, @"<\s*/li\s*>", "\n", RegexOptions.IgnoreCase);
        html = Regex.Replace(html, "<[^>]+>", "");
        html = WebUtility.HtmlDecode(html);
        html = Regex.Replace(html, @"\n{3,}", "\n\n");
        return html.Trim();
    }
}
