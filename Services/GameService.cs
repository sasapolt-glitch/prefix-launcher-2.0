using System.Diagnostics;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.Installer.FabricMC;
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

    public static async Task<Process> LaunchAsync(string mcVersion, string loader, MSession session, Action<string, double> report)
    {
        var path = GamePath();
        var versionName = mcVersion;

        if (loader == "fabric")
        {
            report("Установка Fabric...", 0);
            versionName = await new FabricInstaller(new HttpClient()).Install(mcVersion, path);
        }

        var launcher = new MinecraftLauncher(path);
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
