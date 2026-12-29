using System.Text.Json;

namespace PrefixLauncher.Services;

/// CurseForge требует личный API-ключ (бесплатно на console.curseforge.com), его вписывают в настройках.
public static class CurseForge
{
    public static string ApiBase = "https://api.curseforge.com/v1";
    const int Minecraft = 432;

    public static bool HasKey => !string.IsNullOrWhiteSpace(AppSettings.Current.CurseForgeKey);

    static int ClassId(string kind) => kind switch { "resourcepack" => 12, "shader" => 6552, _ => 6 };
    static int LoaderId(string loader) => loader switch { "forge" => 1, "fabric" => 4, "quilt" => 5, "neoforge" => 6, _ => 0 };

    static async Task<JsonDocument> GetAsync(string path)
    {
        if (!HasKey) throw new Exception("Впиши ключ CurseForge: Настройки → Моды");
        using var req = new HttpRequestMessage(HttpMethod.Get, ApiBase + path);
        req.Headers.TryAddWithoutValidation("x-api-key", AppSettings.Current.CurseForgeKey.Trim());
        req.Headers.TryAddWithoutValidation("Accept", "application/json");
        using var res = await Modrinth.Client.SendAsync(req);
        if ((int)res.StatusCode is 401 or 403) throw new Exception("CurseForge не принял ключ, проверь его в настройках");
        res.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await res.Content.ReadAsStringAsync());
    }

    static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";

    static string Filter(string kind, string mcVersion, string loader)
    {
        var q = string.IsNullOrEmpty(mcVersion) ? "" : $"&gameVersion={Uri.EscapeDataString(mcVersion)}";
        if (kind == "mod" && LoaderId(loader) > 0) q += $"&modLoaderType={LoaderId(loader)}";
        return q;
    }

    public static async Task<List<ModHit>> SearchAsync(string query, string mcVersion, string loader, string kind)
    {
        using var doc = await GetAsync($"/mods/search?gameId={Minecraft}&classId={ClassId(kind)}&sortField=2&sortOrder=desc&pageSize=30" +
                                       $"&searchFilter={Uri.EscapeDataString(query ?? "")}" + Filter(kind, mcVersion, loader));
        var list = new List<ModHit>();
        foreach (var m in doc.RootElement.GetProperty("data").EnumerateArray())
        {
            var logo = m.TryGetProperty("logo", out var l) && l.ValueKind == JsonValueKind.Object ? Str(l, "thumbnailUrl") : "";
            list.Add(new ModHit
            {
                ProjectId = "cf-" + m.GetProperty("id").GetInt64(),
                Title = Str(m, "name"),
                Description = Str(m, "summary"),
                IconUrl = logo == "" ? null : logo,
                Downloads = m.TryGetProperty("downloadCount", out var dc) ? (long)dc.GetDouble() : 0
            });
        }
        return list;
    }

    /// Скачивает самый новый подходящий файл и обязательные зависимости. Возвращает путь основного файла.
    public static async Task<string> InstallAsync(string projectId, string mcVersion, string loader, string kind, HashSet<string>? done = null, int depth = 0)
    {
        done ??= new();
        if (!done.Add(projectId) || depth > 3) return "";
        var id = projectId.Replace("cf-", "");
        using var doc = await GetAsync($"/mods/{id}/files?pageSize=50" + Filter(kind, mcVersion, loader));
        var files = doc.RootElement.GetProperty("data").EnumerateArray()
            .OrderByDescending(f => Str(f, "fileDate"), StringComparer.Ordinal).ToList();
        if (files.Count == 0) throw new Exception($"Нет файла для {mcVersion}");
        var file = files[0];

        var url = Str(file, "downloadUrl");
        if (url == "") throw new Exception("Автор запретил скачивать этот проект из сторонних лаунчеров. Скачай его на сайте CurseForge");
        string? sha1 = null;
        if (file.TryGetProperty("hashes", out var hashes))
            foreach (var h in hashes.EnumerateArray())
                if (h.TryGetProperty("algo", out var a) && a.GetInt32() == 1) sha1 = Str(h, "value");

        var path = await ContentStore.DownloadAsync(Modrinth.Client, url, ContentStore.Folder(kind), Str(file, "fileName"), sha1);
        ContentStore.Remember(kind, projectId, path);

        if (kind == "mod" && file.TryGetProperty("dependencies", out var deps))
            foreach (var d in deps.EnumerateArray())
                if (d.TryGetProperty("relationType", out var r) && r.GetInt32() == 3)
                    await InstallAsync("cf-" + d.GetProperty("modId").GetInt64(), mcVersion, loader, kind, done, depth + 1);
        return path;
    }
}
