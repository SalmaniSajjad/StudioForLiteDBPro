using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace StudioForLiteDBPro;

public partial class MainWindow
{
    // Database and collection tree

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        string? path = null;
        string? password = null;
        var suggestReadOnly = false;
        while (true)
        {
            var dialog = new OpenDatabaseDialog(path, password, suggestReadOnly) { Owner = this };
            if (dialog.ShowDialog() != true) return;

            path = dialog.DatabasePath;
            password = dialog.DatabasePassword;
            var readOnly = dialog.OpenReadOnly;
            try
            {
                _db.Open(path, readOnly, password);
            }
            catch (Exception ex)
            {
                if (!_db.IsOpen) Close_Click(sender, e);
                if (!IsFileInUse(ex))
                {
                    ShowError(ex);
                    return;
                }

                MessageBox.Show(this,
                    readOnly
                        ? "The database file is in use by another process. Close the other application or choose another file."
                        : "The database file is in use by another process. If you only need to view it, try opening it in read-only mode.",
                    "Database File in Use", MessageBoxButton.OK, MessageBoxImage.Information);
                suggestReadOnly = !readOnly;
                continue;
            }

            try
            {
                _selectedCollection = null;
                ResetDocumentBrowseState();
                StatusText.Text = _db.IsReadOnly ? "Database opened read-only." : "Database opened.";
                UpdateDatabaseUi();
                RefreshAll();
                UpdateTxUi();
            }
            catch (Exception ex)
            {
                ShowError(ex);
            }
            return;
        }
    }

    private static bool IsFileInUse(Exception exception)
    {
        for (var current = exception; current != null; current = current.InnerException)
        {
            if (current is IOException && (current.HResult & 0xFFFF) is 32 or 33)
                return true;
        }
        return false;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        _db.Close();
        _selectedCollection = null;
        DbTree.Items.Clear();
        DocumentsGrid.ItemsSource = null;
        DocumentsGrid.Columns.Clear();
        ResetDocumentBrowseState();
        ClearEditor();
        DocsTitle.Text = "Documents";
        CountLabel.Text = "";
        StatusText.Text = "Database closed.";
        UpdateTxUi();
        UpdateDatabaseUi();
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();

    private void ReadOnly_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _db.SetReadOnly(!_db.IsReadOnly);
            StatusText.Text = _db.IsReadOnly ? "Database is read-only." : "Database is writable.";
        }
        catch (Exception ex)
        {
            if (!_db.IsOpen) Close_Click(sender, e);
            ShowError(ex);
        }
        finally
        {
            UpdateDatabaseUi();
            UpdateTxUi();
        }
    }

    private void Refresh_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _db.RefreshReadOnlyConnection();
            RefreshAll();
        }
        catch (Exception ex)
        {
            if (!_db.IsOpen) Close_Click(sender, e);
            ShowError(ex);
        }
    }

    private void RefreshAll()
    {
        if (!_db.IsOpen) return;

        try
        {
            var collections = _db.GetCollections();
            var root = CreateTreeItem(
                CreateNodeHeader("\uE8AE", Path.GetFileName(_db.FilePath ?? "Database")),
                new TreeInfo("database"), expanded: true);

            foreach (var collection in collections)
            {
                root.Items.Add(CreateCollectionTree(collection));
            }

            DbTree.Items.Clear();
            DbTree.Items.Add(root);
            if (_selectedCollection != null && collections.Contains(_selectedCollection))
                ExpandCollection(root, _selectedCollection);
            else
            {
                if (_selectedCollection != collections.FirstOrDefault()) ResetDocumentBrowseState();
                _selectedCollection = collections.FirstOrDefault();
            }

            if (_selectedCollection != null)
                RefreshDocuments();
            else
            {
                DocumentsGrid.ItemsSource = null;
                DocumentsGrid.Columns.Clear();
                DocsTitle.Text = "Documents";
                ClearEditor();
            }
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private TreeViewItem CreateCollectionTree(string collection)
    {
        var count = _db.Count(collection);
        var collectionNode = CreateTreeItem(
            CreateNodeHeader("\uE8B7", $"{collection}  ({count})"),
            new TreeInfo("collection", collection));
        var documentsNode = CreateTreeItem(
            CreateNodeHeader("\uE7B8", $"Documents ({count})"),
            new TreeInfo("documents", collection));
        var indexesNode = CreateTreeItem(
            CreateNodeHeader("\uE9B9", "Indexes"),
            new TreeInfo("indexes", collection), expanded: false);
        var detailsNode = CreateTreeItem(
            CreateNodeHeader("\uE946", "Details"),
            new TreeInfo("details", collection), expanded: false);

        var indexes = _db.GetIndexes(collection);
        if (indexes.Count == 0)
        {
            indexesNode.Items.Add(CreateTreeItem(
                CreateNodeHeader("\uE71A", "(none)"), new TreeInfo("index", collection)));
        }
        foreach (var index in indexes)
        {
            indexesNode.Items.Add(CreateTreeItem(
                CreateNodeHeader("\uE71A", index), new TreeInfo("index", collection)));
        }

        detailsNode.Items.Add(CreateTreeItem(
            CreateNodeHeader("\uE7B8", $"Count: {count}"), new TreeInfo("detail", collection)));
        detailsNode.Items.Add(CreateTreeItem(
            CreateNodeHeader("\uE8B7", $"Collection: {collection}"), new TreeInfo("detail", collection)));

        collectionNode.Items.Add(documentsNode);
        collectionNode.Items.Add(indexesNode);
        collectionNode.Items.Add(detailsNode);
        return collectionNode;
    }

    private static TreeViewItem CreateTreeItem(object header, TreeInfo info, bool expanded = false)
        => new() { Header = header, Tag = info, IsExpanded = expanded };

    private static StackPanel CreateNodeHeader(string glyph, string text)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var icon = new TextBlock
        {
            Text = glyph,
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 15,
            Margin = new Thickness(0, 0, 7, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "HeadingText");
        panel.Children.Add(icon);
        panel.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        return panel;
    }

    private static void ExpandCollection(TreeViewItem root, string collection)
    {
        foreach (TreeViewItem item in root.Items)
        {
            if (((TreeInfo)item.Tag!).Collection == collection)
                item.IsExpanded = true;
        }
    }

    private void DbTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DbTree.SelectedItem is not TreeViewItem item || item.Tag is not TreeInfo info) return;

        if (info.Collection == null)
        {
            DocumentsGrid.ItemsSource = null;
            DocsTitle.Text = "Documents";
            return;
        }

        if (_selectedCollection != info.Collection) ResetDocumentBrowseState();
        _selectedCollection = info.Collection;
        RefreshDocuments();
    }

    private void NewCollection_Click(object sender, RoutedEventArgs e)
    {
        if (!_db.IsOpen)
        {
            MessageBox.Show("Open a database first.");
            return;
        }

        var name = InputDialog.Show("New collection name:", "Create Collection");
        if (string.IsNullOrWhiteSpace(name)) return;

        try
        {
            var collection = name.Trim();
            var created = _db.CreateCollection(collection);
            ResetDocumentBrowseState();
            _selectedCollection = collection;
            RefreshAll();
            StatusText.Text = created ? "Collection created." : "Collection already exists.";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void DropCollection_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedCollection is not { } name) return;

        var confirmation = MessageBox.Show(
            $"Drop collection '{name}' and all its documents?",
            "Confirm Drop", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes) return;

        try
        {
            _db.DropCollection(name);
            _selectedCollection = null;
            ResetDocumentBrowseState();
            RefreshAll();
            StatusText.Text = "Collection dropped.";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void Backup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = _db.Backup();
            StatusText.Text = "Backup created.";
            MessageBox.Show($"Backup file:\n{path}", "Backup");
            UpdateTxUi();
            UpdateDatabaseUi();
        }
        catch (Exception ex)
        {
            if (!_db.IsOpen) Close_Click(sender, e);
            ShowError(ex);
        }
    }

    private void UpdateDatabaseUi()
    {
        var open = _db.IsOpen;
        var canEdit = open && !_db.IsReadOnly;
        FileLabel.Text = open
            ? Path.GetFileName(_db.FilePath) + (_db.IsReadOnly ? " (read-only)" : "")
            : "No database open";
        ReadOnlyMenuItem.IsChecked = _db.IsReadOnly;
        ReadOnlyIcon.Text = _db.IsReadOnly ? "\uE785" : "\uE72E";
        ReadOnlyAction.Text = _db.IsReadOnly ? "Make read/write" : "Make read-only";
        ReadOnlyButton.ToolTip = _db.IsReadOnly ? "Switch to read/write mode" : "Switch to read-only mode";
        DatabaseMenu.IsEnabled = open;
        EditMenu.IsEnabled = canEdit;
        TransactionMenu.IsEnabled = canEdit;
        NewCollectionMenuItem.IsEnabled = canEdit;
        DropCollectionMenuItem.IsEnabled = canEdit;
        NewCollectionButton.IsEnabled = canEdit;
        DropCollectionButton.IsEnabled = canEdit;
        DeleteDocumentButton.IsEnabled = canEdit;
        NewDocumentButton.IsEnabled = canEdit;
        AddFieldButton.IsEnabled = canEdit;
        RemoveFieldButton.IsEnabled = canEdit;
        SaveDocumentButton.IsEnabled = canEdit;
        FieldsGrid.IsReadOnly = !canEdit;
        CloseMenuItem.IsEnabled = open;
        BackupMenuItem.IsEnabled = open;
        CloseButton.IsEnabled = open;
        RefreshButton.IsEnabled = open;
        BackupButton.IsEnabled = open;
        BrowseTab.IsEnabled = open;
        SqlTab.IsEnabled = open;
        BeginTxBtn.IsEnabled = canEdit && !_db.IsInTransaction;
    }
}
