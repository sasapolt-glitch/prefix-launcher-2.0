using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

var dataPath = Path.Combine(AppContext.BaseDirectory, "data.json");
var db = Db.Load(dataPath);

// Админ создаётся из appsettings.json (Admin:User / Admin:Password). Пароль в коде не хранится.
var adminUser = app.Configuration["Admin:User"] ?? "cri55577";
var adminPass = app.Configuration["Admin:Password"];
if (!string.IsNullOrWhiteSpace(adminPass))
{
    lock (db)
    {
        var salt = Db.NewSalt();
        var a = db.Users.FirstOrDefault(u => u.Name.Equals(adminUser, StringComparison.OrdinalIgnoreCase));
        if (a == null) { a = new User { Name = adminUser }; db.Users.Add(a); }
        a.Salt = salt; a.Hash = Db.Hash(adminPass, salt); a.Role = "admin";
        db.Save(dataPath);
    }
    Console.WriteLine($"Админ: {adminUser}");
}
else Console.WriteLine("ВНИМАНИЕ: пароль админа не задан. Впиши его в appsettings.json (Admin -> Password) и перезапусти сервер.");

// --- Защита от подбора пароля: 5 неудачных попыток с одного IP на один ник = блок на 15 минут
var fails = new Dictionary<string, (int Count, DateTime Until)>();

bool Locked(string key, out int minutes)
{
    lock (fails)
    {
        if (fails.TryGetValue(key, out var f) && f.Until > DateTime.UtcNow)
        {
            minutes = (int)Math.Ceiling((f.Until - DateTime.UtcNow).TotalMinutes);
            return true;
        }
    }
    minutes = 0;
    return false;
}

void Fail(string key, int max)
{
    lock (fails)
    {
        var count = fails.TryGetValue(key, out var f) && f.Count < max ? f.Count + 1 : 1;
        fails[key] = (count, count >= max ? DateTime.UtcNow.AddMinutes(15) : DateTime.MinValue);
    }
}

void Forget(string key) { lock (fails) fails.Remove(key); }

User? Auth(HttpRequest r)
{
    var h = r.Headers.Authorization.ToString();
    if (!h.StartsWith("Bearer ")) return null;
    var t = h[7..];
    lock (db) return db.Tokens.TryGetValue(t, out var n) ? db.Users.FirstOrDefault(u => u.Name == n) : null;
}

string NewToken(User u)
{
    var t = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    lock (db) { db.Tokens[t] = u.Name; db.Save(dataPath); }
    return t;
}

app.MapPost("/api/register", (Cred c) =>
{
    var name = c.Username ?? ""; var pass = c.Password ?? "";
    if (!Regex.IsMatch(name, "^[A-Za-z0-9_]{3,20}$")) return Results.BadRequest(new { error = "Ник: 3–20 символов, латиница, цифры и _" });
    if (pass.Length < 6 || pass.Length > 64) return Results.BadRequest(new { error = "Пароль: от 6 до 64 символов" });
    if (name.Equals(adminUser, StringComparison.OrdinalIgnoreCase)) return Results.Conflict(new { error = "Этот ник занят" });
    User u;
    lock (db)
    {
        if (db.Users.Any(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return Results.Conflict(new { error = "Этот ник занят" });
        var salt = Db.NewSalt();
        u = new User { Name = name, Salt = salt, Hash = Db.Hash(pass, salt), Role = "user" };
        db.Users.Add(u);
        db.Save(dataPath);
    }
    return Results.Ok(new { token = NewToken(u), name = u.Name, role = u.Role });
});

app.MapPost("/api/login", async (Cred c, HttpContext ctx) =>
{
    var name = (c.Username ?? "").Trim().ToLowerInvariant();
    var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "?";
    var kUser = $"{name}|{ip}";

    if (Locked(kUser, out var wait) || Locked(ip, out wait))
        return Results.Json(new { error = $"Слишком много попыток. Подожди {wait} мин." }, statusCode: 429);

    User? u;
    lock (db) u = db.Users.FirstOrDefault(x => x.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    if (u == null || !Db.Verify(c.Password ?? "", u.Salt, u.Hash))
    {
        Fail(kUser, 5);
        Fail(ip, 30);
        await Task.Delay(500);
        return Results.Json(new { error = "Неверный ник или пароль" }, statusCode: 401);
    }
    Forget(kUser);
    return Results.Ok(new { token = NewToken(u), name = u.Name, role = u.Role });
});

app.MapGet("/api/me", (HttpRequest r) =>
{
    var u = Auth(r);
    if (u == null) return Results.Json(new { error = "Нужно войти заново" }, statusCode: 401);
    return Results.Ok(new { token = r.Headers.Authorization.ToString()[7..], name = u.Name, role = u.Role });
});

app.MapGet("/api/news", () =>
{
    lock (db) return Results.Ok(db.News.OrderByDescending(n => n.Id).Take(50).ToList());
});

app.MapPost("/api/news", (HttpRequest r, NewsIn n) =>
{
    var u = Auth(r);
    if (u == null) return Results.Json(new { error = "Нужно войти заново" }, statusCode: 401);
    if (u.Role != "admin") return Results.Json(new { error = "Только админ может публиковать" }, statusCode: 403);
    var title = (n.Title ?? "").Trim(); var text = (n.Text ?? "").Trim();
    if (title.Length == 0 || text.Length == 0 || title.Length > 100 || text.Length > 2000)
        return Results.BadRequest(new { error = "Заголовок до 100 символов, текст до 2000" });
    lock (db)
    {
        db.News.Add(new NewsItem { Id = db.NextId++, Title = title, Text = text, Author = u.Name, Date = DateTime.UtcNow });
        db.Save(dataPath);
    }
    return Results.Ok(new { ok = true });
});

app.MapDelete("/api/news/{id:int}", (HttpRequest r, int id) =>
{
    var u = Auth(r);
    if (u == null) return Results.Json(new { error = "Нужно войти заново" }, statusCode: 401);
    if (u.Role != "admin") return Results.Json(new { error = "Только админ" }, statusCode: 403);
    lock (db) { db.News.RemoveAll(x => x.Id == id); db.Save(dataPath); }
    return Results.Ok(new { ok = true });
});

app.Run();

record Cred(string? Username, string? Password);
record NewsIn(string? Title, string? Text);

class User
{
    public string Name { get; set; } = "";
    public string Salt { get; set; } = "";
    public string Hash { get; set; } = "";
    public string Role { get; set; } = "user";
}

class NewsItem
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public string Author { get; set; } = "";
    public DateTime Date { get; set; }
}

class Db
{
    public List<User> Users { get; set; } = new();
    public List<NewsItem> News { get; set; } = new();
    public Dictionary<string, string> Tokens { get; set; } = new();
    public int NextId { get; set; } = 1;

    public static Db Load(string path)
    {
        try { if (File.Exists(path)) return JsonSerializer.Deserialize<Db>(File.ReadAllText(path)) ?? new(); }
        catch { }
        return new();
    }

    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this));

    public static string NewSalt() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));

    public static string Hash(string pw, string salt) =>
        Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(pw, Convert.FromBase64String(salt), 100_000, HashAlgorithmName.SHA256, 32));

    public static bool Verify(string pw, string salt, string hash) =>
        CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(Hash(pw, salt)), Convert.FromBase64String(hash));
}
