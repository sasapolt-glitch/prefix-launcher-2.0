// Prefix Friends Server — сервер друзей и уведомлений для Prefix Launcher.
// Не требует сторонних пакетов. Данные лежат в friends-data.json рядом с программой.
// Запуск: dotnet run   (по умолчанию слушает http://0.0.0.0:5001, порт можно сменить: dotnet run --urls http://0.0.0.0:5050)
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
if (builder.Configuration["urls"] == null && Environment.GetEnvironmentVariable("ASPNETCORE_URLS") == null)
    builder.WebHost.UseUrls("http://0.0.0.0:5001");
var app = builder.Build();

var store = new Store(Path.Combine(AppContext.BaseDirectory, "friends-data.json"));
var limiter = new Limiter();
int relayPort = int.TryParse(Environment.GetEnvironmentVariable("RELAY_PORT"), out var rp) ? rp : 25600;
var relay = new RelayServer(store, limiter, relayPort);
relay.Start();

static string Sha256Hex(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
static IResult Err(int code, string msg) => Results.Json(new { error = msg }, statusCode: code);
var McName = new Regex("^[A-Za-z0-9_]{3,16}$", RegexOptions.Compiled);
var HostRe = new Regex(@"^[A-Za-z0-9\.\-_:\[\]]{1,100}$", RegexOptions.Compiled);
var KeyRe = new Regex("^[0-9a-f]{64}$", RegexOptions.Compiled);
var CodeRe = new Regex("^PX-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}$", RegexOptions.Compiled);

// Код друга выводится из ключа устройства: один компьютер = один код, сменить его нельзя.
static string MakeCode(string keyHash)
{
    const string alpha = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    var b = Convert.FromHexString(keyHash);
    var sb = new StringBuilder();
    for (int i = 0; i < 8; i++) sb.Append(alpha[b[i] & 31]);
    return $"PX-{sb.ToString(0, 4)}-{sb.ToString(4, 4)}";
}

Device? Auth(HttpRequest req)
{
    var h = req.Headers.Authorization.ToString();
    if (!h.StartsWith("Bearer ", StringComparison.Ordinal)) return null;
    var th = Sha256Hex(h[7..].Trim());
    lock (store.Lock) return store.Data.Devices.Values.FirstOrDefault(d => d.TokenHash == th);
}

string ClientIp(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "?";

// ---------- регистрация устройства ----------
app.MapPost("/api/device/register", (HttpContext ctx, RegisterReq r) =>
{
    if (!limiter.Allow("reg:" + ClientIp(ctx), 15, TimeSpan.FromMinutes(1))) return Err(429, "Слишком много попыток, подожди минуту");
    if (r.DeviceKey == null || !KeyRe.IsMatch(r.DeviceKey)) return Err(400, "Неверный ключ устройства");
    var keyHash = Sha256Hex(r.DeviceKey);
    var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    lock (store.Lock)
    {
        var code = MakeCode(keyHash);
        if (!store.Data.Devices.TryGetValue(code, out var d))
        {
            d = new Device { Code = code, KeyHash = keyHash, Created = DateTime.UtcNow };
            store.Data.Devices[code] = d;
        }
        else if (d.KeyHash != keyHash) return Err(409, "Конфликт ID, обратись к администратору");
        d.TokenHash = Sha256Hex(token);     // повторный вход с того же ПК выдаёт новый токен
        d.LastSeen = DateTime.UtcNow;
        store.Save();
        return Results.Json(new { token, code = d.Code });
    }
});

// ---------- присутствие: ник и сервер, на котором играет ----------
app.MapPost("/api/presence", (HttpContext ctx, PresenceReq r) =>
{
    var d = Auth(ctx.Request); if (d == null) return Err(401, "Нужно войти заново");
    lock (store.Lock)
    {
        if (r.Name != null && McName.IsMatch(r.Name)) d.Name = r.Name;
        d.Playing = r.Playing;
        d.Server = r.Playing && r.Server != null && HostRe.IsMatch(r.Server) ? r.Server : null;
        d.LastSeen = DateTime.UtcNow;
        store.Save(throttled: true);
    }
    return Results.Json(new { ok = true });
});

// ---------- друзья + уведомления одним запросом ----------
app.MapGet("/api/sync", (HttpContext ctx) =>
{
    var d = Auth(ctx.Request); if (d == null) return Err(401, "Нужно войти заново");
    lock (store.Lock)
    {
        d.LastSeen = DateTime.UtcNow;
        var now = DateTime.UtcNow;
        var friends = store.Data.Friendships
            .Where(f => f.A == d.Code || f.B == d.Code)
            .Select(f => f.A == d.Code ? f.B : f.A)
            .Where(c => store.Data.Devices.ContainsKey(c))
            .Select(c => store.Data.Devices[c])
            .Select(f =>
            {
                var online = (now - f.LastSeen).TotalSeconds < 50;
                // адрес сервера отдаём только друзьям, и только пока друг онлайн
                return new { code = f.Code, name = f.Name, online, playing = online && f.Playing, server = online && f.Playing ? f.Server : null, lan = online && relay.IsHosting(f.Code) };
            })
            .OrderByDescending(x => x.online).ThenBy(x => x.name).ToList();

        var notifs = store.Data.Notifs
            .Where(n => n.To == d.Code)
            .OrderByDescending(n => n.Id).Take(50)
            .Select(n => new { id = n.Id, type = n.Type, fromCode = n.From, fromName = n.FromName, text = n.Text, at = n.At, read = n.Read, state = n.State })
            .ToList();
        return Results.Json(new { me = new { code = d.Code, name = d.Name }, friends, notifications = notifs });
    }
});

// ---------- заявка в друзья ----------
app.MapPost("/api/friends/request", (HttpContext ctx, CodeReq r) =>
{
    var d = Auth(ctx.Request); if (d == null) return Err(401, "Нужно войти заново");
    if (!limiter.Allow("req:" + d.Code, 20, TimeSpan.FromMinutes(1))) return Err(429, "Слишком много заявок, подожди минуту");
    var code = (r.Code ?? "").Trim().ToUpperInvariant();
    if (!CodeRe.IsMatch(code)) return Err(400, "Неверный формат ID. Пример: PX-7F3K-92QD");
    if (code == d.Code) return Err(400, "Это твой собственный ID");
    lock (store.Lock)
    {
        if (!store.Data.Devices.TryGetValue(code, out var target)) return Err(404, "Игрок с таким ID не найден");
        if (store.AreFriends(d.Code, code)) return Err(409, "Вы уже друзья");

        // встречная заявка: если он уже звал нас, просто принимаем
        var incoming = store.Data.Notifs.FirstOrDefault(n => n.Type == "friend_request" && n.State == "pending" && n.From == code && n.To == d.Code);
        if (incoming != null)
        {
            incoming.State = "accepted"; incoming.Read = true;
            store.AddFriends(d.Code, code);
            store.Push(code, "friend_accepted", d.Code, d.Name, $"{DisplayName(d)} принял(а) твою заявку в друзья");
            store.Save();
            return Results.Json(new { ok = true, accepted = true });
        }
        if (store.Data.Notifs.Any(n => n.Type == "friend_request" && n.State == "pending" && n.From == d.Code && n.To == code))
            return Err(409, "Заявка уже отправлена, жди ответа");
        if (store.Data.Notifs.Count(n => n.To == code && n.State == "pending") >= 100) return Err(429, "У игрока слишком много неотвеченных заявок");

        store.Push(code, "friend_request", d.Code, d.Name, $"{DisplayName(d)} хочет добавить тебя в друзья", "pending");
        store.Save();
        return Results.Json(new { ok = true, accepted = false });
    }
});

static string DisplayName(Device d) => string.IsNullOrEmpty(d.Name) ? d.Code : d.Name;

// ---------- ответ на заявку ----------
app.MapPost("/api/notifications/{id:long}/{action}", (HttpContext ctx, long id, string action) =>
{
    var d = Auth(ctx.Request); if (d == null) return Err(401, "Нужно войти заново");
    lock (store.Lock)
    {
        var n = store.Data.Notifs.FirstOrDefault(x => x.Id == id && x.To == d.Code);   // чужие уведомления трогать нельзя
        if (n == null) return Err(404, "Уведомление не найдено");
        switch (action)
        {
            case "read": n.Read = true; break;
            case "accept":
            case "decline":
                if (n.Type != "friend_request" || n.State != "pending") return Err(409, "На эту заявку уже отвечено");
                n.Read = true;
                if (action == "accept")
                {
                    n.State = "accepted";
                    store.AddFriends(d.Code, n.From);
                    store.Push(n.From, "friend_accepted", d.Code, d.Name, $"{DisplayName(d)} принял(а) твою заявку в друзья");
                }
                else n.State = "declined";   // отправителю об отказе не сообщаем
                break;
            case "delete": store.Data.Notifs.Remove(n); break;
            default: return Err(400, "Неизвестное действие");
        }
        store.Save();
    }
    return Results.Json(new { ok = true });
});

app.MapPost("/api/notifications/read-all", (HttpContext ctx) =>
{
    var d = Auth(ctx.Request); if (d == null) return Err(401, "Нужно войти заново");
    lock (store.Lock) { foreach (var n in store.Data.Notifs.Where(x => x.To == d.Code && x.Type != "friend_request")) n.Read = true; store.Save(); }
    return Results.Json(new { ok = true });
});

// ---------- заход в одиночный мир друга через ретранслятор ----------
app.MapPost("/api/relay/join", (HttpContext ctx, CodeReq r) =>
{
    var d = Auth(ctx.Request); if (d == null) return Err(401, "Нужно войти заново");
    if (!limiter.Allow("join:" + d.Code, 30, TimeSpan.FromMinutes(1))) return Err(429, "Слишком много попыток, подожди минуту");
    var code = (r.Code ?? "").Trim().ToUpperInvariant();
    if (!CodeRe.IsMatch(code)) return Err(400, "Неверный ID");
    bool friends;
    lock (store.Lock) friends = store.AreFriends(d.Code, code);
    if (!friends) return Err(403, "Этот игрок не в твоих друзьях");
    var grant = relay.CreateGrant(d.Code, code);
    if (grant == null) return Err(409, "Друг не открыл мир для друзей");
    return Results.Json(new { grant, relayPort = relay.Port });
});

// ---------- удалить из друзей ----------
app.MapDelete("/api/friends/{code}", (HttpContext ctx, string code) =>
{
    var d = Auth(ctx.Request); if (d == null) return Err(401, "Нужно войти заново");
    lock (store.Lock)
    {
        store.Data.Friendships.RemoveAll(f => (f.A == d.Code && f.B == code) || (f.B == d.Code && f.A == code));
        store.Save();
    }
    return Results.Json(new { ok = true });
});

app.MapGet("/", () => "Prefix Friends Server работает");
app.Lifetime.ApplicationStopping.Register(() => store.Save());
app.Run();

// ====================== модели и хранилище ======================
record RegisterReq(string? DeviceKey);
record PresenceReq(string? Name, bool Playing, string? Server);
record CodeReq(string? Code);

class Device
{
    public string Code { get; set; } = "";
    public string KeyHash { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public string Name { get; set; } = "";
    public DateTime Created { get; set; }
    public DateTime LastSeen { get; set; }
    public bool Playing { get; set; }
    public string? Server { get; set; }
}
class Friendship { public string A { get; set; } = ""; public string B { get; set; } = ""; }
class Notif
{
    public long Id { get; set; }
    public string To { get; set; } = "";
    public string Type { get; set; } = "";
    public string From { get; set; } = "";
    public string FromName { get; set; } = "";
    public string Text { get; set; } = "";
    public DateTime At { get; set; }
    public bool Read { get; set; }
    public string State { get; set; } = "";
}
class Db
{
    public Dictionary<string, Device> Devices { get; set; } = new();
    public List<Friendship> Friendships { get; set; } = new();
    public List<Notif> Notifs { get; set; } = new();
    public long NextId { get; set; } = 1;
}

class Store
{
    public readonly object Lock = new();
    public Db Data { get; private set; }
    readonly string _path;
    DateTime _lastSave = DateTime.MinValue;

    public Store(string path)
    {
        _path = path;
        try { Data = File.Exists(path) ? JsonSerializer.Deserialize<Db>(File.ReadAllText(path)) ?? new Db() : new Db(); }
        catch { Data = new Db(); }
    }

    public bool AreFriends(string a, string b) => Data.Friendships.Any(f => (f.A == a && f.B == b) || (f.A == b && f.B == a));
    public void AddFriends(string a, string b) { if (!AreFriends(a, b)) Data.Friendships.Add(new Friendship { A = a, B = b }); }

    public void Push(string to, string type, string from, string fromName, string text, string state = "")
    {
        Data.Notifs.Add(new Notif { Id = Data.NextId++, To = to, Type = type, From = from, FromName = fromName, Text = text, At = DateTime.UtcNow, State = state });
        // держим не больше 200 уведомлений на игрока
        var mine = Data.Notifs.Where(n => n.To == to).OrderBy(n => n.Id).ToList();
        for (int i = 0; i < mine.Count - 200; i++) Data.Notifs.Remove(mine[i]);
    }

    // Пишем на диск сразу; частые обновления присутствия — не чаще раза в 20 секунд
    public void Save(bool throttled = false)
    {
        if (throttled && (DateTime.UtcNow - _lastSave).TotalSeconds < 20) return;
        _lastSave = DateTime.UtcNow;
        try
        {
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Data));
            File.Move(tmp, _path, true);
        }
        catch { }
    }
}

class Limiter
{
    readonly Dictionary<string, (int Count, DateTime Start)> _m = new();
    public bool Allow(string key, int max, TimeSpan window)
    {
        lock (_m)
        {
            var now = DateTime.UtcNow;
            if (_m.Count > 5000) foreach (var k in _m.Where(x => now - x.Value.Start > window).Select(x => x.Key).ToList()) _m.Remove(k);
            if (!_m.TryGetValue(key, out var e) || now - e.Start > window) e = (0, now);
            e.Count++;
            _m[key] = e;
            return e.Count <= max;
        }
    }
}
