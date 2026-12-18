namespace PrefixLauncher.Services;

/// <summary>Оптимизация самого Minecraft: настройки графики и моды, повышающие FPS.</summary>
public static class MinecraftTuner
{
    // ключи options.txt: легче для видеокарты и процессора, картинка остаётся приятной
    static readonly (string Key, string Value)[] Options =
    {
        ("renderDistance", "8"),
        ("simulationDistance", "8"),
        ("entityDistanceScaling", "0.75"),
        ("particles", "1"),
        ("biomeBlendRadius", "1"),
        ("mipmapLevels", "2"),
        ("maxFps", "260"),          // 260 в Minecraft = «без ограничения»
        ("enableVsync", "false"),   // VSync ограничивает FPS частотой монитора (обычно 60)
        ("graphicsMode", "0"),
    };

    // slug на Modrinth: Sodium, Lithium, FerriteCore, ModernFix, Entity Culling
    static readonly string[] PerfMods = { "sodium", "lithium", "ferrite-core", "modernfix", "entityculling" };

    // Только то, что нужно для снятия лимита FPS
    static readonly (string Key, string Value)[] FpsOptions =
    {
        ("maxFps", "260"),
        ("enableVsync", "false"),
    };

    public static int ApplyOptions() => WriteOptions(Options);

    /// Снимает лимит FPS (вызывается перед запуском игры, когда она точно не запущена).
    public static void UnlockFps()
    {
        try { WriteOptions(FpsOptions); } catch { }
    }

    static int WriteOptions((string Key, string Value)[] options)
    {
        var dir = AppSettings.Current.GameDir;
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "options.txt");
        var lines = File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>();

        int changed = 0;
        foreach (var (key, value) in options)
        {
            var i = lines.FindIndex(l => l.StartsWith(key + ":", StringComparison.Ordinal));
            // в новых версиях graphicsMode может быть словом, а не числом: такое не трогаем
            if (key == "graphicsMode" && i >= 0 && !int.TryParse(lines[i][(key.Length + 1)..], out _)) continue;

            var line = $"{key}:{value}";
            if (i < 0) { lines.Add(line); changed++; }
            else if (lines[i] != line) { lines[i] = line; changed++; }
        }
        if (changed > 0) File.WriteAllLines(path, lines);
        return changed;
    }

    public static async Task<(int Ok, List<string> Failed)> InstallModsAsync(string mc, string loader)
    {
        var dir = ModStore.StoreDir;
        var done = new HashSet<string>();
        var failed = new List<string>();
        int ok = 0;
        foreach (var slug in PerfMods)
        {
            try { await Modrinth.InstallAsync(slug, mc, loader, dir, done); ok++; }
            catch { failed.Add(slug); }
        }
        return (ok, failed);
    }
}
