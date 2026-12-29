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
        var st = AppSettings.Current;
        LangBox.ItemsSource = Loc.Languages.Select(l => l.Name).ToArray();
        LangBox.SelectedIndex = Math.Max(0, Array.FindIndex(Loc.Languages, l => l.Code == st.Language));
        LayoutBox.ItemsSource = new[] { Loc.T("Снизу (классика)"), Loc.T("Сверху"), Loc.T("Слева (боковая панель)"), Loc.T("Компактное") };
        LayoutBox.SelectedIndex = Math.Max(0, Array.IndexOf(Layouts, st.Layout));
        AnimBox.ItemsSource = OnOff("Включены", "Выключены");
        AnimBox.SelectedIndex = st.Animations ? 0 : 1;
        CfBox.Text = st.CurseForgeKey;
        ShowTab("game");
        VisualsBox.ItemsSource = OnOff("Включён", "Выключен");
        VisualsBox.SelectedIndex = AppSettings.Current.VisualsEnabled ? 0 : 1;
        OptBox.ItemsSource = OnOff("Включена", "Выключена");
        OptBox.SelectedIndex = AppSettings.Current.OptimizeGame ? 0 : 1;
        FpsBox.ItemsSource = OnOff("Снять лимит (рекомендуется)", "Не трогать");
        FpsBox.SelectedIndex = AppSettings.Current.UnlockFps ? 0 : 1;
        VersionLabel.Text = $"Версия лаунчера: {Updater.Current}";
        UpdBox.ItemsSource = OnOff("Проверять при запуске", "Не проверять");
        UpdBox.SelectedIndex = AppSettings.Current.AutoUpdate ? 0 : 1;
        RamSlider.Maximum = Math.Min(16384, Math.Max(2048, (int)(Optimizer.TotalRamMb() * 0.7) / 512 * 512));
        RamSlider.Value = Math.Min(AppSettings.Current.RamMb, RamSlider.Maximum);
        Ram_Changed(null!, null!);
    }

    static readonly string[] Layouts = { "bottom", "top", "left", "compact" };
    static string[] OnOff(string a, string b) => new[] { Loc.T(a), Loc.T(b) };

    void Tab_Click(object sender, RoutedEventArgs e) => ShowTab((string)((Button)sender).Tag);

    void ShowTab(string tab)
    {
        foreach (var (button, panel, name) in new[] { (TabGame, PanelGame, "game"), (TabLook, PanelLook, "look"), (TabMods, PanelMods, "mods"), (TabUpd, PanelUpd, "upd") })
        {
            var on = name == tab;
            button.Style = (Style)FindResource(on ? "PrimaryButton" : "GhostButton");
            panel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (on) Ui.FadeIn(panel);
        }
    }

    void Restart_Click(object sender, RoutedEventArgs e)
    {
        var exe = Environment.ProcessPath;
        if (exe == null) return;
        System.Diagnostics.Process.Start(exe);
        Application.Current.Shutdown();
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
        var lang = Loc.Languages[Math.Max(0, LangBox.SelectedIndex)].Code;
        var langChanged = lang != s.Language;
        s.Language = lang;
        s.Layout = Layouts[Math.Max(0, LayoutBox.SelectedIndex)];
        s.Animations = AnimBox.SelectedIndex == 0;
        s.CurseForgeKey = CfBox.Text.Trim();
        s.Save();
        (Window.GetWindow(this) as MainWindow)?.ApplyLayout();
        RestartBtn.Visibility = langChanged ? Visibility.Visible : Visibility.Collapsed;
        Info.Text = Loc.T(langChanged ? "Язык изменится после перезапуска" : "Сохранено ✓");
    }
}
