using System.Diagnostics;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.ProcessBuilder;

namespace PrefixLauncher.Services;

public static class GameService
{
    public static List<string>? CachedVersions;
    public static string? LastNote;

    public static MinecraftPath GamePath() => new(AppSettings.Current.GameDir);

    public static async Task<List<string>> GetVersionsAsync()
    {
        if (CachedVersions != null) return CachedVersions;
        var launcher = new MinecraftLauncher(GamePath());
        var all = await launcher.GetAllVersionsAsync();
        CachedVersions = all.Where(v => v.Type == "release").Select(v => v.Name).ToList();
        return CachedVersions;
    }

    // Ванильная игра нужна и Java тоже: Forge/NeoForge ставятся её же Java
    static async Task EnsureVanillaAsync(string mc)
    {
        var l = new MinecraftLauncher(GamePath());
        await l.InstallAndBuildProcessAsync(mc, new MLaunchOption { Session = MSession.CreateOfflineSession("Installer") });
    }

    public static async Task<Process> LaunchAsync(string mcVersion, string loader, MSession session, Action<string, double> report, string? server = null)
    {
        var cfg = AppSettings.Current;
        // Меню визуалов (RShift) — это Fabric-мод. На Vanilla он не грузится, поэтому переключаемся на Fabric сами
        if (cfg.VisualsEnabled && loader == "vanilla" && BuiltinMods.Has(mcVersion, "fabric"))
        {
            loader = "fabric";
            cfg.Loader = "fabric"; // ModStore считает папку модов по cfg.Loader
            cfg.Save();
        }

        // Офлайн-аккаунт со своим скином: для скина тоже нужен Fabric
        var acc = cfg.Selected;
        var nick = acc != null && acc.Type != "microsoft" ? acc.Name : null;
        if (loader == "vanilla" && nick != null && File.Exists(SkinMod.SkinPath(cfg.GameDir, nick))
            && Version.TryParse(mcVersion, out var ver) && ver >= new Version(1, 14))
        {
            loader = "fabric";
            cfg.Loader = "fabric";
            cfg.Save();
        }

        // моды профиля + встроенные Prefix Visuals + текстуры
        LastNote = await BuiltinMods.PrepareAsync(mcVersion, loader);
        if (LastNote != null) report(LastNote, 0);

        var skinNote = await SkinMod.SyncAsync(Modrinth.Client, cfg.GameDir, ModStore.ModsDir, mcVersion, loader, nick);
        if (skinNote != null) { LastNote = skinNote; report(skinNote, 0); }

        var versionName = mcVersion;
        if (loader == "fabric")
        {
            report("Установка Fabric...", 0);
            versionName = await Loaders.FabricAsync(mcVersion);
        }
        else if (loader == "quilt")
        {
            report("Установка Quilt...", 0);
            versionName = await Loaders.QuiltAsync(mcVersion);
        }
        else if (loader == "forge" || loader == "neoforge")
        {
            var known = Loaders.CachedName(loader, mcVersion);
            if (known != null) versionName = known;
            else
            {
                report("Подготовка игры...", 0);
                await EnsureVanillaAsync(mcVersion);
                versionName = loader == "forge"
                    ? await Loaders.ForgeAsync(mcVersion, t => report(t, 0))
                    : await Loaders.NeoForgeAsync(mcVersion, t => report(t, 0));
            }
        }

        FriendsService.WriteModFile(); // список друзей для мода (фиолетовые ники)
        if (AppSettings.Current.UnlockFps) MinecraftTuner.UnlockFps();

        var launcher = new MinecraftLauncher(GamePath());
        launcher.FileProgressChanged += (_, e) =>
            report($"Загрузка: {e.Name}", e.TotalTasks == 0 ? 0 : 100.0 * e.ProgressedTasks / e.TotalTasks);

        var option = new MLaunchOption { Session = session };
        Optimizer.Apply(option);
        if (!string.IsNullOrWhiteSpace(server))
        {
            var (host, port) = ServerPinger.Split(server);
            option.ServerIp = host;
            option.ServerPort = port;
        }

        var process = await launcher.InstallAndBuildProcessAsync(versionName, option);
        process.Start();
        try { process.PriorityClass = ProcessPriorityClass.AboveNormal; } catch { }
        return process;
    }
}
