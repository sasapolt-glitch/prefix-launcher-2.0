using System.Windows;
using PrefixLauncher.Services;

namespace PrefixLauncher;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Theme.Apply(AppSettings.Current.Accent);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        var ok = false;
        if (!string.IsNullOrEmpty(AppSettings.Current.Token))
        {
            try { await ApiService.MeAsync(); ok = true; } catch { }
        }
        if (!ok) ok = new LoginWindow().ShowDialog() == true;
        if (!ok) { Shutdown(); return; }

        var main = new PrefixLauncher.MainWindow();
        this.MainWindow = main;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        main.Show();
    }
}
