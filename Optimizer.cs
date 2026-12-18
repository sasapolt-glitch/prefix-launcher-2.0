using CmlLib.Core.ProcessBuilder;

namespace PrefixLauncher.Services;

/// <summary>Оптимизация запуска игры: память под размер ОЗУ ПК и настроенный сборщик мусора.</summary>
public static class Optimizer
{
    public static int TotalRamMb()
    {
        try { return (int)(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024 / 1024); }
        catch { return 8192; }
    }

    /// <summary>Не отдаём игре больше ~70% ОЗУ, иначе Windows начнёт лезть в файл подкачки.</summary>
    public static int SafeRamMb(int wanted)
    {
        var limit = Math.Max(2048, (int)(TotalRamMb() * 0.7));
        return Math.Clamp(wanted, 1024, limit);
    }

    // G1GC с короткими паузами: меньше фризов и скачков FPS
    static readonly string[] Flags =
    {
        "-XX:+UseG1GC",
        "-XX:+ParallelRefProcEnabled",
        "-XX:MaxGCPauseMillis=100",
        "-XX:+UnlockExperimentalVMOptions",
        "-XX:+DisableExplicitGC",
        "-XX:G1NewSizePercent=30",
        "-XX:G1MaxNewSizePercent=40",
        "-XX:G1HeapRegionSize=8M",
        "-XX:G1ReservePercent=20",
        "-XX:G1HeapWastePercent=5",
        "-XX:G1MixedGCCountTarget=4",
        "-XX:InitiatingHeapOccupancyPercent=15",
        "-XX:G1MixedGCLiveThresholdPercent=90",
        "-XX:G1RSetUpdatingPauseTimePercent=5",
        "-XX:SurvivorRatio=32",
        "-XX:+PerfDisableSharedMem",
        "-XX:MaxTenuringThreshold=1"
    };

    public static void Apply(MLaunchOption o)
    {
        var s = AppSettings.Current;
        if (!s.OptimizeGame) { o.MaximumRamMb = s.RamMb; return; }
        var ram = SafeRamMb(s.RamMb);
        o.MaximumRamMb = ram;
        o.MinimumRamMb = Math.Min(ram, 2048);
        o.ExtraJvmArguments = Flags.Select(f => new MArgument(f)).ToArray();
    }
}
