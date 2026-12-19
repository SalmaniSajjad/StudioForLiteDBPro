using System.Windows;
using System.Windows.Media;

namespace StudioForLiteDBPro;

public partial class MainWindow
{
    // Transactions

    private void BeginTx_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_db.IsOpen)
            {
                MessageBox.Show("Open a database first.");
                return;
            }

            if (_db.BeginTransaction())
                StatusText.Text = "Transaction started — changes are pending until Commit.";
            UpdateTxUi();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void CommitTx_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _db.CommitTransaction();
            StatusText.Text = "Transaction committed.";
            UpdateTxUi();
            RefreshAll();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void RollbackTx_Click(object sender, RoutedEventArgs e)
    {
        var confirmation = MessageBox.Show(
            "Rollback will discard all changes in the current transaction. Continue?",
            "Confirm Rollback", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (confirmation != MessageBoxResult.Yes) return;

        try
        {
            _db.RollbackTransaction();
            StatusText.Text = "Transaction rolled back.";
            UpdateTxUi();
            RefreshAll();
        }
        catch (Exception ex)
        {
            ShowError(ex);
        }
    }

    private void UpdateTxUi()
    {
        var active = _db.IsOpen && _db.IsInTransaction;
        ReadOnlyMenuItem.IsEnabled = _db.IsOpen && !active;
        TxText.Text = active ? "● Transaction active — Commit / Rollback" : "No active transaction";
        TxBadge.Background = (Brush)new BrushConverter().ConvertFromString(active ? "#B45309" : "#334155")!;
        CommitTxBtn.IsEnabled = active;
        RollbackTxBtn.IsEnabled = active;
        BeginTxBtn.IsEnabled = _db.IsOpen && !_db.IsReadOnly && !active;
        TxStatusText.Text = active ? "TX ACTIVE" : "";
    }
}
