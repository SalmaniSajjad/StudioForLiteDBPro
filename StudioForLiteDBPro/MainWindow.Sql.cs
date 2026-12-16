using System.Data;
using System.Text.RegularExpressions;
using System.Windows;
using LiteDB;
using StudioForLiteDBPro.Core;

namespace StudioForLiteDBPro;

public partial class MainWindow
{
    // SQL-like commands

    private void RunSql_Click(object sender, RoutedEventArgs e) => RunSql();

    private void RunSql()
    {
        if (SqlInput.Text.Trim().Equals("HELP", StringComparison.OrdinalIgnoreCase))
        {
            SqlInput.Text = SqlHelp.Text;
            return;
        }

        try
        {
            var result = _sql.Execute(SqlInput.Text);
            SqlOutput.Text = result.Message;
            SqlResultsGrid.ItemsSource = ToTable(result.Documents)?.DefaultView;
            StatusText.Text = "Command executed.";

            var collectionMatch = Regex.Match(
                SqlInput.Text,
                @"(?:FROM|INTO|UPDATE|COLLECTION)\s+([\w-]+)",
                RegexOptions.IgnoreCase);
            if (collectionMatch.Success)
            {
                if (_selectedCollection != collectionMatch.Groups[1].Value) ResetDocumentBrowseState();
                _selectedCollection = collectionMatch.Groups[1].Value;
            }

            RefreshAll();
            UpdateTxUi();
        }
        catch (Exception ex)
        {
            SqlResultsGrid.ItemsSource = null;
            SqlOutput.Text = "Error: " + ex.Message;
            StatusText.Text = "Command failed.";
        }
    }

    private static DataTable? ToTable(IReadOnlyList<BsonDocument>? docs)
    {
        if (docs == null) return null;

        var table = new DataTable();
        var columns = docs.SelectMany(document => document.Keys).Distinct().ToList();
        foreach (var column in columns)
            table.Columns.Add(column, typeof(string));

        foreach (var document in docs)
        {
            var row = table.NewRow();
            foreach (var column in columns)
            {
                if (document.TryGetValue(column, out var value))
                    row[column] = value.IsNull ? "null" : value.IsString ? value.AsString : value.ToString();
            }
            table.Rows.Add(row);
        }

        return table;
    }

    private void SqlHelp_Click(object sender, RoutedEventArgs e)
    {
        SqlInput.Text = SqlHelp.Text;
        SqlOutput.Text = "Run the examples one by one. Click Run or press F5.";
    }

    private void ClearSql_Click(object sender, RoutedEventArgs e)
    {
        SqlInput.Clear();
        SqlOutput.Clear();
        SqlResultsGrid.ItemsSource = null;
    }
}
