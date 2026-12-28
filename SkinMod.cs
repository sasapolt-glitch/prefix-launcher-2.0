using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace PrefixLauncher.Services;

/// Чтобы скин офлайн-ника был виден в игре, нужен мод CustomSkinLoader. Лаунчер ставит его сам.
public static class SkinMod
{
    public const string JarName = "prefix-skinloader.jar";
    public static string ApiBase = "https://api.modrinth.com/v2";   // подменяется только в тестах

    public static string SkinPath(string gameDir, string nick) =>
        Path.Combine(gameDir, "CustomSkinLoader", "LocalSkin", "skins", nick + ".png");

    /// Ставит или убирает мод перед запуском. Возвращает пояснение, если скин в игре не появится.
    public static async Task<string?> SyncAsync(HttpClient http, string gameDir, string modsDir, string mcVersion, string loader, string? offlineNick)
    {
        try
        {
            var target = Path.Combine(modsDir, JarName);
            var wanted = offlineNick != null && (loader == "fabric" || loader == "quilt") && File.Exists(SkinPath(gameDir, offlineNick));
            // игрок уже поставил CustomSkinLoader сам: второй копии не нужно
            var own = Directory.Exists(modsDir) && Directory.EnumerateFiles(modsDir, "*.jar").Any(f =>
                Path.GetFileName(f) != JarName && Path.GetFileName(f).Contains("CustomSkinLoader", StringComparison.OrdinalIgnoreCase));

            if (!wanted || own)
            {
                if (File.Exists(target)) File.Delete(target);
                return null;
            }

            var cache = Path.Combine(gameDir, "skinloader-cache", mcVersion + ".jar");
            if (!File.Exists(cache)) await DownloadAsync(http, mcVersion, cache);
            Directory.CreateDirectory(modsDir);
            File.Copy(cache, target, true);
            return null;
        }
        catch (Exception ex) { return "Скин в игре не появится: " + ex.Message; }
    }

    static async Task DownloadAsync(HttpClient http, string mcVersion, string dest)
    {
        var url = $"{ApiBase}/project/customskinloader/version?loaders={Uri.EscapeDataString("[\"fabric\"]")}" +
                  $"&game_versions={Uri.EscapeDataString($"[\"{mcVersion}\"]")}";
        using var doc = JsonDocument.Parse(await http.GetStringAsync(url));
        if (doc.RootElement.GetArrayLength() == 0) throw new Exception($"для {mcVersion} нет мода CustomSkinLoader");

        var files = doc.RootElement[0].GetProperty("files").EnumerateArray().ToList();
        var file = files.FirstOrDefault(f => f.TryGetProperty("primary", out var p) && p.GetBoolean());
        if (file.ValueKind == JsonValueKind.Undefined) file = files[0];

        var bytes = await http.GetByteArrayAsync(file.GetProperty("url").GetString());
        if (file.TryGetProperty("hashes", out var h) && h.TryGetProperty("sha1", out var sha)
            && !Convert.ToHexString(SHA1.HashData(bytes)).Equals(sha.GetString(), StringComparison.OrdinalIgnoreCase))
            throw new Exception("мод скинов скачался с ошибкой");

        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        await File.WriteAllBytesAsync(dest + ".part", bytes);
        File.Move(dest + ".part", dest, true);
    }
}
