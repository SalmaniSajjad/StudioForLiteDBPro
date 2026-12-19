using LiteDB;

namespace StudioForLiteDBPro.Core;

public sealed record DocumentPage(IReadOnlyList<BsonDocument> Documents, long TotalCount);

/// <summary>
/// Thin, thread-safe wrapper around a single LiteDatabase instance.
/// LiteDB locks the file exclusively, so exactly one instance must own the file.
/// </summary>
public sealed class DatabaseService : IDisposable
{
    private readonly object _gate = new();
    private LiteDatabase? _db;
    private ConnectionString? _connection;
    public string? FilePath { get; private set; }
    public bool IsReadOnly { get; private set; }
    public bool IsOpen => _db != null;

    public void Open(string path, bool readOnly = false, string? password = null)
    {
        lock (_gate)
        {
            CloseLocked();
            var connection = new ConnectionString
            {
                Filename = path,
                ReadOnly = readOnly,
                Password = string.IsNullOrEmpty(password) ? null : password
            };
            var database = new LiteDatabase(connection);
            try
            {
                _ = database.GetCollectionNames().ToList();
            }
            catch
            {
                database.Dispose();
                throw;
            }
            _db = database;
            _connection = connection;
            FilePath = path;
            IsReadOnly = readOnly;
        }
    }

    public void SetReadOnly(bool readOnly)
    {
        lock (_gate)
        {
            var previous = _connection ?? throw new InvalidOperationException("No database is open.");
            if (readOnly == IsReadOnly) return;
            if (IsInTransaction)
                throw new InvalidOperationException("Commit or roll back the transaction before switching modes.");

            try
            {
                Open(previous.Filename, readOnly, previous.Password);
            }
            catch (Exception switchError)
            {
                try
                {
                    Open(previous.Filename, previous.ReadOnly, previous.Password);
                }
                catch (Exception restoreError)
                {
                    throw new AggregateException("Could not switch modes or restore the previous connection.", switchError, restoreError);
                }
                throw;
            }
        }
    }

    public void RefreshReadOnlyConnection()
    {
        lock (_gate)
        {
            if (_connection is { ReadOnly: true } connection)
                Open(connection.Filename, true, connection.Password);
        }
    }

    public void Close()
    {
        lock (_gate) CloseLocked();
    }

    private void CloseLocked()
    {
        _db?.Dispose();
        _db = null;
        _connection = null;
        FilePath = null;
        IsReadOnly = false;
        IsInTransaction = false;
    }

    private LiteDatabase Db => _db ?? throw new InvalidOperationException("No database is open. Open a .db file first.");

    private void EnsureWritable()
    {
        if (IsReadOnly) throw new InvalidOperationException("The database is open in read-only mode.");
    }

    public IReadOnlyList<string> GetCollections()
    {
        lock (_gate) return Db.GetCollectionNames().ToList();
    }

    public List<BsonDocument> GetDocuments(string collection, int limit = 1000)
    {
        lock (_gate) return Db.GetCollection(collection).FindAll().Take(limit).ToList();
    }

    public IReadOnlyList<BsonValue> ExecuteNativeSql(string command)
    {
        lock (_gate)
        {
            if (IsReadOnly && !System.Text.RegularExpressions.Regex.IsMatch(
                    command, @"^\s*(?:SELECT|EXPLAIN\s+SELECT)\b",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                throw new InvalidOperationException("Only SELECT and EXPLAIN SELECT commands can run in read-only mode.");
            using var reader = Db.Execute(command);
            var results = new List<BsonValue>();
            while (reader.Read()) results.Add(reader.Current);
            return results;
        }
    }

    public DocumentPage GetDocumentPage(string collection, int pageIndex, int pageSize, string? filter)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);

        var search = filter?.Trim() ?? "";
        var offset = (long)pageIndex * pageSize;

        lock (_gate)
        {
            var documents = Db.GetCollection(collection);
            if (search.Length == 0)
            {
                var total = documents.LongCount();
                List<BsonDocument> page;
                if (offset >= total)
                {
                    page = [];
                }
                else if (offset <= int.MaxValue)
                {
                    page = documents.Find(Query.All(), (int)offset, pageSize).ToList();
                }
                else
                {
                    // LiteDB's skip parameter is an int. Stream beyond that range if needed.
                    page = [];
                    long position = 0;
                    foreach (var document in documents.FindAll())
                    {
                        if (position++ < offset) continue;
                        page.Add(document);
                        if (page.Count == pageSize) break;
                    }
                }
                return new DocumentPage(page, total);
            }

            var matches = new List<BsonDocument>(pageSize);
            long totalMatches = 0;
            foreach (var document in documents.FindAll())
            {
                if (!MatchesDocumentFilter(document, search)) continue;
                if (totalMatches >= offset && matches.Count < pageSize)
                    matches.Add(document);
                totalMatches++;
            }

            return new DocumentPage(matches, totalMatches);
        }
    }

