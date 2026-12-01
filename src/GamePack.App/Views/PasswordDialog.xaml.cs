using System.Windows;

namespace GamePack.App.Views;

public partial class PasswordDialog : Window
{
    public string? Password { get; private set; }

    public PasswordDialog(string archiveName, bool isRetry)
    {
        InitializeComponent();
        PromptText.Text = isRetry
            ? $"The previous password for '{archiveName}' was incorrect. Please enter the password:"
            : $"Enter the password to extract '{archiveName}':";
        Loaded += (_, _) => PwdBox.Focus();
    }

    private void OnOkClick(object sender, RoutedEventArgs e)
    {
        Password = PwdBox.Password;
        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        Password = null;
        DialogResult = false;
    }
}
