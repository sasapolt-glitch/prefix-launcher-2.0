namespace PrefixLauncher.Services;

/// Встроенный мод Prefix Visuals: для каждой версии и загрузчика свой файл builtin/prefix-visuals-{версия}-{загрузчик}-*.jar.
/// Лаунчер сам кладёт подходящий файл в папку mods при каждом запуске, поэтому удаление из папки игры ничего не меняет.
/// Отключается только в настройках лаунчера.
public static class BuiltinMods
{
    const string FabricApiProject = "P7dR8mSH";

    public static string? Find(string mc, string loader)
    {
        // Quilt запускает Fabric-моды, поэтому для него берём fabric-сборку
        if (loader == "quilt") loader = "fabric";
        var dir = Path.Combine(AppContext.BaseDirectory, "builtin");
        return Directory.Exists(dir)
            ? Directory.GetFiles(dir, $"prefix-visuals-{mc}-{loader}-*.jar").FirstOrDefault()
            : null;
    }

    public static bool Has(string mc, string loader) => Find(mc, loader) != null;

    public static async Task<string?> PrepareAsync(string mc, string loader)
    {
        var s = AppSettings.Current;
        var notes = new List<string>();
        try
        {
            string? src = null;
            if (s.VisualsEnabled) src = Find(mc, loader);

            var store = ModStore.StoreDir;
            Directory.CreateDirectory(store);

            // Fabric API нужен моду; если он уже есть (например, в сборке), второй раз не ставим
            // Если скачать не вышло, мод всё равно кладём: без Fabric API игра сама напишет, чего не хватает
            if (src != null && (loader == "fabric" || loader == "quilt") && Directory.GetFiles(store, "fabric-api*.jar").Length == 0)
            {
                try { await Modrinth.InstallAsync(FabricApiProject, mc, "fabric", store); }
                catch (Exception ex) { notes.Add("Не удалось скачать Fabric API (нужен для меню): " + ex.Message); }
            }

            ModStore.Activate();

            if (src != null) File.Copy(src, Path.Combine(ModStore.ModsDir, "prefix-visuals.jar"), true);
            else if (s.VisualsEnabled && loader != "vanilla")
                notes.Add(loader == "fabric" || loader == "quilt"
                    ? $"Меню визуалов (RShift) есть только для Minecraft 1.21.1, 1.21.4 и 1.21.5, для {mc} подключены только текстуры"
                    : $"Мода Prefix Visuals для {mc} ({loader}) нет — подключены только текстуры");
        }
        catch (Exception ex) { notes.Add("Prefix Visuals: " + ex.Message); }

        var tn = TexturePack.Sync();
        if (tn != null) notes.Add(tn);
        return notes.Count == 0 ? null : string.Join(". ", notes);
    }
}
