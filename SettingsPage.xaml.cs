using System.Windows;
using System.Windows.Controls;
using PrefixLauncher.Services;

namespace PrefixLauncher.Pages;

public partial class SettingsPage : UserControl
{
    public SettingsPage()
    {
        InitializeComponent();
        RamSlider.Value = AppSettings.Current.RamMb;
        DirBox.Text = AppSettings.Current.GameDir;
        VisualsBox.ItemsSource = new[] { "Включён", "Выключен" };
        VisualsBox.SelectedIndex = AppSettings.Current.VisualsEnabled ? 0 : 1;
        OptBox.ItemsSource = new[] { "Включена", "Выключена" };
        OptBox.SelectedIndex = AppSettings.Current.OptimizeGame ? 0 : 1;
        FpsBox.ItemsSource = new[] { "Снять лимит (рекомендуется)", "Не трогать" };
        FpsBox.SelectedIndex = AppSettings.Current.UnlockFps ? 0 : 1;
        VersionLabel.Text = $"Версия лаунчера: {Updater.Current}";
        UpdBox.ItemsSource = new[] { "Проверять при запуске", "Не проверять" };
        UpdBox.SelectedIndex = AppSettings.Current.AutoUpdate ? 0 : 1;
        RamSlider.Maximum = Math.Min(16384, Math.Max(2048, (int)(Optimizer.TotalRamMb() * 0.7) / 512 * 512));
        RamSlider.Value = Math.Min(AppSettings.Current.RamMb, RamSlider.Maximum);
        Ram_Changed(null!, null!);
    }

    void Ram_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (RamLabel != null) RamLabel.Text = $"Оперативная память: {RamSlider.Value / 1024.0:0.#} ГБ";
    }

    async void Tune_Click(object sender, RoutedEventArgs e)
    {
        var s = AppSettings.Current;
        TuneBtn.IsEnabled = false;
        try
        {
            Info.Text = "Оптимизирую настройки игры...";
            var n = MinecraftTuner.ApplyOptions();
            var text = $"Настройки графики обновлены (изменено: {n}). ";

            if (string.IsNullOrEmpty(s.LastVersion))
                text += "Чтобы поставить моды ускорения, выбери версию на главной странице и нажми ещё раз.";
            else if (s.Loader is "forge" or "neoforge")
                text += "Моды ускорения ставятся для Fabric и Quilt, для Forge/NeoForge скачай их на вкладке «Моды».";
            else
            {
                if (s.Loader == "vanilla") { s.Loader = "fabric"; s.Save(); }
                Info.Text = "Скачиваю моды ускорения...";
                var (ok, failed) = await MinecraftTuner.InstallModsAsync(s.LastVersion, s.Loader);
                text += $"Модов ускорения установлено: {ok}.";
                if (failed.Count > 0) text += $" Для {s.LastVersion} нет: {string.Join(", ", failed)}.";
                text += $" Загрузчик: {s.Loader}.";
            }
            Info.Text = text;
        }
        catch (Exception ex) { Info.Text = "Ошибка оптимизации: " + ex.Message; }
        finally { TuneBtn.IsEnabled = true; }
    }

    async void Update_Click(object sender, RoutedEventArgs e)
    {
        UpdBtn.IsEnabled = false;
        UpdInfo.Text = "Проверяю...";
        try
        {
            var u = await UpdateCore.CheckAsync();
            if (u == null) { UpdInfo.Text = UpdateCore.LastStatus; return; }
            UpdInfo.Text = $"Доступна версия {u.Version}";
            await Updater.PromptAndInstallAsync(Window.GetWindow(this), u);
        }
        catch (Exception ex) { UpdInfo.Text = "Не удалось проверить: " + ex.Message; }
        finally { UpdBtn.IsEnabled = true; }
    }

    void Save_Click(object sender, RoutedEventArgs e)
    {
        var s = AppSettings.Current;
        s.RamMb = (int)RamSlider.Value;
        if (!string.IsNullOrWhiteSpace(DirBox.Text) && s.GameDir != DirBox.Text.Trim())
        {
            s.GameDir = DirBox.Text.Trim();
            GameService.CachedVersions = null;
        }
        s.VisualsEnabled = VisualsBox.SelectedIndex == 0;
        s.OptimizeGame = OptBox.SelectedIndex == 0;
        s.UnlockFps = FpsBox.SelectedIndex == 0;
        s.AutoUpdate = UpdBox.SelectedIndex == 0;
        s.Save();
        Info.Text = "Сохранено ✓";
    }
}
