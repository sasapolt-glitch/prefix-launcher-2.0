using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class SkinsPage : UserControl
{
    byte[]? _px;
    BitmapSource? _bmp;
    double _angle = 25;
    bool _drag;
    double _lastX;
    AxisAngleRotation3D? _rot;
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };

    static string SkinFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PrefixLauncher", "skin.png");

    public SkinsPage()
    {
        InitializeComponent();
        ModelBox.ItemsSource = new[] { "Classic (толстые руки)", "Slim (тонкие руки)" };
        ModelBox.SelectedIndex = AppSettings.Current.SkinSlim ? 1 : 0;

        _timer.Tick += (_, _) =>
        {
            if (_drag || _rot == null) return;
            _angle += 0.8;
            _rot.Angle = _angle;
        };
        Loaded += (_, _) =>
        {
            _timer.Start();
            if (_px == null && File.Exists(SkinFile)) TryLoad(SkinFile);
            var acc = AppSettings.Current.Selected;
            if (string.IsNullOrEmpty(Info.Text))
                Info.Text = acc == null ? "Выбери аккаунт во вкладке «Профиль»" : $"Аккаунт: {acc.Name} ({acc.Label})";
        };
        Unloaded += (_, _) => _timer.Stop();
    }

    bool TryLoad(string path)
    {
        try
        {
            (_px, _bmp) = SkinService.Load(path);
            Rebuild();
            return true;
        }
        catch (Exception ex) { Info.Text = ex.Message; return false; }
    }

    void Rebuild()
    {
        if (_px == null || _bmp == null) return;
        var slim = ModelBox.SelectedIndex == 1;

        // Absolute: координаты текстуры считаются от всей картинки скина. Иначе WPF растягивает её на каждую часть тела
        var brush = new ImageBrush(_bmp) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) };
        RenderOptions.SetBitmapScalingMode(brush, BitmapScalingMode.NearestNeighbor);
        var mat = new DiffuseMaterial(brush);

        var group = new Model3DGroup();
        group.Children.Add(new AmbientLight(Colors.White));
        foreach (var part in SkinGeometry.Parts(slim))
            group.Children.Add(new GeometryModel3D(SkinGeometry.Box(part), mat) { BackMaterial = mat });

        _rot = new AxisAngleRotation3D(new Vector3D(0, 1, 0), _angle);
        group.Transform = new RotateTransform3D(_rot);
        Visual.Content = group;

        Front.Source = SkinGeometry.Render2D(_px, slim, false);
        Back.Source = SkinGeometry.Render2D(_px, slim, true);
    }

    void Pick_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Скины (*.png)|*.png" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            SkinService.Load(dlg.FileName); // проверка размера
            Directory.CreateDirectory(Path.GetDirectoryName(SkinFile)!);
            File.Copy(dlg.FileName, SkinFile, true);
            if (TryLoad(SkinFile)) Info.Text = "Скин выбран. Нажми «Применить к аккаунту»";
        }
        catch (Exception ex) { Info.Text = ex.Message; }
    }

    void Model_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized) return;
        AppSettings.Current.SkinSlim = ModelBox.SelectedIndex == 1;
        AppSettings.Current.Save();
        Rebuild();
    }

    async void Apply_Click(object sender, RoutedEventArgs e)
    {
        var acc = AppSettings.Current.Selected;
        if (acc == null) { Info.Text = "Сначала выбери аккаунт во вкладке «Профиль»"; return; }
        if (_px == null) { Info.Text = "Сначала выбери PNG-файл скина"; return; }
        Info.Text = "Применяю...";
        try
        {
            await SkinService.ApplyAsync(acc, SkinFile, ModelBox.SelectedIndex == 1);
            Info.Text = acc.Type == "microsoft"
                ? "Скин загружен на аккаунт Microsoft ✓ В игре появится после перезахода"
                : "Скин сохранён. Он появится в игре при следующем запуске: мод для скинов лаунчер поставит сам (нужен Fabric)";
        }
        catch (Exception ex) { Info.Text = ex.Message; }
    }

    void Show3D_Click(object sender, RoutedEventArgs e) { View3D.Visibility = Visibility.Visible; View2D.Visibility = Visibility.Collapsed; Hint.Visibility = Visibility.Visible; }
    void Show2D_Click(object sender, RoutedEventArgs e) { View3D.Visibility = Visibility.Collapsed; View2D.Visibility = Visibility.Visible; Hint.Visibility = Visibility.Collapsed; }

    void View3D_Down(object sender, MouseButtonEventArgs e) { _drag = true; _lastX = e.GetPosition(View3D).X; View3D.CaptureMouse(); }
    void View3D_Up(object sender, MouseButtonEventArgs e) { _drag = false; View3D.ReleaseMouseCapture(); }
    void View3D_Move(object sender, MouseEventArgs e)
    {
        if (!_drag || _rot == null) return;
        var x = e.GetPosition(View3D).X;
        _angle += (x - _lastX) * 0.8;
        _lastX = x;
        _rot.Angle = _angle;
    }
}
