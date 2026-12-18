using System.Text.Json;
using System.Text.Json.Nodes;

namespace PrefixLauncher.Services;

/// Фиолетовые текстуры интерфейса (сердца, броня, еда, прицел, хотбар, опыт). Работают на любом загрузчике.
/// Лаунчер сам кладёт пак в resourcepacks и включает его в options.txt при каждом запуске.
public static class TexturePack
{
    const string PackFile = "PrefixTextures.zip";
    const string PackId = "file/PrefixTextures.zip";

    // Мод в игре может выключить текстуры (config/prefix-visuals.json -> "textures": false)
    static bool WantedByMod()
    {
        try
        {
            var p = Path.Combine(AppSettings.Current.GameDir, "config", "prefix-visuals.json");
            if (!File.Exists(p)) return true;
            using var d = JsonDocument.Parse(File.ReadAllText(p));
            return !(d.RootElement.TryGetProperty("textures", out var t) && t.ValueKind == JsonValueKind.False);
        }
        catch { return true; }
    }

    public static string? Sync()
    {
        try
        {
            var s = AppSettings.Current;
            var want = s.VisualsEnabled && WantedByMod();
            Directory.CreateDirectory(s.GameDir);

            if (want)
            {
                var src = Path.Combine(AppContext.BaseDirectory, "Assets", PackFile);
                if (!File.Exists(src)) return "Текстуры Prefix не найдены в установке лаунчера";
                var dir = Path.Combine(s.GameDir, "resourcepacks");
                Directory.CreateDirectory(dir);
                File.Copy(src, Path.Combine(dir, PackFile), true);
            }
            SetInOptions(Path.Combine(s.GameDir, "options.txt"), want);
            return null;
        }
        catch (Exception ex) { return "Текстуры Prefix: " + ex.Message; }
    }

    static List<string> ReadList(string line, string prefix)
    {
        var list = new List<string>();
        try
        {
            var arr = JsonNode.Parse(line.Substring(prefix.Length))?.AsArray();
            if (arr != null) foreach (var n in arr) if (n != null) list.Add(n.GetValue<string>());
        }
        catch { }
        return list;
    }

    static void SetInOptions(string file, bool enable)
    {
        var lines = File.Exists(file) ? File.ReadAllLines(file).ToList() : new List<string>();

        const string P = "resourcePacks:";
        var idx = lines.FindIndex(l => l.StartsWith(P));
        var packs = idx >= 0 ? ReadList(lines[idx], P) : new List<string> { "vanilla" };
        packs.RemoveAll(x => x == PackId);
        if (enable) packs.Add(PackId);
        var line = P + JsonSerializer.Serialize(packs);
        if (idx >= 0) lines[idx] = line; else lines.Add(line);

        const string B = "incompatibleResourcePacks:";
        var bi = lines.FindIndex(l => l.StartsWith(B));
        if (bi >= 0)
        {
            var bad = ReadList(lines[bi], B);
            bad.RemoveAll(x => x == PackId);
            lines[bi] = B + JsonSerializer.Serialize(bad);
        }
        File.WriteAllLines(file, lines);
    }
}
