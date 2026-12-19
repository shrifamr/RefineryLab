using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace RefineryLab.Desktop;

internal sealed class BackupPassphraseWindow : Window
{
    private readonly PasswordBox passphrase = new() { Padding = new Thickness(8), MinHeight = 34 };
    private readonly PasswordBox confirmation = new() { Padding = new Thickness(8), MinHeight = 34 };
    private readonly bool confirm;
    public string? Passphrase { get; private set; }

    public BackupPassphraseWindow(bool confirm)
    {
        this.confirm = confirm;
        Title = confirm ? "Encrypt workspace backup" : "Unlock workspace backup";
        Width = 480; Height = confirm ? 410 : 350; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Ui.Canvas; FlowDirection = FlowDirection.LeftToRight; FontFamily = new FontFamily("Segoe UI");
        var body = new StackPanel { Margin = new Thickness(22) };
        body.Children.Add(Ui.Text(Title, 18, Ui.Ink, FontWeights.Bold));
        body.Children.Add(Ui.Text(confirm ? "Set a private passphrase for this backup. RefineryLab cannot recover a lost passphrase." : "Enter the passphrase used to encrypt this backup.", 9, Ui.Muted));
        body.Children.Add(Ui.FormField("Passphrase (12 characters minimum)", passphrase));
        if (confirm) body.Children.Add(Ui.FormField("Confirm passphrase", confirmation));
        body.Children.Add(Ui.Notice("Security", "The passphrase encrypts the backup file. Store it separately from the file and use a unique, strong phrase.", "warning"));
        var accept = Ui.Button(confirm ? "Encrypt backup" : "Continue", true); accept.Margin = new Thickness(0, 9, 6, 0); accept.Click += (_, _) =>
        {
            if (passphrase.Password.Length < 12) { MessageBox.Show(this, "Use a passphrase with at least 12 characters.", "Passphrase too short", MessageBoxButton.OK, MessageBoxImage.Information); passphrase.Focus(); return; }
            if (confirm && !string.Equals(passphrase.Password, confirmation.Password, StringComparison.Ordinal)) { MessageBox.Show(this, "The passphrases do not match.", "Check passphrase", MessageBoxButton.OK, MessageBoxImage.Warning); confirmation.Focus(); return; }
            Passphrase = passphrase.Password; DialogResult = true; Close();
        };
        var cancel = Ui.Button("Cancel"); cancel.Click += (_, _) => { DialogResult = false; Close(); };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal }; buttons.Children.Add(accept); buttons.Children.Add(cancel); body.Children.Add(buttons);
        Content = body;
    }
}

