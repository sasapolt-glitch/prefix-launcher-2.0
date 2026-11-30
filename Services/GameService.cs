using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ProcessBuilder;

namespace PrefixLauncher.Services;

public static class GameService
{
    public static List<string>? CachedVersions;

    public static MinecraftPath GamePath() => new(AppSettings.Current.GameDir);

    public static async Task<List<string>> GetVersionsAsync()
    {
        if (CachedVersions != null) return CachedVersions;
        var launcher = new MinecraftLauncher(GamePath());
        var all = await launcher.GetAllVersionsAsync();
        CachedVersions = all.Where(v => v.Type == "release").Select(v => v.Name).ToList();
        return CachedVersions;
    }

    // Установка Fabric напрямую через meta.fabricmc.net (без отдельного пакета)
    static async Task<string> InstallFabricAsync(string mc)
    {
        using var http = new HttpClient();
        var loaders = await http.GetFromJsonAsync<JsonElement>($"https://meta.fabricmc.net/v2/versions/loader/{mc}");
        if (loaders.GetArrayLength() == 0) throw new Exception($"Fabric не поддерживает версию {mc}");
        var loader = loaders[0].GetProperty("loader").GetProperty("version").GetString();
        var json = await http.GetStringAsync($"https://meta.fabricmc.net/v2/versions/loader/{mc}/{loader}/profile/json");
        var id = JsonDocument.Parse(json).RootElement.GetProperty("id").GetString()!;
        var dir = Path.Combine(AppSettings.Current.GameDir, "versions", id);
        Directory.CreateDirectory(dir);
        await File.WriteAllTextAsync(Path.Combine(dir, id + ".json"), json);
        return id;
    }

    public static async Task<Process> LaunchAsync(string mcVersion, string loader, MSession session, Action<string, double> report)
    {
        var note = await BuiltinMods.PrepareAsync(mcVersion, loader);
        if (note != null) report(note, 0);

        var versionName = mcVersion;
        if (loader == "fabric")
        {
            report("Установка Fabric...", 0);
            versionName = await InstallFabricAsync(mcVersion);
        }

        var launcher = new MinecraftLauncher(GamePath());
        launcher.FileProgressChanged += (_, e) =>
            report($"Загрузка: {e.Name}", e.TotalTasks == 0 ? 0 : 100.0 * e.ProgressedTasks / e.TotalTasks);

        var process = await launcher.InstallAndBuildProcessAsync(versionName, new MLaunchOption
        {
            Session = session,
            MaximumRamMb = AppSettings.Current.RamMb
        });
        process.Start();
        return process;
    }
}
