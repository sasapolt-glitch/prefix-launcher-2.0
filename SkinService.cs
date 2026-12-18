using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace PrefixLauncher.Services;

public record SkinPart(double X, double Y, double Z, int W, int H, int D, int U, int V, double Inflate, bool Overlay);

public static class SkinGeometry
{
    // Части тела: позиция (в "пикселях" Minecraft), размер и точка начала на текстуре 64x64
    public static List<SkinPart> Parts(bool slim)
    {
        int aw = slim ? 3 : 4;
        return new()
        {
            new(-4, 24, -4, 8, 8, 8, 0, 0, 0, false),          // голова
            new(-4, 12, -2, 8, 12, 4, 16, 16, 0, false),       // тело
            new(-4 - aw, 12, -2, aw, 12, 4, 40, 16, 0, false), // правая рука
            new(4, 12, -2, aw, 12, 4, 32, 48, 0, false),       // левая рука
            new(-4, 0, -2, 4, 12, 4, 0, 16, 0, false),         // правая нога
            new(0, 0, -2, 4, 12, 4, 16, 48, 0, false),         // левая нога
            new(-4, 24, -4, 8, 8, 8, 32, 0, 0.5, true),        // шапка
            new(-4, 12, -2, 8, 12, 4, 16, 32, 0.25, true),     // куртка
            new(-4 - aw, 12, -2, aw, 12, 4, 40, 32, 0.25, true), // правый рукав
            new(4, 12, -2, aw, 12, 4, 48, 48, 0.25, true),     // левый рукав
            new(-4, 0, -2, 4, 12, 4, 0, 32, 0.25, true),       // правая штанина
            new(0, 0, -2, 4, 12, 4, 0, 48, 0.25, true),        // левая штанина
        };
    }

    public static MeshGeometry3D Box(SkinPart p)
    {
        double g = p.Inflate;
        double x0 = p.X - g, y0 = p.Y - g, z0 = p.Z - g;
        double x1 = p.X + p.W + g, y1 = p.Y + p.H + g, z1 = p.Z + p.D + g;
        int U = p.U, V = p.V, W = p.W, H = p.H, D = p.D;
        var m = new MeshGeometry3D();

        void Face(Point3D tl, Point3D tr, Point3D br, Point3D bl, int u, int v, int w, int h)
        {
            int i = m.Positions.Count;
            m.Positions.Add(tl); m.Positions.Add(tr); m.Positions.Add(br); m.Positions.Add(bl);
            m.TextureCoordinates.Add(new Point(u / 64.0, v / 64.0));
            m.TextureCoordinates.Add(new Point((u + w) / 64.0, v / 64.0));
            m.TextureCoordinates.Add(new Point((u + w) / 64.0, (v + h) / 64.0));
            m.TextureCoordinates.Add(new Point(u / 64.0, (v + h) / 64.0));
            foreach (var k in new[] { 0, 1, 2, 0, 2, 3 }) m.TriangleIndices.Add(i + k);
        }

        Face(new(x0, y1, z1), new(x1, y1, z1), new(x1, y0, z1), new(x0, y0, z1), U + D, V + D, W, H);         // спереди
        Face(new(x1, y1, z0), new(x0, y1, z0), new(x0, y0, z0), new(x1, y0, z0), U + D + W + D, V + D, W, H); // сзади
        Face(new(x0, y1, z0), new(x0, y1, z1), new(x0, y0, z1), new(x0, y0, z0), U, V + D, D, H);             // правая сторона
        Face(new(x1, y1, z1), new(x1, y1, z0), new(x1, y0, z0), new(x1, y0, z1), U + D + W, V + D, D, H);     // левая сторона
        Face(new(x0, y1, z0), new(x1, y1, z0), new(x1, y1, z1), new(x0, y1, z1), U + D, V, W, D);             // сверху
        Face(new(x0, y0, z1), new(x1, y0, z1), new(x1, y0, z0), new(x0, y0, z0), U + D + W, V, W, D);         // снизу
        return m;
    }

    // 2D-вид: персонаж спереди или сзади, пиксель в пиксель (16x32)
    public static BitmapSource Render2D(byte[] skin, bool slim, bool back)
    {
        const int W = 16, H = 32;
        var buf = new byte[W * H * 4];
        foreach (var p in Parts(slim))
        {
            int ru = back ? p.U + p.D + p.W + p.D : p.U + p.D;
            int rv = p.V + p.D;
            int dx0 = back ? 8 - ((int)p.X + p.W) : (int)p.X + 8;
            int dy0 = H - ((int)p.Y + p.H);
            for (int j = 0; j < p.H; j++)
                for (int i = 0; i < p.W; i++)
                {
                    int si = ((rv + j) * 64 + ru + i) * 4;
                    int di = ((dy0 + j) * W + dx0 + i) * 4;
                    int a = p.Overlay ? skin[si + 3] : 255;
                    if (a == 0) continue;
                    for (int c = 0; c < 3; c++)
                        buf[di + c] = (byte)((skin[si + c] * a + buf[di + c] * (255 - a)) / 255);
                    buf[di + 3] = (byte)Math.Min(255, buf[di + 3] + a);
                }
        }
        var bmp = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgra32, null, buf, W * 4);
        bmp.Freeze();
        return bmp;
    }
}

public static class SkinService
{
    public static (byte[] Pixels, BitmapSource Bitmap) Load(string path)
    {
        var bi = new BitmapImage();
        bi.BeginInit();
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.UriSource = new Uri(path);
        bi.EndInit();
        if (bi.PixelWidth != 64 || bi.PixelHeight != 64)
            throw new Exception("Нужен PNG-скин размером 64×64 (новый формат)");

        var conv = new FormatConvertedBitmap(bi, PixelFormats.Bgra32, null, 0);
        var px = new byte[64 * 64 * 4];
        conv.CopyPixels(px, 64 * 4, 0);
        var bmp = BitmapSource.Create(64, 64, 96, 96, PixelFormats.Bgra32, null, px, 64 * 4);
        bmp.Freeze();
        return (px, bmp);
    }

    public static async Task ApplyAsync(Account acc, string pngPath, bool slim)
    {
        if (acc.Type == "microsoft")
        {
            var session = await AuthService.GetSessionAsync(acc);
            using var http = new HttpClient();
            http.DefaultRequestHeaders.Authorization = new("Bearer", session.AccessToken ?? "");
            using var form = new MultipartFormDataContent();
            form.Add(new StringContent(slim ? "slim" : "classic"), "variant");
            var file = new ByteArrayContent(await File.ReadAllBytesAsync(pngPath));
            file.Headers.ContentType = new("image/png");
            form.Add(file, "file", "skin.png");
            var res = await http.PostAsync("https://api.minecraftservices.com/minecraft/profile/skins", form);
            if (!res.IsSuccessStatusCode)
                throw new Exception($"Mojang не принял скин (код {(int)res.StatusCode}). Подожди минуту и попробуй ещё раз");
        }
        else
        {
            // Офлайн-аккаунты: файл для мода CustomSkinLoader
            var dir = Path.Combine(AppSettings.Current.GameDir, "CustomSkinLoader", "LocalSkin", "skins");
            Directory.CreateDirectory(dir);
            File.Copy(pngPath, Path.Combine(dir, acc.Name + ".png"), true);
        }
    }
}
