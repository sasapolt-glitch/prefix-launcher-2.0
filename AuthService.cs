using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;

namespace PrefixLauncher.Services;

public static class AuthService
{
    public static async Task<MSession> GetSessionAsync(Account acc)
    {
        if (acc.Type == "offline")
            return MSession.CreateOfflineSession(acc.Name);

        // Microsoft: тихий вход по сохранённому токену, иначе откроется окно входа
        var handler = JELoginHandlerBuilder.BuildDefault();
        return await handler.Authenticate();
    }

    public static async Task<Account> LoginMicrosoftAsync()
    {
        var handler = JELoginHandlerBuilder.BuildDefault();
        var session = await handler.Authenticate();
        return new Account { Type = "microsoft", Name = session.Username ?? "Player" };
    }
}
