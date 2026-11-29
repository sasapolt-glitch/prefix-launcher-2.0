using System.Windows;
using System.Windows.Input;
using PrefixLauncher.Services;

namespace PrefixLauncher;

public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        UserBox.Text = AppSettings.Current.AuthName;
    }

    void Login_Click(object sender, RoutedEventArgs e) => _ = Submit(false);
    void Register_Click(object sender, RoutedEventArgs e) => _ = Submit(true);
    void Pass_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) _ = Submit(false); }

    async Task Submit(bool register)
    {
        Err.Text = "";
        var user = UserBox.Text.Trim();
        var pass = PassBox.Password;
        if (user.Length < 3 || pass.Length < 6) { Err.Text = "Ник от 3 символов, пароль от 6"; return; }

        LoginBtn.IsEnabled = RegBtn.IsEnabled = false;
        try
        {
            if (register) await ApiService.RegisterAsync(user, pass);
            else await ApiService.LoginAsync(user, pass);
            DialogResult = true;
        }
        catch (Exception ex) { Err.Text = ex.Message; }
        finally { LoginBtn.IsEnabled = RegBtn.IsEnabled = true; }
    }

    void Drag(object sender, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }
    void Close_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
