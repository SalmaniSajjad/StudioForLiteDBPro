using System.Text.RegularExpressions;
using LiteDB;

namespace StudioForLiteDBPro.Core;

public sealed record SqlResult(string Message, IReadOnlyList<BsonDocument>? Documents = null);

/// <summary>Runs LiteDB commands, with a few studio-specific convenience commands.</summary>
public sealed class SqlLikeEngine(DatabaseService database)
{
    public SqlResult Execute(string sql)
    {
        if (!database.IsOpen) throw new InvalidOperationException("Open a database file first.");
        var command = sql.Trim().TrimEnd(';').Trim();
        if (command.Length == 0) throw new FormatException("Empty command.");

        if (Regex.IsMatch(command, @"^SHOW\s+COLLECTIONS$", RegexOptions.IgnoreCase))
        {
            var collections = database.GetCollections();
            var rows = collections.Select(name => new BsonDocument { ["Collection"] = name }).ToList();
            return new SqlResult($"{rows.Count} collection(s).", rows);
        }

        var createCollection = Regex.Match(command, @"^CREATE\s+COLLECTION\s+([\w-]+)$", RegexOptions.IgnoreCase);
        if (createCollection.Success)
        {
            var created = database.CreateCollection(createCollection.Groups[1].Value);
            return new SqlResult(created ? "Collection created." : "Collection already exists.");
        }

        var columnInsert = Regex.Match(
            command, @"^INSERT\s+INTO\s+([\w-]+)\s*\((.+)\)\s*VALUES\s*\((.+)\)$", RegexOptions.IgnoreCase);
        if (columnInsert.Success)
        {
            var fields = SplitCsv(columnInsert.Groups[2].Value);
            var values = SplitCsv(columnInsert.Groups[3].Value);
            if (fields.Count != values.Count) throw new FormatException("Column/value count mismatch.");

            var document = new BsonDocument();
            for (var i = 0; i < fields.Count; i++)
                document[UnquoteName(fields[i])] = BsonValueConverter.ParseLiteral(values[i]);

            database.Insert(columnInsert.Groups[1].Value, document);
            return new SqlResult("1 document inserted.");
        }

        if (Regex.IsMatch(command, @"^BEGIN(?:\s+(?:TRANS|TRANSACTION))?$", RegexOptions.IgnoreCase))
            return new SqlResult(database.BeginTransaction() ? "Transaction started." : "Transaction already active.");
        if (Regex.IsMatch(command, @"^COMMIT(?:\s+(?:TRANS|TRANSACTION))?$", RegexOptions.IgnoreCase))
        {
            database.CommitTransaction();
            return new SqlResult("Transaction committed.");
        }
        if (Regex.IsMatch(command, @"^ROLLBACK(?:\s+(?:TRANS|TRANSACTION))?$", RegexOptions.IgnoreCase))
        {
            database.RollbackTransaction();
            return new SqlResult("Transaction rolled back.");
        }

        // LiteDB's full-document projection is $, while the studio has long accepted *.
        var nativeCommand = Regex.Replace(
            command, @"^((?:EXPLAIN\s+)?SELECT\s+)\*(?=\s|$)",
            match => match.Groups[1].Value + "$", RegexOptions.IgnoreCase);
        nativeCommand = Regex.Replace(
            nativeCommand, @"^DELETE\s+FROM\s+", "DELETE ", RegexOptions.IgnoreCase);
        var results = database.ExecuteNativeSql(nativeCommand);
        var documents = results.Select(value => value.IsDocument
            ? value.AsDocument
            : new BsonDocument { ["Result"] = value }).ToList();
        var message = results.Count switch
        {
            0 => "Command executed.",
            1 when !results[0].IsDocument => $"Result: {results[0]}",
            _ => $"{results.Count} result(s)."
        };
        return new SqlResult(message, documents);
    }

    private static string UnquoteName(string input) => input.Trim().Trim('`', '[', ']');

    private static List<string> SplitCsv(string input)
    {
        var result = new List<string>(); var start = 0; char quote = '\0';
        for (var i = 0; i < input.Length; i++)
        {
            var c = input[i];
            if (quote != '\0') { if (c == quote) { if (i + 1 < input.Length && input[i + 1] == quote) i++; else quote = '\0'; } }
            else if (c is '\'' or '"') quote = c;
            else if (c == ',') { result.Add(input[start..i].Trim()); start = i + 1; }
        }
        if (quote != '\0') throw new FormatException("Unterminated quoted string.");
        result.Add(input[start..].Trim());
        return result;
    }
}

public static class SqlHelp
{
    public const string Text = """
HELP

LiteDB commands are sent to the database engine. Examples:
SELECT $ FROM Customers WHERE Age >= 18 ORDER BY Age DESC LIMIT 100;
SELECT Name, Age FROM Customers WHERE Active = true;
SELECT COUNT(*) AS Total FROM Customers;
EXPLAIN SELECT $ FROM Customers WHERE Age >= 18;
INSERT INTO Customers VALUES { Name: 'Sara', Age: 28, Active: true };
UPDATE Customers SET Age = 29 WHERE Name = 'Sara';
DELETE FROM Customers WHERE _id = 1;
CREATE INDEX idx_age ON Customers(Age);
DROP INDEX Customers.idx_age;
DROP COLLECTION Customers;

Studio shortcuts:
SHOW COLLECTIONS;
CREATE COLLECTION Customers;
SELECT * FROM Customers;
INSERT INTO Customers (Name, Age, Active) VALUES ('Sara', 28, TRUE);
BEGIN TRANSACTION;
COMMIT;
ROLLBACK;

Run one command at a time. SELECT * is treated as SELECT $; DELETE FROM is treated as DELETE.
This is LiteDB syntax, not SQL Server T-SQL. LiteDB reports unsupported commands.
""";
}
