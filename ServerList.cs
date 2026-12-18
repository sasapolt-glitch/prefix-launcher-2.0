using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PrefixLauncher.Services;

/// <summary>Сервер, сохранённый в настройках.</summary>
public class ServerEntry
{
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
}

public record ServerStatus(bool Online, string Motd, int Players, int Max, int PingMs, string Version, ImageSource? Icon);

/// <summary>Карточка сервера на главной странице.</summary>
public class ServerVm : INotifyPropertyChanged
{
    static readonly Brush Green = new SolidColorBrush(Color.FromRgb(74, 222, 128));
    static readonly Brush Red = new SolidColorBrush(Color.FromRgb(248, 113, 113));
    static readonly Brush Gray = new SolidColorBrush(Color.FromRgb(140, 140, 150));

    public ServerEntry Entry { get; }
    public string Name => Entry.Name;
    public string Address => Entry.Address;

    string _motd = "Проверяю...";
    string _info = "";
    Brush _dot = Gray;
    ImageSource? _icon;

    public string Motd { get => _motd; set { _motd = value; Raise(); } }
    public string Info { get => _info; set { _info = value; Raise(); } }
    public Brush Dot { get => _dot; set { _dot = value; Raise(); } }
    public ImageSource? Icon { get => _icon; set { _icon = value; Raise(); } }

    public ServerVm(ServerEntry entry) => Entry = entry;

    public void Checking() { Motd = "Проверяю..."; Info = ""; Dot = Gray; }

    public void Apply(ServerStatus st)
    {
        if (!st.Online)
        {
            Motd = "Сервер не отвечает";
            Info = "оффлайн";
            Dot = Red;
            return;
        }
        Motd = string.IsNullOrWhiteSpace(st.Motd) ? Address : st.Motd;
        Info = $"{st.Players}/{st.Max} • {st.PingMs} мс";
        Dot = Green;
        if (st.Icon != null) Icon = st.Icon;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    void Raise([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>Опрос сервера по протоколу Minecraft Server List Ping: описание, онлайн, пинг и иконка.</summary>
public static class ServerPinger
{
    public static (string Host, int Port) Split(string address)
    {
        address = address.Trim();
        var i = address.LastIndexOf(':');
        if (i > 0 && int.TryParse(address[(i + 1)..], out var port) && port is > 0 and < 65536)
            return (address[..i], port);
        return (address, 25565);
    }

    public static async Task<ServerStatus> PingAsync(string address)
    {
        var offline = new ServerStatus(false, "", 0, 0, -1, "", null);
        try
        {
            var (host, port) = Split(address);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(6));
            using var client = new TcpClient();
            var sw = Stopwatch.StartNew();
            await client.ConnectAsync(host, port, cts.Token);
            var stream = client.GetStream();

            // рукопожатие + запрос статуса
            var hs = new List<byte>();
            WriteVarInt(hs, 0x00);
            WriteVarInt(hs, 767);
            WriteString(hs, host);
            hs.Add((byte)(port >> 8));
            hs.Add((byte)(port & 0xFF));
            WriteVarInt(hs, 1);
            await SendAsync(stream, hs, cts.Token);
            await SendAsync(stream, new List<byte> { 0x00 }, cts.Token);

            await ReadVarIntAsync(stream, cts.Token);           // длина пакета
            await ReadVarIntAsync(stream, cts.Token);           // id пакета
            var jsonLen = await ReadVarIntAsync(stream, cts.Token);
            if (jsonLen <= 0 || jsonLen > 4_000_000) return offline;
            var buf = new byte[jsonLen];
            await stream.ReadExactlyAsync(buf, cts.Token);

            // пинг
            int ping = (int)sw.ElapsedMilliseconds;
            try
            {
                var pp = new List<byte>();
                WriteVarInt(pp, 0x01);
                pp.AddRange(BitConverter.GetBytes(DateTime.UtcNow.Ticks));
                var sw2 = Stopwatch.StartNew();
                await SendAsync(stream, pp, cts.Token);
                await ReadVarIntAsync(stream, cts.Token);
                await ReadVarIntAsync(stream, cts.Token);
                await stream.ReadExactlyAsync(new byte[8], cts.Token);
                ping = (int)sw2.ElapsedMilliseconds;
            }
            catch { }

            using var doc = JsonDocument.Parse(buf);
            var root = doc.RootElement;

            var sb = new StringBuilder();
            if (root.TryGetProperty("description", out var d)) Flatten(d, sb);
            var motd = Regex.Replace(Regex.Replace(sb.ToString(), "§.", ""), @"\s+", " ").Trim();

            int online = 0, max = 0;
            if (root.TryGetProperty("players", out var pl))
            {
                if (pl.TryGetProperty("online", out var o)) online = o.GetInt32();
                if (pl.TryGetProperty("max", out var m)) max = m.GetInt32();
            }

            var version = root.TryGetProperty("version", out var v) && v.TryGetProperty("name", out var vn)
                ? vn.GetString() ?? "" : "";

            ImageSource? icon = null;
            if (root.TryGetProperty("favicon", out var f) && f.GetString() is { } fav && fav.Contains(','))
                icon = DecodeIcon(fav[(fav.IndexOf(',') + 1)..]);

            return new ServerStatus(true, motd, online, max, ping, version, icon);
        }
        catch { return offline; }
    }

    static ImageSource? DecodeIcon(string base64)
    {
        try
        {
            using var ms = new MemoryStream(Convert.FromBase64String(base64));
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.StreamSource = ms;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }
        catch { return null; }
    }

    // описание сервера бывает строкой, объектом {text, extra} или массивом
    static void Flatten(System.Text.Json.JsonElement e, StringBuilder sb)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.String: sb.Append(e.GetString()); break;
            case JsonValueKind.Array: foreach (var x in e.EnumerateArray()) Flatten(x, sb); break;
            case JsonValueKind.Object:
                if (e.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String) sb.Append(t.GetString());
                if (e.TryGetProperty("extra", out var ex)) Flatten(ex, sb);
                break;
        }
    }

    static void WriteVarInt(List<byte> l, int value)
    {
        var v = (uint)value;
        while (true)
        {
            if ((v & ~0x7Fu) == 0) { l.Add((byte)v); return; }
            l.Add((byte)((v & 0x7F) | 0x80));
            v >>= 7;
        }
    }

    static void WriteString(List<byte> l, string s)
    {
        var b = Encoding.UTF8.GetBytes(s);
        WriteVarInt(l, b.Length);
        l.AddRange(b);
    }

    static async Task SendAsync(NetworkStream s, List<byte> payload, CancellationToken ct)
    {
        var packet = new List<byte>();
        WriteVarInt(packet, payload.Count);
        packet.AddRange(payload);
        await s.WriteAsync(packet.ToArray(), ct);
    }

    static async Task<int> ReadVarIntAsync(NetworkStream s, CancellationToken ct)
    {
        int result = 0, shift = 0;
        var b = new byte[1];
        while (true)
        {
            await s.ReadExactlyAsync(b, ct);
            result |= (b[0] & 0x7F) << shift;
            if ((b[0] & 0x80) == 0) return result;
            shift += 7;
            if (shift > 35) throw new InvalidDataException("VarInt слишком длинный");
        }
    }
}
