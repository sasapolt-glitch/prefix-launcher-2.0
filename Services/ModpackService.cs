using System.IO.Compression;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PrefixLauncher.Services;

/// Установка сборок Modrinth (.mrpack): моды идут в отдельный профиль сборки, остальные файлы — в папку игры.
public static class ModpackService
{
    static string? Resolve(string rel, string gameDir, string storeDir)
    {
        rel = rel.Replace('\\', '/').TrimStart('/');
        if (rel.Contains("..") || rel.Contains(':')) return null;
        string baseDir, sub;
        if (rel.StartsWith("mods/", StringComparison.OrdinalIgnoreCase)) { baseDir = storeDir; sub = rel.Substring(5); }
        else { baseDir = gameDir; sub = rel; }
        var full = Path.GetFullPath(Path.Combine(baseDir, sub));
        return full.StartsWith(Path.GetFullPath(baseDir), StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    public static async Task InstallAsync(ModHit pack, Action<string> progress)
    {
        var s = AppSettings.Current;
        var http = Modrinth.Client;

        progress("Получение сборки...");
        var versions = await http.GetFromJsonAsync<List<ModVersion>>($"https://api.modrinth.com/v2/project/{pack.ProjectId}/version");
        var v = versions?.FirstOrDefault() ?? throw new Exception("У сборки нет версий");
        var file = v.Files.FirstOrDefault(f => f.Filename.EndsWith(".mrpack", StringComparison.OrdinalIgnoreCase))
                   ?? throw new Exception("В сборке нет файла .mrpack");

        var tmp = Path.Combine(Path.GetTempPath(), "prefix-" + Guid.NewGuid().ToString("N") + ".mrpack");
        try
        {
            progress("Скачивание сборки...");
            await using (var src = await http.GetStreamAsync(file.Url))
            await using (var dst = File.Create(tmp))
                await src.CopyToAsync(dst);

            using var zip = ZipFile.OpenRead(tmp);
            var idx = zip.GetEntry("modrinth.index.json") ?? throw new Exception("Это не сборка Modrinth");
            string text;
            using (var r = new StreamReader(idx.Open())) text = await r.ReadToEndAsync();
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;

            var mc = "";
            var loader = "vanilla";
            foreach (var d in root.GetProperty("dependencies").EnumerateObject())
            {
                switch (d.Name)
                {
                    case "minecraft": mc = d.Value.GetString() ?? ""; break;
                    case "fabric-loader": loader = "fabric"; break;
                    case "quilt-loader": loader = "quilt"; break;
                    case "forge": loader = "forge"; break;
                    case "neoforge": loader = "neoforge"; break;
                }
            }
            if (mc == "") throw new Exception("В сборке не указана версия Minecraft");

            var slug = Regex.Replace(pack.Slug.ToLowerInvariant(), "[^a-z0-9_-]", "-");
            var storeDir = Path.Combine(s.GameDir, "mods-store", "pack-" + slug);
            Directory.CreateDirectory(storeDir);

            var files = root.GetProperty("files").EnumerateArray().ToList();
            for (int i = 0; i < files.Count; i++)
            {
                var f = files[i];
                if (f.TryGetProperty("env", out var env) && env.TryGetProperty("client", out var c) && c.GetString() == "unsupported") continue;

                var rel = f.GetProperty("path").GetString() ?? "";
                var target = Resolve(rel, s.GameDir, storeDir);
                if (target == null) continue;
                progress($"Файлы сборки {i + 1}/{files.Count}: {Path.GetFileName(rel)}");
                if (File.Exists(target)) continue;

                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                var url = f.GetProperty("downloads")[0].GetString()!;
                await using var fs = await http.GetStreamAsync(url);
                await using var outFs = File.Create(target);
                await fs.CopyToAsync(outFs);
            }

            progress("Распаковка настроек сборки...");
            foreach (var e in zip.Entries)
            {
                var name = e.FullName;
                string? rel = null;
                if (name.StartsWith("overrides/")) rel = name.Substring("overrides/".Length);
                else if (name.StartsWith("client-overrides/")) rel = name.Substring("client-overrides/".Length);
                if (string.IsNullOrEmpty(rel) || name.EndsWith("/")) continue;

                var target = Resolve(rel, s.GameDir, storeDir);
                if (target == null) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                e.ExtractToFile(target, true);
            }

            s.LastVersion = mc;
            s.Loader = loader;
            s.ActivePack = slug;
            s.Save();
        }
        finally { try { File.Delete(tmp); } catch { } }
    }
}
