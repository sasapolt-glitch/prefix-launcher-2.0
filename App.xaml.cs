using System.Windows;
using System.Windows.Threading;
using PrefixLauncher.Services;

namespace PrefixLauncher;

public partial class App : Application
{
    static readonly string LogFile = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PrefixLauncher", "crash.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += OnUiError;
        AppDomain.CurrentDomain.UnhandledException += (_, a) => Log(a.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, a) => { Log(a.Exception); a.SetObserved(); };

        Theme.Apply(AppSettings.Current.Accent);
        base.OnStartup(e);
    }

    // Ошибка в интерфейсе не должна закрывать лаунчер: пишем в лог и показываем уведомление
    void OnUiError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log(e.Exception);
        e.Handled = true;
        try { Notifier.Show("Ошибка", e.Exception.Message, null); } catch { }
    }

    static void Log(Exception? ex)
    {
        if (ex == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogFile)!);
            File.AppendAllText(LogFile, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch { }
    }
}
