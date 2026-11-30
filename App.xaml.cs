using System.Windows;
using PrefixLauncher.Services;

namespace PrefixLauncher;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        Theme.Apply(AppSettings.Current.Accent);
        base.OnStartup(e);
    }
}
