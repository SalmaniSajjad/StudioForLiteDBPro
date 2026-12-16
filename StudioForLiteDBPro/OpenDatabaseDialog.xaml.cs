using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace StudioForLiteDBPro;

public partial class OpenDatabaseDialog : Window
{
    public string DatabasePath => FilePathBox.Text.Trim();
    public bool OpenReadOnly => ReadOnlyCheckBox.IsChecked == true;
    public string? DatabasePassword => PasswordInput.Password.Length == 0 ? null : PasswordInput.Password;

    public OpenDatabaseDialog(string? path = null, string? password = null, bool suggestReadOnly = false)
    {
        InitializeComponent();
        FilePathBox.Text = path ?? "";
        PasswordInput.Password = password ?? "";
        if (suggestReadOnly)
            ReadOnlyCheckBox.SetResourceReference(Control.ForegroundProperty, "ReadOnlyAccent");
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog
        {
            Title = "Select LiteDB Database",
            Filter = "LiteDB database (*.db;*.litedb)|*.db;*.litedb|All files (*.*)|*.*"
        };
        if (picker.ShowDialog(this) == true)
            FilePathBox.Text = picker.FileName;
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if (!File.Exists(DatabasePath))
        {
            MessageBox.Show(this, "Choose an existing database file.", "Open Database",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
    }
}
