using System.Text.Json;
using System.Text.Json.Serialization;

namespace PrefixLauncher.Services;

public class Account
{
    public string Type { get; set; } = "offline"; // offline | microsoft
    public string Name { get; set; } = "";
    [JsonIgnore] public string Label => Type == "microsoft" ? "Microsoft" : "Офлайн";
    [JsonIgnore] public string Icon => Type == "microsoft" ? "🪟" : "👤";
}

public class AppSettings
{
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PrefixLauncher");
    static readonly string FilePath = Path.Combine(Dir, "settings.json");
    public static AppSettings Current { get; } = Load();

    public int RamMb { get; set; } = 4096;
    public string GameDir { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".prefixlauncher");
    public string Accent { get; set; } = "#A855F7";
    public string LastVersion { get; set; } = "";
    public string Loader { get; set; } = "vanilla"; // vanilla | fabric
    public List<Account> Accounts { get; set; } = new();
    public int SelectedAccount { get; set; } = -1;
    public string Token { get; set; } = "";
    public string AuthName { get; set; } = "";
    public string AuthRole { get; set; } = "";
    public string FriendsToken { get; set; } = "";
    public string FriendsCode { get; set; } = "";
    public long LastNotifId { get; set; } = 0;
    /// Пускать друзей без Microsoft-аккаунта в открытый мир (мод отключает проверку Mojang для LAN-мира).
    public bool AllowOfflineFriends { get; set; } = false;
    public bool SkinSlim { get; set; } = false;
    public bool VisualsEnabled { get; set; } = true;
    public bool OptimizeGame { get; set; } = true;
    /// Снимать лимит FPS при каждом запуске: maxFps = без ограничения и выключенная вертикальная синхронизация.
    public bool UnlockFps { get; set; } = true;
    /// Проверять обновления лаунчера при запуске.
    public bool AutoUpdate { get; set; } = true;
    public string Language { get; set; } = "ru";
    /// Расположение кнопок: bottom, top, left, compact.
    public string Layout { get; set; } = "bottom";
    public bool Animations { get; set; } = true;
    public string CurseForgeKey { get; set; } = "";
    public string ActivePack { get; set; } = "";
    public List<ServerEntry> Servers { get; set; } = new();
    public Dictionary<string, string> LoaderVersions { get; set; } = new();

    [JsonIgnore]
    public Account? Selected => SelectedAccount >= 0 && SelectedAccount < Accounts.Count ? Accounts[SelectedAccount] : null;

    static AppSettings Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { }
        return new();
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }
}
