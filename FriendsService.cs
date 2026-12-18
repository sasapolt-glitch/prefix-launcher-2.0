using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;

namespace PrefixLauncher.Services;

public record FriendDto(string Code, string Name, bool Online, bool Playing, string? Server, bool Lan);
public record NotifDto(long Id, string Type, string FromCode, string FromName, string Text, DateTime At, bool Read, string State);
public record MeDto(string Code, string Name);
public record SyncDto(MeDto Me, List<FriendDto> Friends, List<NotifDto> Notifications);
record RegisterDto(string Token, string Code);
record RelayJoinDto(string Grant, int RelayPort);

/// Строка списка друзей.
public class FriendVm
{
    static readonly Brush Green = Frozen(Color.FromRgb(74, 222, 128));
    static readonly Brush Blue = Frozen(Color.FromRgb(147, 197, 253));
    static readonly Brush Gray = Frozen(Color.FromRgb(110, 105, 125));
    static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    public FriendDto Dto { get; }
    public FriendVm(FriendDto d) => Dto = d;

    public string Name => string.IsNullOrEmpty(Dto.Name) ? Dto.Code : Dto.Name;
    public string Code => Dto.Code;
    public string Status => !Dto.Online ? "не в сети"
        : !Dto.Playing ? "в лаунчере"
        : !string.IsNullOrEmpty(Dto.Server) ? "играет на " + Dto.Server
        : Dto.Lan ? "открыл свой мир для друзей"
        : "в игре (мир или меню)";
    public Brush Dot => Dto.Playing ? Green : Dto.Online ? Blue : Gray;
    public Visibility JoinVisible => string.IsNullOrEmpty(Dto.Server) && !Dto.Lan ? Visibility.Collapsed : Visibility.Visible;
}

/// Строка списка уведомлений.
public class NotifVm
{
    public NotifDto Dto { get; }
    public NotifVm(NotifDto d) => Dto = d;

    public string Text => Dto.Text;
    public string When => Dto.At.ToLocalTime().ToString("dd.MM HH:mm");
    public bool IsPending => Dto.Type == "friend_request" && Dto.State == "pending";
    public Visibility ButtonsVisible => IsPending ? Visibility.Visible : Visibility.Collapsed;
    public Visibility StateVisible => !IsPending && Dto.State != "" ? Visibility.Visible : Visibility.Collapsed;
    public Visibility UnreadVisible => Dto.Read ? Visibility.Collapsed : Visibility.Visible;
    public string StateText => Dto.State switch { "accepted" => "Принято", "declined" => "Отклонено", _ => "" };
}

/// Друзья, заявки и присутствие. Ходит на сервер друзей (FriendsServer), не на основной сервер лаунчера.
public static class FriendsService
{
    // Адрес сервера друзей. Когда выложишь его в интернет, замени на свой (лучше https://...)
    public const string FriendsUrl = "http://localhost:5001";
    // Порт ретранслятора на том же сервере (переменная RELAY_PORT у сервера друзей, по умолчанию 25600)
    public const int RelayPort = 25600;

    static readonly HttpClient Http = new() { BaseAddress = new Uri(FriendsUrl), Timeout = TimeSpan.FromSeconds(10) };
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    static readonly SemaphoreSlim RegLock = new(1, 1);
    static CancellationTokenSource? _cts;
    static string _lastModJson = "";

    public static string MyCode => AppSettings.Current.FriendsCode;
    public static IReadOnlyList<FriendDto> Friends { get; private set; } = Array.Empty<FriendDto>();
    public static IReadOnlyList<NotifDto> Notifications { get; private set; } = Array.Empty<NotifDto>();
    public static bool Connected { get; private set; }
    public static string LastError { get; private set; } = "";
    public static int Badge => Notifications.Count(n => !n.Read);
    public static event Action? Changed;

    static void RaiseChanged() => Application.Current?.Dispatcher.Invoke(() => Changed?.Invoke());

    // ---------- запуск и остановка фонового опроса ----------

