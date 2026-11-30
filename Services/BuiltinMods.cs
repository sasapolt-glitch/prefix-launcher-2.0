namespace PrefixLauncher.Services;

/// Встроенный мод Prefix Visuals. Лаунчер сам кладёт его в папку mods при каждом запуске игры,
/// поэтому удаление файла из папки игры ничего не меняет. Отключается только в настройках лаунчера.
public static class BuiltinMods
{
    public const string SupportedVersion = "1.21.4";
    const string FabricApiProject = "P7dR8mSH";

    public static async Task<string?> PrepareAsync(string mcVersion, string loader)
    {
        var s = AppSettings.Current;
        var modsDir = Path.Combine(s.GameDir, "mods");
        var dest = Path.Combine(modsDir, "prefix-visuals.jar");
        var supported = loader == "fabric" && mcVersion == SupportedVersion;
        try
        {
            if (!s.VisualsEnabled || !supported)
            {
                if (File.Exists(dest)) File.Delete(dest); // мод не подходит к этой версии — убираем, чтобы не было ошибки запуска
                return s.VisualsEnabled ? $"Prefix Visuals работает на Fabric {SupportedVersion}, для этой версии мод не подключён" : null;
            }

            var dir = Path.Combine(AppContext.BaseDirectory, "builtin");
            var src = Directory.Exists(dir) ? Directory.GetFiles(dir, "*.jar").FirstOrDefault() : null;
            if (src == null) return "Файл мода Prefix Visuals не найден в установке лаунчера";

            Directory.CreateDirectory(modsDir);
            File.Copy(src, dest, true);
            await Modrinth.InstallAsync(FabricApiProject, mcVersion, "fabric", modsDir); // Fabric API нужен для работы мода
            return null;
        }
        catch (Exception ex) { return "Prefix Visuals: " + ex.Message; }
    }
}
