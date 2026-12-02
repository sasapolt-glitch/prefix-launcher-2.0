namespace PrefixLauncher.Services;

/// Встроенный мод Prefix Visuals: для каждой версии и загрузчика свой файл builtin/prefix-visuals-{версия}-{загрузчик}-*.jar.
/// Лаунчер сам кладёт подходящий файл в папку mods при каждом запуске, поэтому удаление из папки игры ничего не меняет.
/// Отключается только в настройках лаунчера.
public static class BuiltinMods
{
    const string FabricApiProject = "P7dR8mSH";

    public static async Task<string?> PrepareAsync(string mc, string loader)
    {
        var s = AppSettings.Current;
        var notes = new List<string>();
        try
        {
            string? src = null;
            if (s.VisualsEnabled)
            {
                var dir = Path.Combine(AppContext.BaseDirectory, "builtin");
                if (Directory.Exists(dir))
                    src = Directory.GetFiles(dir, $"prefix-visuals-{mc}-{loader}-*.jar").FirstOrDefault();
            }

            var store = ModStore.StoreDir;
            Directory.CreateDirectory(store);

            // Fabric API нужен моду; если он уже есть (например, в сборке), второй раз не ставим
            if (src != null && loader == "fabric" && Directory.GetFiles(store, "fabric-api*.jar").Length == 0)
                await Modrinth.InstallAsync(FabricApiProject, mc, "fabric", store);

            ModStore.Activate();

            if (src != null) File.Copy(src, Path.Combine(ModStore.ModsDir, "prefix-visuals.jar"), true);
            else if (s.VisualsEnabled && loader != "vanilla")
                notes.Add($"Мода Prefix Visuals для {mc} ({loader}) пока нет — подключены только текстуры");
        }
        catch (Exception ex) { notes.Add("Prefix Visuals: " + ex.Message); }

        var tn = TexturePack.Sync();
        if (tn != null) notes.Add(tn);
        return notes.Count == 0 ? null : string.Join(". ", notes);
    }
}
