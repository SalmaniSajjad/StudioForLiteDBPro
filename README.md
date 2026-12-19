# Studio for LiteDB Pro

A WPF desktop application for browsing and editing LiteDB database files, with a command editor that runs LiteDB's native SQL-like syntax.

   ![A preview of the application](docs/images/screenshot.png)


## Features
- Open a LiteDB file with an optional password or in read-only mode; browse collections and documents.
- Use **Make read-only** or **Make read/write** on the toolbar, or toggle **Database > Read-only mode**. Commit or roll back any active transaction first.
- Use either **Refresh** button or **F5** in Browse to reload all collections and the current document page.
- Press **Ctrl+C** to copy the current cell in the document list or editor. When editing text, selected text takes precedence.
- Page through every document in a collection and filter by field name or value across the full collection.
- Insert, edit, and delete documents through the graphical interface.
- Create or drop collections, with confirmation before dropping.
- Edit scalar fields: String, Int32, Int64, Double, Decimal, Boolean, DateTime, Guid, ObjectId, and Null.
- LiteDB command editor with tabular results and studio shortcuts.
- Timestamped backup files.
- English interface, menu bar, icon buttons with tooltips, and keyboard shortcuts.
- Database Explorer tree: Database → Collection → Documents / Indexes / Details.
- Resizable explorer, documents, and editor panels; document and editor lists scroll.
- Begin / Commit / Rollback transaction controls with active-transaction status.

## Requirements
- Windows 10/11
- .NET 8 SDK to build from source. The portable releases include the runtime.

From the project folder, run:

```powershell
dotnet restore .\StudioForLiteDBPro\StudioForLiteDBPro.csproj
dotnet run --project .\StudioForLiteDBPro\StudioForLiteDBPro.csproj
```

## Portable Windows releases

Run the publish script from the project folder with the .NET SDK installed:

```powershell
.\Publish-Portable.ps1
```

The script creates separate self-contained builds in `artifacts\portable\win-x86` and `artifacts\portable\win-x64`, plus a ZIP for each architecture. Use `win-x86` on 32-bit Windows and `win-x64` on 64-bit Windows. Extract the matching ZIP and run `StudioForLiteDBPro.exe`; no installer or .NET runtime installation is needed. The output is a single executable that extracts bundled native components to a temporary directory when it runs.

WPF can be built with Windows targeting enabled on Linux, but the application itself runs only on Windows.

## LiteDB commands
```sql
SELECT $ FROM Customers WHERE Age >= 18 ORDER BY Age DESC LIMIT 100;
SELECT Name, Age FROM Customers;
SELECT COUNT(*) AS Total FROM Customers;
INSERT INTO Customers VALUES { Name: 'Sara', Age: 28, Active: true };
UPDATE Customers SET Age = 29 WHERE Name = 'Sara';
DELETE Customers WHERE _id = 1;
CREATE INDEX idx_age ON Customers(Age);
DROP INDEX Customers.idx_age;
DROP COLLECTION Customers;
```

The editor sends commands to LiteDB's native engine and displays document rows or scalar results. For supported syntax, see the [LiteDB command reference](https://www.litedb.org/api/). Run one command at a time; this is LiteDB syntax, not SQL Server T-SQL.

The studio also accepts these convenience commands:

```sql
SHOW COLLECTIONS;
CREATE COLLECTION Customers;
SELECT * FROM Customers;
INSERT INTO Customers (Name, Age, Active) VALUES ('Sara', 28, TRUE);
DELETE FROM Customers WHERE _id = 1;
BEGIN TRANSACTION;
COMMIT;
ROLLBACK;
```

`SELECT *` maps to LiteDB's `SELECT $`, and `DELETE FROM` maps to LiteDB's `DELETE` syntax. The other shortcuts use the studio's existing collection and insert helpers.

## Safety and limitations
- The Open Database dialog accepts the password for an encrypted file. The password is kept only for the current connection and is required again next time you open the file.
- Read-only mode disables graphical edits and transactions. The command editor allows collection browsing, SELECT, and EXPLAIN SELECT; write commands are rejected.
- LiteDB uses an exclusive file lock. Close any other application that has the database open before opening it here.
- Back up the original database before editing. The Backup button writes a timestamped copy next to the database.
- The graphical editor currently supports scalar values only. Nested documents and arrays are not editable in the field grid.
- Do not open the same database file concurrently from multiple processes or over a network share.
- Do not create a backup while a transaction is active; backup closes and reopens the database.
- Changes made after Begin are pending until Commit. Rollback discards those changes.
