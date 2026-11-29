using System.ComponentModel;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace PrefixLauncher.Services;

public class ModHit : INotifyPropertyChanged
{
    [JsonPropertyName("project_id")] public string ProjectId { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("icon_url")] public string? IconUrl { get; set; }
    [JsonPropertyName("downloads")] public long Downloads { get; set; }
    [JsonPropertyName("author")] public string Author { get; set; } = "";

    string _btn = "Скачать";
    [JsonIgnore] public string ButtonText { get => _btn; set { _btn = value; PropertyChanged?.Invoke(this, new(nameof(ButtonText))); } }
    [JsonIgnore] public string DownloadsText => Downloads >= 1_000_000 ? $"{Downloads / 1_000_000.0:0.#} млн загрузок"
        : Downloads >= 1_000 ? $"{Downloads / 1_000.0:0.#} тыс. загрузок" : $"{Downloads} загрузок";
    public event PropertyChangedEventHandler? PropertyChanged;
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

    static HttpClient CreateClient()
    {
        var c = new HttpClient();
        c.DefaultRequestHeaders.UserAgent.ParseAdd("PrefixLauncher/1.0 (minecraft launcher)");
        return c;
    }

    public static async Task<List<ModHit>> SearchAsync(string query, string mcVersion, string loader = "fabric")
    {
        var facets = $"[[\"project_type:mod\"],[\"versions:{mcVersion}\"],[\"categories:{loader}\"]]";
        var index = string.IsNullOrWhiteSpace(query) ? "downloads" : "relevance";
        var url = $"{Api}/search?query={Uri.EscapeDataString(query ?? "")}&facets={Uri.EscapeDataString(facets)}&limit=30&index={index}";
        var res = await Http.GetFromJsonAsync<SearchResponse>(url);
        return res?.Hits ?? new();
    }

    /// Скачивает мод и его обязательные зависимости (например, Fabric API) в папку mods.
    public static async Task InstallAsync(string projectId, string mcVersion, string loader, string modsDir, HashSet<string>? done = null, int depth = 0)
    {
        done ??= new();
        if (!done.Add(projectId) || depth > 3) return;

        var url = $"{Api}/project/{projectId}/version?game_versions={Uri.EscapeDataString($"[\"{mcVersion}\"]")}&loaders={Uri.EscapeDataString($"[\"{loader}\"]")}";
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
