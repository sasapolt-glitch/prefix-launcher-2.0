using System.Windows.Controls;

namespace PrefixLauncher.Pages;

public partial class StubPage : UserControl
{
    public StubPage(string title)
    {
        InitializeComponent();
        Title.Text = title;
    }
}