    private static bool MatchesDocumentFilter(BsonDocument document, string search)
        => document.Any(field =>
            field.Key.Contains(search, StringComparison.OrdinalIgnoreCase) ||
            (field.Value.IsString ? field.Value.AsString : field.Value.ToString())
                .Contains(search, StringComparison.OrdinalIgnoreCase));

    public long Count(string collection)
    {
        lock (_gate) return Db.GetCollection(collection).Count();
    }

    public bool Insert(string collection, BsonDocument doc)
        => InsertWithId(collection, doc) != null;

    public BsonValue InsertWithId(string collection, BsonDocument doc)
    {
        lock (_gate)
        {
            EnsureWritable();
            var col = Db.GetCollection(collection);
            return col.Insert(doc);
        }
    }

    public bool Update(string collection, BsonDocument doc)
    {
        lock (_gate)
        {
            EnsureWritable();
            if (!doc.TryGetValue("_id", out var id))
                throw new InvalidOperationException("Document must contain _id to update.");
            return Db.GetCollection(collection).Update(doc);
        }
    }

    public bool Upsert(string collection, BsonDocument doc)
    {
        lock (_gate) { EnsureWritable(); return Db.GetCollection(collection).Upsert(doc); }
    }

    public bool Delete(string collection, BsonValue id)
    {
        lock (_gate) { EnsureWritable(); return Db.GetCollection(collection).Delete(id); }
    }

    public int DeleteAll(string collection)
    {
        lock (_gate) { EnsureWritable(); return Db.GetCollection(collection).DeleteAll(); }
    }

    public bool CreateCollection(string name)
    {
        lock (_gate)
        {
            EnsureWritable();
            if (Db.CollectionExists(name)) return false;
            var collection = Db.GetCollection(name);
            var id = collection.Insert(new BsonDocument());
            collection.Delete(id);
            return true;
        }
    }

    public bool DropCollection(string name)
    {
        lock (_gate) { EnsureWritable(); return Db.DropCollection(name); }
    }

    // ---- Transactions (LiteDB 5) ----
    public bool IsInTransaction { get; private set; }
    public bool BeginTransaction()
    {
        lock (_gate) { EnsureWritable(); if (IsInTransaction) return false; Db.BeginTrans(); IsInTransaction = true; return true; }
    }
    public void CommitTransaction()
    {
        lock (_gate) { EnsureWritable(); if (!IsInTransaction) return; Db.Commit(); IsInTransaction = false; }
    }
    public void RollbackTransaction()
    {
        lock (_gate) { EnsureWritable(); if (!IsInTransaction) return; Db.Rollback(); IsInTransaction = false; }
    }
    public IReadOnlyList<string> GetIndexes(string collection)
    {
        lock (_gate)
        {
            try
            {
                // LiteDB exposes index metadata through its internal $indexes system collection.
                return Db.GetCollection("$indexes").FindAll()
                    .Where(d => d.TryGetValue("collection", out var c) && c.AsString == collection)
                    .Select(d => d.TryGetValue("name", out var n) ? n.AsString : d.ToString())
                    .ToList();
            }
            catch { return ["Index metadata unavailable in this LiteDB version"]; }
        }
    }

    /// <summary>Creates a timestamped copy of the open file next to it. DB must be closed first by caller file copy semantics — handled by closing/reopening.</summary>
    public string Backup()
    {
        lock (_gate)
        {
            if (FilePath == null || _connection == null) throw new InvalidOperationException("No database is open.");
            var path = FilePath;
            var connection = _connection;
            CloseLocked();
            var backup = path + ".backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            try
            {
                File.Copy(path, backup, overwrite: true);
            }
            finally
            {
                _db = new LiteDatabase(connection);
                _connection = connection;
                FilePath = path;
                IsReadOnly = connection.ReadOnly;
            }
            return backup;
        }
    }

    public void Dispose() => Close();
}