    public static void Start()
    {
        if (_cts != null) return;
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;
        _ = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                await PushPresenceAsync();
                await RefreshAsync();
                try { await Task.Delay(TimeSpan.FromSeconds(8), ct); } catch { break; }
            }
        });
    }

    public static void Stop() { _cts?.Cancel(); _cts = null; }

    // ---------- запросы ----------

    static async Task EnsureRegisteredAsync()
    {
        if (!string.IsNullOrEmpty(AppSettings.Current.FriendsToken)) return;
        await RegLock.WaitAsync();
        try
        {
            if (!string.IsNullOrEmpty(AppSettings.Current.FriendsToken)) return;
            HttpResponseMessage res;
            try { res = await Http.PostAsJsonAsync("/api/device/register", new { deviceKey = DeviceId.Key }); }
            catch { throw new Exception("Нет связи с сервером друзей"); }
            if (!res.IsSuccessStatusCode) throw new Exception(await ReadError(res));
            var r = (await res.Content.ReadFromJsonAsync<RegisterDto>(Json))!;
            var s = AppSettings.Current;
            s.FriendsToken = r.Token; s.FriendsCode = r.Code;
            s.Save();
        }
        finally { RegLock.Release(); }
    }

    static async Task<string> ReadError(HttpResponseMessage res)
    {
        var msg = res.StatusCode == System.Net.HttpStatusCode.Unauthorized ? "Нужно войти заново" : "Ошибка сервера друзей";
        try
        {
            var e = await res.Content.ReadFromJsonAsync<JsonElement>();
            if (e.TryGetProperty("error", out var p)) msg = p.GetString() ?? msg;
        }
        catch { }
        return msg;
    }

    static async Task<T> CallAsync<T>(HttpMethod method, string url, object? body = null, bool retried = false)
    {
        await EnsureRegisteredAsync();
        using var req = new HttpRequestMessage(method, url);
        if (body != null) req.Content = JsonContent.Create(body);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AppSettings.Current.FriendsToken);

        HttpResponseMessage res;
        try { res = await Http.SendAsync(req); }
        catch { throw new Exception("Нет связи с сервером друзей"); }

        // токен устарел (например, сервер сбросили): тот же ПК получит новый токен и тот же ID
        if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized && !retried)
        {
            AppSettings.Current.FriendsToken = "";
            return await CallAsync<T>(method, url, body, true);
        }
        if (!res.IsSuccessStatusCode) throw new Exception(await ReadError(res));
        return (await res.Content.ReadFromJsonAsync<T>(Json))!;
    }

    // ---------- присутствие ----------

    // Мод пишет prefix_presence.json: на каком сервере игрок сейчас (даже если зашёл через «Сетевую игру»)
    static (bool Playing, string? Server) ReadPresence()
    {
        var playing = LaunchController.InGame;
        if (!playing) return (false, null);
        var server = LaunchController.LaunchedServer;
        try
        {
            var f = Path.Combine(AppSettings.Current.GameDir, "prefix_presence.json");
            if (File.Exists(f) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalSeconds < 30)
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(f));
                server = doc.RootElement.TryGetProperty("server", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
            }
        }
        catch { }
        return (true, server);
    }

    public static async Task PushPresenceAsync()
    {
        try
        {
            var (playing, server) = ReadPresence();
            RelayHost.Sync(RelayNet.ReadLanPort());   // держим связь с ретранслятором, пока мир открыт для сети
            await CallAsync<JsonElement>(HttpMethod.Post, "/api/presence",
                new { name = AppSettings.Current.Selected?.Name, playing, server });
        }
        catch { }
    }

    // ---------- синхронизация ----------

    public static async Task RefreshAsync()
    {
        try
        {
            var d = await CallAsync<SyncDto>(HttpMethod.Get, "/api/sync");
            Connected = true;
            LastError = "";
            var s = AppSettings.Current;
            if (d.Me.Code != s.FriendsCode) { s.FriendsCode = d.Me.Code; s.Save(); }
            Friends = d.Friends;
            Notifications = d.Notifications;
            WriteModFile();

            // всплывающее уведомление о новых событиях (один раз для каждого)
            if (d.Notifications.Count > 0 && d.Notifications.Max(n => n.Id) < s.LastNotifId) s.LastNotifId = 0;
            var fresh = d.Notifications.Where(n => !n.Read && n.Id > s.LastNotifId).OrderBy(n => n.Id).ToList();
            if (fresh.Count > 0)
            {
                s.LastNotifId = fresh.Max(n => n.Id);
                s.Save();
                foreach (var n in fresh.Take(3))
                    Notifier.Show(n.Type == "friend_request" ? "Заявка в друзья" : "Друзья", n.Text);
            }
        }
        catch (Exception ex) { Connected = false; LastError = ex.Message; }
        RaiseChanged();
    }

    // ---------- действия ----------

    /// Возвращает true, если вы стали друзьями сразу (друг уже звал вас).
    public static async Task<bool> SendRequestAsync(string code)
    {
        var r = await CallAsync<JsonElement>(HttpMethod.Post, "/api/friends/request", new { code });
        await RefreshAsync();
        return r.TryGetProperty("accepted", out var a) && a.ValueKind == JsonValueKind.True;
    }

    public static async Task RespondAsync(long id, bool accept)
    {
        await CallAsync<JsonElement>(HttpMethod.Post, $"/api/notifications/{id}/{(accept ? "accept" : "decline")}");
        await RefreshAsync();
    }

    public static async Task DeleteNotificationAsync(long id)
    {
        await CallAsync<JsonElement>(HttpMethod.Post, $"/api/notifications/{id}/delete");
        await RefreshAsync();
    }

    public static async Task MarkAllReadAsync()
    {
        await CallAsync<JsonElement>(HttpMethod.Post, "/api/notifications/read-all");
        await RefreshAsync();
    }

    public static async Task RemoveFriendAsync(string code)
    {
        await CallAsync<JsonElement>(HttpMethod.Delete, $"/api/friends/{Uri.EscapeDataString(code)}");
        await RefreshAsync();
    }

    /// Зайти к другу: на его сервер или в его открытый мир.
    public static void Join(FriendDto f)
    {
        var name = string.IsNullOrEmpty(f.Name) ? f.Code : f.Name;
        if (!string.IsNullOrWhiteSpace(f.Server)) { Launch(f.Server); return; }
        if (f.Lan) { _ = JoinWorldAsync(f, name); return; }
        Notifier.Show("Друзья", $"{name} сейчас не на сервере и не открыл мир");
    }

    static async Task JoinWorldAsync(FriendDto f, string name)
    {
        try
        {
            // локальный адрес 127.0.0.1:порт: игра подключается к нему, а лаунчер пересылает трафик через ретранслятор
            var addr = await RelayGuest.StartAsync(f.Code);
            Launch(addr);
        }
        catch (Exception ex) { Notifier.Show("Не удалось зайти к " + name, ex.Message); }
    }

    static void Launch(string address)
    {
        if (LaunchController.Running)
        {
            try { Clipboard.SetText(address); } catch { }
            Notifier.Show("Игра уже запущена", $"Адрес {address} скопирован: зайди через «Сетевая игра»");
            return;
        }
        _ = LaunchController.PlayAsync(address);
    }

    /// Допуск на заход в мир друга через ретранслятор.
    public static async Task<(string Grant, int RelayPort)> RelayJoinAsync(string friendCode)
    {
        var r = await CallAsync<RelayJoinDto>(HttpMethod.Post, "/api/relay/join", new { code = friendCode });
        return (r.Grant, r.RelayPort);
    }

    // ---------- файл для мода ----------

    /// Мод читает prefix_friends.json из папки игры и красит ники друзей в фиолетовый.
    public static void WriteModFile()
    {
        try
        {
            var names = Friends.Where(f => !string.IsNullOrEmpty(f.Name)).Select(f => f.Name).Distinct().ToList();
            var json = JsonSerializer.Serialize(new { names, offlineMode = AppSettings.Current.AllowOfflineFriends });
            var dir = AppSettings.Current.GameDir;
            var path = Path.Combine(dir, "prefix_friends.json");
            if (json == _lastModJson && File.Exists(path)) return;
            Directory.CreateDirectory(dir);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, path, true);
            _lastModJson = json;
        }
        catch { }
    }
}
