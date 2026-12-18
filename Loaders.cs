using System.Diagnostics;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace PrefixLauncher.Services;

/// Установка загрузчиков: Fabric, Quilt (через их API), Forge и NeoForge (через официальный установщик).
public static class Loaders
{
    static readonly HttpClient Http = CreateHttp();
    static string Game => AppSettings.Current.GameDir;
    static string VersionsDir => Path.Combine(Game, "versions");

    static HttpClient CreateHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("PrefixLauncher/1.0");
        return c;
    }

    public static string? CachedName(string loader, string mc)
    {
        var key = $"{loader}|{mc}";
        return AppSettings.Current.LoaderVersions.TryGetValue(key, out var n) && Directory.Exists(Path.Combine(VersionsDir, n)) ? n : null;
    }

    static async Task<string> InstallMetaAsync(string metaBase, string mc, string name)
    {
        var loaders = await Http.GetFromJsonAsync<JsonElement>($"{metaBase}/versions/loader/{mc}");
        if (loaders.GetArrayLength() == 0) throw new Exception($"{name} не поддерживает Minecraft {mc}");
        var ver = loaders[0].GetProperty("loader").GetProperty("version").GetString();
        var json = await Http.GetStringAsync($"{metaBase}/versions/loader/{mc}/{ver}/profile/json");
        var id = JsonDocument.Parse(json).RootElement.GetProperty("id").GetString()!;
        var dir = Path.Combine(VersionsDir, id);
        Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(Path.Combine(dir, id + ".json"), json);
        return id;
    }

    public static Task<string> FabricAsync(string mc) => InstallMetaAsync("https://meta.fabricmc.net/v2", mc, "Fabric");
    public static Task<string> QuiltAsync(string mc) => InstallMetaAsync("https://meta.quiltmc.org/v3", mc, "Quilt");

    public static async Task<string> ForgeAsync(string mc, Action<string> report)
    {
        report("Поиск версии Forge...");
        var promos = await Http.GetFromJsonAsync<JsonElement>("https://files.minecraftforge.net/net/minecraftforge/forge/promotions_slim.json");
        var map = promos.GetProperty("promos");
        string? v = null;
        if (map.TryGetProperty($"{mc}-recommended", out var r)) v = r.GetString();
        else if (map.TryGetProperty($"{mc}-latest", out var l)) v = l.GetString();
        if (v == null) throw new Exception($"Для Minecraft {mc} нет Forge");

        var url = $"https://maven.minecraftforge.net/net/minecraftforge/forge/{mc}-{v}/forge-{mc}-{v}-installer.jar";
        return await RunInstallerAsync(url, "forge", mc, report);
    }

    static int Build(string v, string prefix)
    {
        var digits = new string(v.Substring(prefix.Length).TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digits, out var n) ? n : 0;
    }

    public static async Task<string> NeoForgeAsync(string mc, Action<string> report)
    {
        var parts = mc.Split('.');
        if (parts.Length < 2 || parts[0] != "1" || !int.TryParse(parts[1], out var minor))
            throw new Exception("NeoForge ставится только на релизные версии Minecraft");
        var patch = parts.Length > 2 ? parts[2] : "0";
        if (minor < 20 || (minor == 20 && (patch == "0" || patch == "1")))
            throw new Exception("NeoForge поддерживает Minecraft от 1.20.2");

        report("Поиск версии NeoForge...");
        var prefix = $"{minor}.{patch}.";
        var list = await Http.GetFromJsonAsync<JsonElement>("https://maven.neoforged.net/api/maven/versions/releases/net/neoforged/neoforge");
        var all = list.GetProperty("versions").EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.StartsWith(prefix)).ToList();
        var v = all.Where(x => !x.Contains("beta")).OrderBy(x => Build(x, prefix)).LastOrDefault()
                ?? all.OrderBy(x => Build(x, prefix)).LastOrDefault()
                ?? throw new Exception($"Для Minecraft {mc} нет NeoForge");

        var url = $"https://maven.neoforged.net/releases/net/neoforged/neoforge/{v}/neoforge-{v}-installer.jar";
        return await RunInstallerAsync(url, "neoforge", mc, report);
    }

    static string? FindJava()
    {
        var rt = Path.Combine(Game, "runtime");
        if (Directory.Exists(rt))
        {
            var j = Directory.GetFiles(rt, "java.exe", SearchOption.AllDirectories).FirstOrDefault();
            if (j != null) return j;
        }
        var home = Environment.GetEnvironmentVariable("JAVA_HOME");
        if (!string.IsNullOrEmpty(home))
        {
            var c = Path.Combine(home, "bin", "java.exe");
            if (File.Exists(c)) return c;
        }
        return null;
    }

    static async Task<string> RunInstallerAsync(string url, string loader, string mc, Action<string> report)
    {
        var title = loader == "forge" ? "Forge" : "NeoForge";
        var java = FindJava() ?? "java";
        var tmp = Path.Combine(Path.GetTempPath(), $"{loader}-installer-{Guid.NewGuid():N}.jar");

        report($"Скачивание установщика {title}...");
        await using (var s = await Http.GetStreamAsync(url))
        await using (var f = File.Create(tmp))
            await s.CopyToAsync(f);

        Directory.CreateDirectory(VersionsDir);
        var lp = Path.Combine(Game, "launcher_profiles.json");
        if (!File.Exists(lp)) File.WriteAllText(lp, "{\"profiles\":{},\"version\":3}");

        var before = Directory.GetDirectories(VersionsDir).Select(d => Path.GetFileName(d)).ToHashSet();
        report($"Установка {title} (может занять минуту)...");

        var psi = new ProcessStartInfo(java, $"-jar \"{tmp}\" --installClient \"{Game}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        var log = new StringBuilder();
        using var p = Process.Start(psi) ?? throw new Exception("Не удалось запустить Java");
        p.OutputDataReceived += (_, e) => { if (e.Data != null) lock (log) log.AppendLine(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data != null) lock (log) log.AppendLine(e.Data); };
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        await p.WaitForExitAsync();
        try { File.Delete(tmp); } catch { }

        if (p.ExitCode != 0)
        {
            string tail;
            lock (log) tail = string.Join(" | ", log.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries).TakeLast(3));
            throw new Exception($"Установщик {title} завершился с ошибкой: {tail}");
        }

        var dirs = Directory.GetDirectories(VersionsDir).Select(d => Path.GetFileName(d)).ToList();
        bool Match(string d) => loader == "neoforge"
            ? d.StartsWith("neoforge-", StringComparison.OrdinalIgnoreCase)
            : d.Contains("forge", StringComparison.OrdinalIgnoreCase) && !d.StartsWith("neoforge", StringComparison.OrdinalIgnoreCase) && d.StartsWith(mc);

        var name = dirs.FirstOrDefault(d => !before.Contains(d) && Match(d))
                   ?? dirs.Where(Match).OrderBy(d => d).LastOrDefault()
                   ?? throw new Exception($"Не удалось найти установленную версию {title}");

        AppSettings.Current.LoaderVersions[$"{loader}|{mc}"] = name;
        AppSettings.Current.Save();
        return name;
    }
}
