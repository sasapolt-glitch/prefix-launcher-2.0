using System.ComponentModel;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace PrefixLauncher.Services;

public class ModHit : INotifyPropertyChanged
{
    [JsonPropertyName("project_id")] public string ProjectId { get; set; } = "";
    [JsonPropertyName("slug")] public string Slug { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("icon_url")] public string? IconUrl { get; set; }
    [JsonPropertyName("downloads")] public long Downloads { get; set; }
    [JsonPropertyName("author")] public string Author { get; set; } = "";

    bool _installed, _busy;
    [JsonIgnore] public bool IsPack { get; set; }
    /// mod, resourcepack или shader
    [JsonIgnore] public string Kind { get; set; } = "mod";
    [JsonIgnore] public string InstalledPath { get; set; } = "";

    [JsonIgnore]
    public bool IsInstalled
    {
        get => _installed;
        set { _installed = value; Raise(nameof(IsInstalled)); Raise(nameof(ButtonText)); Raise(nameof(CanDownload)); }
    }

    [JsonIgnore]
    public bool Busy
    {
        get => _busy;
        set { _busy = value; Raise(nameof(Busy)); Raise(nameof(ButtonText)); Raise(nameof(CanDownload)); }
    }

    [JsonIgnore] public bool CanDownload => !_busy && !_installed;
    [JsonIgnore] public string ButtonText => Loc.T(_busy ? "Загрузка..." : _installed ? (IsPack ? "Установлена ✓" : "Установлен ✓") : "Скачать");
    [JsonIgnore] public string DownloadsText => AppSettings.Current.Language switch
    {
        "en" => $"{Short("M", "K")} downloads",
        "uk" => $"{Short(" млн", " тис.")} завантажень",
        _ => $"{Short(" млн", " тыс.")} загрузок"
    };
    string Short(string million, string thousand) => Downloads >= 1_000_000 ? $"{Downloads / 1_000_000.0:0.#}{million}"
        : Downloads >= 1_000 ? $"{Downloads / 1_000.0:0.#}{thousand}" : $"{Downloads}";

    public event PropertyChangedEventHandler? PropertyChanged;
    void Raise(string name) => PropertyChanged?.Invoke(this, new(name));
}

class SearchResponse { [JsonPropertyName("hits")] public List<ModHit> Hits { get; set; } = new(); }
class ModFile
{
    [JsonPropertyName("url")] public string Url { get; set; } = "";
    [JsonPropertyName("filename")] public string Filename { get; set; } = "";
    [JsonPropertyName("primary")] public bool Primary { get; set; }
}
class ModDep
{
    [JsonPropertyName("project_id")] public string? ProjectId { get; set; }
    [JsonPropertyName("dependency_type")] public string Type { get; set; } = "";
}
class ModVersion
{
    [JsonPropertyName("files")] public List<ModFile> Files { get; set; } = new();
    [JsonPropertyName("dependencies")] public List<ModDep> Dependencies { get; set; } = new();
}

public static class Modrinth
{
    const string Api = "https://api.modrinth.com/v2";
    static readonly HttpClient Http = CreateClient();
    public static HttpClient Client => Http;

    static HttpClient CreateClient()
    {
        var c = new HttpClient();
        c.DefaultRequestHeaders.UserAgent.ParseAdd("PrefixLauncher/1.0 (minecraft launcher)");
        return c;
    }

    /// Quilt умеет запускать большинство Fabric-модов, поэтому для него ищем оба тега.
    public static string[] LoaderTags(string loader) => loader == "quilt" ? new[] { "quilt", "fabric" } : new[] { loader };

    public static async Task<List<ModHit>> SearchAsync(string query, string mcVersion, string loader, bool packs)
    {
        string facets;
        if (packs) facets = "[[\"project_type:modpack\"]]";
        else
        {
            var cats = string.Join(",", LoaderTags(loader).Select(l => $"\"categories:{l}\""));
            facets = $"[[\"project_type:mod\"],[\"versions:{mcVersion}\"],[{cats}]]";
        }
        var index = string.IsNullOrWhiteSpace(query) ? "downloads" : "relevance";
        var url = $"{Api}/search?query={Uri.EscapeDataString(query ?? "")}&facets={Uri.EscapeDataString(facets)}&limit=30&index={index}";
        var res = await Http.GetFromJsonAsync<SearchResponse>(url);
        return res?.Hits ?? new();
    }

    /// Поиск ресурспаков и шейдеров.
    public static async Task<List<ModHit>> SearchContentAsync(string query, string mcVersion, string kind)
    {
        var version = string.IsNullOrEmpty(mcVersion) ? "" : $",[\"versions:{mcVersion}\"]";
        var facets = $"[[\"project_type:{kind}\"]{version}]";
        var index = string.IsNullOrWhiteSpace(query) ? "downloads" : "relevance";
        var url = $"{Api}/search?query={Uri.EscapeDataString(query ?? "")}&facets={Uri.EscapeDataString(facets)}&limit=30&index={index}";
        var res = await Http.GetFromJsonAsync<SearchResponse>(url);
        return res?.Hits ?? new();
    }

    /// Скачивает ресурспак или шейдер в нужную папку.
    public static async Task<string> InstallContentAsync(string projectId, string mcVersion, string kind)
    {
        var q = string.IsNullOrEmpty(mcVersion) ? "" : $"?game_versions={Uri.EscapeDataString($"[\"{mcVersion}\"]")}";
        var versions = await Http.GetFromJsonAsync<List<ModVersion>>($"{Api}/project/{projectId}/version{q}");
        var v = versions?.FirstOrDefault() ?? throw new Exception($"Нет файла для {mcVersion}");
        var file = v.Files.FirstOrDefault(f => f.Primary) ?? v.Files.FirstOrDefault() ?? throw new Exception("У проекта нет файлов");
        return await ContentStore.DownloadAsync(Http, file.Url, ContentStore.Folder(kind), file.Filename);
    }

    /// Скачивает мод и его обязательные зависимости. done — проекты, которые уже стоят или уже обработаны.
    public static async Task InstallAsync(string projectId, string mcVersion, string loader, string modsDir, HashSet<string>? done = null, int depth = 0)
    {
        done ??= new();
        if (!done.Add(projectId) || depth > 3) return;

        var loaders = "[" + string.Join(",", LoaderTags(loader).Select(l => $"\"{l}\"")) + "]";
        var url = $"{Api}/project/{projectId}/version?game_versions={Uri.EscapeDataString($"[\"{mcVersion}\"]")}&loaders={Uri.EscapeDataString(loaders)}";
        var versions = await Http.GetFromJsonAsync<List<ModVersion>>(url);
        var v = versions?.FirstOrDefault() ?? throw new Exception($"Нет версии мода для {mcVersion}");
        var file = v.Files.FirstOrDefault(f => f.Primary) ?? v.Files.FirstOrDefault() ?? throw new Exception("У мода нет файлов");

        Directory.CreateDirectory(modsDir);
        var target = Path.Combine(modsDir, file.Filename);
        if (!File.Exists(target))
        {
            await using var s = await Http.GetStreamAsync(file.Url);
            await using var f = File.Create(target);
            await s.CopyToAsync(f);
        }

        foreach (var d in v.Dependencies.Where(d => d.Type == "required" && d.ProjectId != null))
            await InstallAsync(d.ProjectId!, mcVersion, loader, modsDir, done, depth + 1);
    }
}
