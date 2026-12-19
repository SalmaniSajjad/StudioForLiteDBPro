using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using LiteDB;
using StudioForLiteDBPro.Core;

namespace StudioForLiteDBPro;

public partial class MainWindow
{
    private const int DocumentPageSize = 1000;
    private int _documentPageIndex;
    private string _documentsFilter = "";

    // Document list

    private static void CopyDocumentCell(object sender, ExecutedRoutedEventArgs e)
    {
        if (e.Command != ApplicationCommands.Copy || Keyboard.FocusedElement is TextBox { SelectionLength: > 0 })
            return;

        var cell = ((DataGrid)sender).CurrentCell;
        if (!cell.IsValid) return;
        e.Handled = true;
        var value = cell.Column.OnCopyingCellClipboardContent(cell.Item)?.ToString() ?? "";
        try
        {
            Clipboard.SetText(value);
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            ShowError(ex);
        }
    }

    private void DocsFilterBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        ApplyDocsFilter();
        e.Handled = true;
    }

    private void ApplyDocsFilter_Click(object sender, RoutedEventArgs e) => ApplyDocsFilter();

    private void ApplyDocsFilter()
    {
        _documentsFilter = DocsFilterBox.Text.Trim();
        _documentPageIndex = 0;
        RefreshDocuments();
    }

    private void ClearDocsFilter_Click(object sender, RoutedEventArgs e)
    {
        ResetDocumentBrowseState();
        RefreshDocuments();
    }

    private void PreviousPage_Click(object sender, RoutedEventArgs e)
    {
        if (_documentPageIndex == 0) return;
        _documentPageIndex--;
        RefreshDocuments();
    }

    private void NextPage_Click(object sender, RoutedEventArgs e)
    {
        if (!NextPageButton.IsEnabled) return;
        _documentPageIndex++;
        RefreshDocuments();
    }

    private void ResetDocumentBrowseState()
    {
        _documentPageIndex = 0;
        _documentsFilter = "";
        DocsFilterBox.Clear();
        PageLabel.Text = "Page 0 of 0";
        CountLabel.Text = "";
        PreviousPageButton.IsEnabled = false;
        NextPageButton.IsEnabled = false;
    }

    private void RefreshDocuments(BsonValue? selectedId = null, bool preserveEditor = false)
    {
        if (!_db.IsOpen || SelectedCollection is not { } name) return;

        try
        {
            var page = _db.GetDocumentPage(name, _documentPageIndex, DocumentPageSize, _documentsFilter);
            var lastPage = page.TotalCount == 0 ? 0 : (int)Math.Min(int.MaxValue, (page.TotalCount - 1) / DocumentPageSize);
            if (_documentPageIndex > lastPage)
            {
                _documentPageIndex = lastPage;
                page = _db.GetDocumentPage(name, _documentPageIndex, DocumentPageSize, _documentsFilter);
            }

            var rows = page.Documents.Select(document => new DocumentRow(document)).ToList();
            RebuildDocumentColumns(page.Documents);
            DocumentsGrid.ItemsSource = rows;
            DocsTitle.Text = name;
            UpdateDocumentPageUi(page.TotalCount, rows.Count);

            if (selectedId != null) SelectDocumentRow(rows, selectedId);
            if (!preserveEditor) ClearEditor();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void UpdateDocumentPageUi(long total, int visibleCount)
    {
        var pageCount = total == 0 ? 0 : (total - 1) / DocumentPageSize + 1;
        var first = total == 0 ? 0 : (long)_documentPageIndex * DocumentPageSize + 1;
        var last = first == 0 ? 0 : first + visibleCount - 1;

        PageLabel.Text = $"Page {(total == 0 ? 0 : _documentPageIndex + 1):N0} of {pageCount:N0}";
        CountLabel.Text = _documentsFilter.Length == 0
            ? $"Showing {first:N0}–{last:N0} of {total:N0} documents"
            : $"Showing {first:N0}–{last:N0} of {total:N0} matches";
        PreviousPageButton.IsEnabled = _documentPageIndex > 0;
        NextPageButton.IsEnabled = ((long)_documentPageIndex + 1) * DocumentPageSize < total;
    }

    private void RebuildDocumentColumns(IReadOnlyList<BsonDocument> docs)
    {
        DocumentsGrid.ItemsSource = null;
        DocumentsGrid.Columns.Clear();

        var fields = new[] { "_id" }
            .Concat(docs.SelectMany(document => document.Keys))
            .Distinct(StringComparer.Ordinal);

        foreach (var field in fields)
        {
            DocumentsGrid.Columns.Add(new DataGridTextColumn
            {
                Header = field,
                Binding = new Binding
                {
                    Converter = DocumentFieldConverter.Instance,
                    ConverterParameter = field,
                    Mode = BindingMode.OneWay
                },
                Width = DataGridLength.Auto,
                MinWidth = 80,
                MaxWidth = 360
            });
        }
    }

    private void SelectDocumentRow(IEnumerable<DocumentRow> rows, BsonValue id)
    {
        var selectedRow = rows.FirstOrDefault(row =>
            row.Document.TryGetValue("_id", out var rowId) && rowId.Equals(id));
        if (selectedRow == null) return;

        DocumentsGrid.SelectedItem = selectedRow;
        DocumentsGrid.ScrollIntoView(selectedRow);
    }

    private void UpdateSelectedCollectionCount()
    {
        if (SelectedCollection is not { } name || DbTree.Items.Count == 0) return;

        var count = _db.Count(name);
        var root = (TreeViewItem)DbTree.Items[0];
        foreach (TreeViewItem collection in root.Items)
        {
            if (collection.Tag is not TreeInfo { Collection: var collectionName } || collectionName != name)
                continue;

            SetNodeText(collection, $"{name}  ({count})");
            foreach (TreeViewItem child in collection.Items)
            {
                if (child.Tag is TreeInfo { Kind: "documents" })
                    SetNodeText(child, $"Documents ({count})");

                if (child.Tag is TreeInfo { Kind: "details" })
                {
                    foreach (TreeViewItem detail in child.Items)
                    {
                        if (GetNodeText(detail)?.StartsWith("Count:") == true)
                            SetNodeText(detail, $"Count: {count}");
                    }
                }
            }

            break;
        }
    }

    private static string? GetNodeText(TreeViewItem item)
        => (item.Header as StackPanel)?.Children.OfType<TextBlock>().LastOrDefault()?.Text;

    private static void SetNodeText(TreeViewItem item, string text)
    {
        if (item.Header is StackPanel panel && panel.Children.OfType<TextBlock>().LastOrDefault() is { } label)
            label.Text = text;
    }

    // Document editor

    private void DocumentsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DocumentsGrid.SelectedItem is not DocumentRow row) return;

        _editingId = row.Document.TryGetValue("_id", out var id) ? id : null;
        _fields.Clear();
        foreach (var pair in row.Document)
        {
            var (type, text) = BsonValueConverter.ToText(pair.Value);
            _fields.Add(new FieldRow
            {
                Name = pair.Key,
                Type = type,
                Value = text,
                IsKey = pair.Key == "_id"
            });
        }

        EditorTitle.Text = "Document Editor";
    }

    private void NewDocument_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireCollection()) return;

        DocumentsGrid.SelectedItem = null;
        _editingId = null;
        _fields.Clear();
        _fields.Add(new FieldRow { Name = "Name", Type = "String", Value = "" });
        EditorTitle.Text = "New document";
    }

    private void AddField_Click(object sender, RoutedEventArgs e)
        => _fields.Add(new FieldRow { Name = "Field", Type = "String", Value = "" });

    private void RemoveField_Click(object sender, RoutedEventArgs e)
    {
        if (FieldsGrid.SelectedItem is FieldRow { IsKey: true })
        {
            MessageBox.Show("The _id key cannot be removed from an existing document.");
            return;
        }

        if (FieldsGrid.SelectedItem is FieldRow row)
            _fields.Remove(row);
        else
            MessageBox.Show("Select a field row first.", "Studio for LiteDB Pro");
    }

    private void FieldsGrid_BeginningEdit(object sender, DataGridBeginningEditEventArgs e)
    {
        if (e.Row.Item is FieldRow { IsKey: true }) e.Cancel = true;
    }

    private void FieldsGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Keep content-sized name/type columns within the panel so Value can fill the rest.
        var usableWidth = Math.Max(0, e.NewSize.Width - 26);
        FieldsGrid.Columns[0].MaxWidth = Math.Max(80, usableWidth * 0.36);
        FieldsGrid.Columns[1].MaxWidth = Math.Max(75, usableWidth * 0.25);
    }

    private void SaveDocument_Click(object sender, RoutedEventArgs e)
    {
        if (!RequireCollection()) return;

        FieldsGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        FieldsGrid.CommitEdit(DataGridEditingUnit.Row, true);

        try
        {
            var doc = BuildEditedDocument();
            var inserted = _editingId == null;
            BsonValue savedId;
            if (inserted)
            {
                savedId = _db.InsertWithId(SelectedCollection!, doc);
                doc["_id"] = savedId;
            }
            else
            {
                savedId = _editingId!;
                _db.Update(SelectedCollection!, doc);
            }
            _editingId = savedId;
            RefreshDocuments(savedId, preserveEditor: true);
            UpdateSelectedCollectionCount();
            EditorTitle.Text = "Saved document";
            if (DocumentsGrid.SelectedItem is DocumentRow)
                StatusText.Text = inserted ? "Document inserted and selected." : "Document saved and selected.";
            else
                StatusText.Text = inserted
                    ? "Document inserted. It is outside the current page or filter."
                    : "Document saved. It is outside the current page or filter.";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private BsonDocument BuildEditedDocument()
    {
        var doc = new BsonDocument();
        foreach (var field in _fields)
        {
            var key = field.Name.Trim();
            if (key.Length == 0) throw new FormatException("Field name cannot be empty.");

            var value = BsonValueConverter.FromText(field.Type, field.Value);
            if (key == "_id" && _editingId != null && !value.Equals(_editingId))
                throw new InvalidOperationException("Changing _id of an existing document is not supported.");
            if (doc.ContainsKey(key)) throw new FormatException($"Duplicate field: {key}");

            doc[key] = value;
        }

        if (_editingId != null && _fields.Any(field =>
                field.IsKey && (field.Name != "_id" ||
                    !doc.TryGetValue("_id", out var keyValue) || !keyValue.Equals(_editingId))))
            throw new InvalidOperationException("The _id key of an existing document cannot be changed.");

        if (_editingId != null && !doc.ContainsKey("_id"))
            doc["_id"] = _editingId;

        return doc;
    }

    private void ClearEditor()
    {
        _editingId = null;
        _fields.Clear();
        EditorTitle.Text = "Document Editor";
    }

    private bool RequireCollection()
    {
        if (!_db.IsOpen)
        {
            MessageBox.Show("Open a database first.");
            return false;
        }

        if (SelectedCollection == null)
        {
            MessageBox.Show("Create or select a collection first.");
            return false;
        }

        return true;
    }

    private void DeleteDocument_Click(object sender, RoutedEventArgs e)
    {
        if (DocumentsGrid.SelectedItem is not DocumentRow row || SelectedCollection is not { } collection)
        {
            MessageBox.Show("Select a document first.");
            return;
        }

        var confirmation = MessageBox.Show(
            $"Delete document {row.Id} from '{collection}'?",
            "Confirm Delete", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes) return;

        try
        {
            if (row.Document.TryGetValue("_id", out var id))
                _db.Delete(collection, id);
            RefreshAll();
            StatusText.Text = "Document deleted.";
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }
}
