using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

namespace PrefixLauncher.Services;

/// У каждого профиля (версия + загрузчик, либо сборка) своя папка модов.
/// Перед запуском лаунчер копирует её содержимое в папку mods игры.
public static class ModStore
{
    static AppSettings S => AppSettings.Current;

    public static string Key => string.IsNullOrEmpty(S.ActivePack) ? $"{S.LastVersion}-{S.Loader}" : "pack-" + S.ActivePack;
    public static string StoreDir => Path.Combine(S.GameDir, "mods-store", Key);
    public static string ModsDir => Path.Combine(S.GameDir, "mods");

    public static void Activate()
    {
        var store = StoreDir;
        var mods = ModsDir;
        Directory.CreateDirectory(store);
        Directory.CreateDirectory(mods);

        var keep = new HashSet<string>(Directory.GetFiles(store, "*.jar").Select(f => Path.GetFileName(f)), StringComparer.OrdinalIgnoreCase);
        var unsorted = Path.Combine(S.GameDir, "mods-store", "_unsorted");

        foreach (var f in Directory.GetFiles(mods, "*.jar"))
        {
            var name = Path.GetFileName(f);
            var ours = name.StartsWith("prefix-visuals", StringComparison.OrdinalIgnoreCase);
            if (!keep.Contains(name) && !ours)
            {
                // моды, положенные вручную, не теряем: переносим в mods-store/_unsorted
                Directory.CreateDirectory(unsorted);
                var t = Path.Combine(unsorted, name);
                if (!File.Exists(t)) File.Move(f, t); else File.Delete(f);
            }
            else File.Delete(f);
        }

        foreach (var f in Directory.GetFiles(store, "*.jar"))
            File.Copy(f, Path.Combine(mods, Path.GetFileName(f)), true);
    }

    static string Sha1(string path)
    {
        using var fs = File.OpenRead(path);
        return Convert.ToHexString(SHA1.HashData(fs)).ToLowerInvariant();
    }

    /// Какие моды профиля уже установлены: projectId -> путь к файлу (определяем по хэшу через Modrinth).
    public static async Task<Dictionary<string, string>> InstalledAsync()
    {
        var result = new Dictionary<string, string>();
        var dir = StoreDir;
        if (!Directory.Exists(dir)) return result;
        var files = Directory.GetFiles(dir, "*.jar");
        if (files.Length == 0) return result;

        var hashes = await Task.Run(() =>
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files) d.TryAdd(Sha1(f), f);
            return d;
        });

        try
        {
            var body = JsonContent.Create(new { hashes = hashes.Keys.ToArray(), algorithm = "sha1" });
            var res = await Modrinth.Client.PostAsync("https://api.modrinth.com/v2/version_files", body);
            if (!res.IsSuccessStatusCode) return result;
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            foreach (var p in doc.RootElement.EnumerateObject())
            {
                if (p.Value.TryGetProperty("project_id", out var pid) && hashes.TryGetValue(p.Name, out var path))
                    result[pid.GetString()!] = path;
            }
        }
        catch { }
        return result;
    }
}
