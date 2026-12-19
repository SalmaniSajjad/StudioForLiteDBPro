using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using LiteDB;
using StudioForLiteDBPro.Core;

namespace StudioForLiteDBPro;

public partial class MainWindow : Window
{
    public static string[] BsonTypes => BsonValueConverter.Types;

    private sealed record TreeInfo(string Kind, string? Collection = null);

    private readonly DatabaseService _db = new();
    private readonly SqlLikeEngine _sql;
    private readonly ObservableCollection<FieldRow> _fields = [];

    private BsonValue? _editingId;
    private string? _selectedCollection;

    private string? SelectedCollection => _selectedCollection;

    public MainWindow()
    {
        InitializeComponent();
        _sql = new SqlLikeEngine(_db);
        FieldsGrid.ItemsSource = _fields;
        CommandManager.AddPreviewExecutedHandler(FieldsGrid, CopyDocumentCell);
        CommandManager.AddPreviewExecutedHandler(DocumentsGrid, CopyDocumentCell);
        UpdateDatabaseUi();
        DarkThemeMenuItem.IsChecked = ThemePreferences.LoadDarkTheme();
        ApplyTheme(DarkThemeMenuItem.IsChecked);

        PreviewKeyDown += MainWindow_PreviewKeyDown;
        Closing += (_, _) => _db.Dispose();
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F5)
        {
            if (_db.IsOpen)
            {
                if (SqlTab.IsSelected) RunSql();
                else Refresh_Click(sender, e);
            }
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.Control) return;

        switch (e.Key)
        {
            case Key.O:
                Open_Click(this, new RoutedEventArgs());
                e.Handled = true;
                break;
            case Key.N:
                if (_db.IsOpen && !_db.IsReadOnly) NewDocument_Click(this, new RoutedEventArgs());
                e.Handled = true;
                break;
            case Key.S:
                if (_db.IsOpen && !_db.IsReadOnly) SaveDocument_Click(this, new RoutedEventArgs());
                e.Handled = true;
                break;
        }
    }

    private void About_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(
            "Studio for LiteDB Pro\n\n" +
            "A desktop application for exploring and managing LiteDB databases.\n\n" +
            "Browse collections, inspect documents by field, edit scalar values, run SQL-like commands, " +
            "manage transactions, and create backups.\n\n" +
            "SQL-like commands use a built-in convenience syntax; they are not full SQL.",
            "About Studio for LiteDB Pro");
    }

    private static void ShowError(Exception ex) => MessageBox.Show(ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
}
