using System.Security.Cryptography;
using System.Text.Json;

namespace PrefixLauncher.Services;

/// Скачанные ресурспаки, шейдеры и моды с CurseForge: запоминаем, какой файл откуда взят.
public static class ContentStore
{
    static string IndexPath => Path.Combine(AppSettings.Current.GameDir, "prefix-content.json");

    static Dictionary<string, string> Load()
    {
        try { return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(IndexPath)) ?? new(); }
        catch { return new(); }
    }

    static void Save(Dictionary<string, string> d)
    {
        Directory.CreateDirectory(AppSettings.Current.GameDir);
        File.WriteAllText(IndexPath, JsonSerializer.Serialize(d));
    }

    /// Папка для типа: ресурспаки и шейдеры общие, моды лежат в папке профиля.
    public static string Folder(string kind) => kind switch
    {
        "resourcepack" => Path.Combine(AppSettings.Current.GameDir, "resourcepacks"),
        "shader" => Path.Combine(AppSettings.Current.GameDir, "shaderpacks"),
        _ => ModStore.StoreDir
    };

    static string Key(string kind, string id) => kind == "mod" ? $"{ModStore.Key}|{id}" : $"{kind}|{id}";

    public static string? Find(string kind, string id) =>
        Load().TryGetValue(Key(kind, id), out var p) && File.Exists(p) ? p : null;

    public static void Remember(string kind, string id, string path)
    {
        var d = Load();
        d[Key(kind, id)] = path;
        Save(d);
    }

    public static void Delete(string kind, string id)
    {
        var d = Load();
        if (d.Remove(Key(kind, id), out var p) && File.Exists(p)) File.Delete(p);
        Save(d);
    }

    /// Скачивает файл в папку. Имя берётся без путей, чтобы файл не вышел за пределы папки.
    public static async Task<string> DownloadAsync(HttpClient http, string url, string folder, string fileName, string? sha1 = null)
    {
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, Path.GetFileName(fileName));
        var bytes = await http.GetByteArrayAsync(url);
        if (!string.IsNullOrEmpty(sha1) && !Convert.ToHexString(SHA1.HashData(bytes)).Equals(sha1, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Файл скачался с ошибкой, попробуй ещё раз");
        await File.WriteAllBytesAsync(target, bytes);
        return target;
    }
}
