using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace PrefixLauncher.Services;

/// Общие мелочи для ретранслятора.
public static class RelayNet
{
    public static string RelayHostName => new Uri(FriendsService.FriendsUrl).Host;

    /// Читает строку по одному байту, чтобы не съесть байты игры, идущие сразу за ней.
    public static async Task<string> ReadLineAsync(Stream s, CancellationToken ct, int max = 256)
    {
        var sb = new StringBuilder();
        var b = new byte[1];
        while (true)
        {
            if (await s.ReadAsync(b.AsMemory(0, 1), ct) == 0) throw new EndOfStreamException();
            if (b[0] == (byte)'\n') return sb.ToString().TrimEnd('\r');
            if (sb.Length >= max) throw new InvalidDataException();
            sb.Append((char)b[0]);
        }
    }

    public static Task WriteLineAsync(Stream s, string line) =>
        s.WriteAsync(Encoding.ASCII.GetBytes(line + "\n")).AsTask();

    /// Гоняет байты в обе стороны, пока один из концов не закроется.
    public static async Task Bridge(TcpClient a, TcpClient b)
    {
        Task t1 = Task.CompletedTask, t2 = Task.CompletedTask;
        try
        {
            a.NoDelay = b.NoDelay = true;
            var sa = a.GetStream();
            var sb = b.GetStream();
            t1 = sa.CopyToAsync(sb);
            t2 = sb.CopyToAsync(sa);
            await Task.WhenAny(t1, t2);
        }
        catch { }
        finally { a.Dispose(); b.Dispose(); }
        try { await Task.WhenAll(t1, t2); } catch { }
    }

    /// Порт LAN-мира, который мод видит у этого игрока (0, если мир не открыт для сети).
    public static int ReadLanPort()
    {
        if (!LaunchController.InGame) return 0;
        try
        {
            var f = Path.Combine(AppSettings.Current.GameDir, "prefix_presence.json");
            if (!File.Exists(f) || (DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalSeconds > 30) return 0;
            using var doc = JsonDocument.Parse(File.ReadAllText(f));
            if (doc.RootElement.TryGetProperty("lanPort", out var p) && p.TryGetInt32(out var port) && port is > 0 and < 65536) return port;
        }
        catch { }
        return 0;
    }
}

/// Сторона хоста: пока твой мир открыт для сети, держим связь с ретранслятором.
/// Когда друг заходит, открываем встречное соединение и соединяем его с LAN-портом ТОЛЬКО на этом компьютере (127.0.0.1).
/// Адрес для подключения нам никто не присылает, так что ретранслятор не может заставить лаунчер ходить куда-то ещё.
public static class RelayHost
{
    static readonly object Gate = new();
    static CancellationTokenSource? _cts;
    static int _port;

    public static void Sync(int lanPort)
    {
        lock (Gate)
        {
            _port = lanPort;
            if (lanPort > 0 && _cts == null)
            {
                _cts = new CancellationTokenSource();
                var ct = _cts.Token;
                _ = Task.Run(() => AgentLoop(ct));
            }
            else if (lanPort <= 0 && _cts != null)
            {
                _cts.Cancel();
                _cts = null;
            }
        }
    }

    static async Task AgentLoop(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var token = AppSettings.Current.FriendsToken;
                if (!string.IsNullOrEmpty(token)) await RunOnce(token, ct);
            }
            catch { }
            try { await Task.Delay(5000, ct); } catch { break; }
        }
    }

    static async Task RunOnce(string token, CancellationToken ct)
    {
        using var c = new TcpClient();
        await c.ConnectAsync(RelayNet.RelayHostName, FriendsService.RelayPort, ct);
        c.NoDelay = true;
        var s = c.GetStream();
        await RelayNet.WriteLineAsync(s, "HOST " + token);

        using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            cts.CancelAfter(TimeSpan.FromSeconds(10));
            if (await RelayNet.ReadLineAsync(s, cts.Token) != "OK") return;
        }

        while (!ct.IsCancellationRequested)
        {
            // сервер шлёт PING каждые 20 секунд: тишина дольше минуты значит, что связь пропала
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(60));
            var line = await RelayNet.ReadLineAsync(s, cts.Token);
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[0] == "JOIN" && parts[1].Length is > 0 and <= 64)
            {
                var id = parts[1];
                _ = Task.Run(() => Serve(id));
            }
        }
    }

    static async Task Serve(string sessionId)
    {
        TcpClient? relay = null, game = null;
        try
        {
            int port;
            lock (Gate) port = _port;
            if (port <= 0) return;

            relay = new TcpClient();
            await relay.ConnectAsync(RelayNet.RelayHostName, FriendsService.RelayPort);
            await RelayNet.WriteLineAsync(relay.GetStream(), "DATA " + sessionId);

            game = new TcpClient();
            await game.ConnectAsync(IPAddress.Loopback, port);
            await RelayNet.Bridge(relay, game);
        }
        catch
        {
            relay?.Dispose();
            game?.Dispose();
        }
    }
}

/// Сторона гостя: поднимаем на этом компьютере локальный адрес 127.0.0.1:порт.
/// Игра подключается к нему, а лаунчер пересылает байты через ретранслятор к хосту.
public static class RelayGuest
{
    static TcpListener? _listener;
    static CancellationTokenSource? _cts;

    /// Возвращает адрес для игры, например 127.0.0.1:53211.
    public static async Task<string> StartAsync(string friendCode)
    {
        Stop();
        var (grant, relayPort) = await FriendsService.RelayJoinAsync(friendCode);

        var l = new TcpListener(IPAddress.Loopback, 0);   // только этот компьютер
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        var cts = new CancellationTokenSource();
        _listener = l;
        _cts = cts;

        _ = Task.Run(async () =>
        {
            while (!cts.IsCancellationRequested)
            {
                TcpClient game;
                try { game = await l.AcceptTcpClientAsync(cts.Token); } catch { break; }
                _ = Task.Run(() => Forward(game, grant, relayPort));
            }
        });
        return $"127.0.0.1:{port}";
    }

    static async Task Forward(TcpClient game, string grant, int relayPort)
    {
        TcpClient? relay = null;
        try
        {
            relay = new TcpClient();
            await relay.ConnectAsync(RelayNet.RelayHostName, relayPort);
            var s = relay.GetStream();
            await RelayNet.WriteLineAsync(s, "GUEST " + grant);
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
                if (await RelayNet.ReadLineAsync(s, cts.Token) != "OK") throw new Exception("relay refused");
            await RelayNet.Bridge(game, relay);
        }
        catch
        {
            game.Dispose();
            relay?.Dispose();
        }
    }

    public static void Stop()
    {
        try { _cts?.Cancel(); } catch { }
        try { _listener?.Stop(); } catch { }
        _cts = null;
        _listener = null;
    }
}
