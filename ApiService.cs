using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace PrefixLauncher.Services;

public record AuthResult(string Token, string Name, string Role);

public record NewsItem(int Id, string Title, string Text, string Author, DateTime Date)
{
    public string When => Date.ToLocalTime().ToString("dd.MM.yyyy HH:mm");
}

public static class ApiService
{
    // Адрес сервера лаунчера. Когда сервер будет в интернете, замени на свой адрес, например "https://prefix.example.com"
    public const string ServerUrl = "http://localhost:5000";

    static readonly HttpClient Http = new() { BaseAddress = new Uri(ServerUrl), Timeout = TimeSpan.FromSeconds(15) };

    static HttpRequestMessage Req(HttpMethod method, string url, object? body = null, bool auth = false)
    {
        var r = new HttpRequestMessage(method, url);
        if (body != null) r.Content = JsonContent.Create(body);
        if (auth) r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", AppSettings.Current.Token);
        return r;
    }

    static async Task<T> Send<T>(HttpRequestMessage req)
    {
        HttpResponseMessage res;
        try { res = await Http.SendAsync(req); }
        catch { throw new Exception("Нет связи с сервером лаунчера"); }

        if (!res.IsSuccessStatusCode)
        {
            var msg = res.StatusCode == System.Net.HttpStatusCode.Unauthorized ? "Нужно войти заново" : "Ошибка сервера";
            try
            {
                var e = await res.Content.ReadFromJsonAsync<JsonElement>();
                if (e.TryGetProperty("error", out var p)) msg = p.GetString() ?? msg;
            }
            catch { }
            throw new Exception(msg);
        }
        return (await res.Content.ReadFromJsonAsync<T>())!;
    }

    static void SaveAuth(AuthResult r)
    {
        var s = AppSettings.Current;
        s.Token = r.Token; s.AuthName = r.Name; s.AuthRole = r.Role;
        s.Save();
    }

    public static async Task LoginAsync(string user, string pass) =>
        SaveAuth(await Send<AuthResult>(Req(HttpMethod.Post, "/api/login", new { username = user, password = pass })));

    public static async Task RegisterAsync(string user, string pass) =>
        SaveAuth(await Send<AuthResult>(Req(HttpMethod.Post, "/api/register", new { username = user, password = pass })));

    public static async Task MeAsync() =>
        SaveAuth(await Send<AuthResult>(Req(HttpMethod.Get, "/api/me", null, true)));

    public static Task<List<NewsItem>> NewsAsync() =>
        Send<List<NewsItem>>(Req(HttpMethod.Get, "/api/news"));

    public static async Task PostNewsAsync(string title, string text) =>
        await Send<JsonElement>(Req(HttpMethod.Post, "/api/news", new { title, text }, true));

    public static async Task DeleteNewsAsync(int id) =>
        await Send<JsonElement>(Req(HttpMethod.Delete, $"/api/news/{id}", null, true));
}
