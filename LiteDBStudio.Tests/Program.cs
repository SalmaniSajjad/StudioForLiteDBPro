using LiteDB;
using StudioForLiteDBPro.Core;

var file = Path.Combine(Path.GetTempPath(), $"litedb-studio-smoke-{Guid.NewGuid():N}.db");
try
{
    using var db = new DatabaseService();
    db.Open(file);
    db.Insert("People", new BsonDocument { ["Name"] = "Sara", ["Age"] = 28 });
    var engine = new SqlLikeEngine(db);
    engine.Execute("CREATE COLLECTION EmptyCollection;");
    if (engine.Execute("SHOW COLLECTIONS;").Documents?.Any(row => row["Collection"].AsString == "EmptyCollection") != true)
        throw new Exception("Studio collection shortcuts failed");
    var selected = engine.Execute("SELECT * FROM People WHERE Age >= 18;");
    if (selected.Documents?.Count != 1) throw new Exception("SELECT failed");
    if (engine.Execute("SELECT * FROM People WHERE Age >= 18 ORDER BY Age DESC;").Documents?.Count != 1)
        throw new Exception("SELECT * shortcut failed with native clauses");
    var projected = engine.Execute("SELECT Name, Age FROM People WHERE Age >= 18 ORDER BY Age DESC;");
    if (projected.Documents?.Single()["Name"].AsString != "Sara") throw new Exception("Native projection failed");
    var updated = engine.Execute("UPDATE People SET Age = 29 WHERE Name = 'Sara';");
    if (updated.Documents?.Single()["Result"].AsInt32 != 1) throw new Exception("Native UPDATE failed");
    var originalId = db.GetDocuments("People")[0]["_id"];
    try { engine.Execute("UPDATE People SET _id = 999 WHERE Name = 'Sara';"); throw new Exception("_id update was allowed"); }
    catch (LiteException) { }
    if (!db.GetDocuments("People")[0]["_id"].Equals(originalId)) throw new Exception("_id changed");
    var countResult = engine.Execute("SELECT COUNT(*) AS Total FROM People;");
    if (countResult.Documents?.Single()["Total"].AsInt32 != 1) throw new Exception("Native aggregate failed");
    var inserted = engine.Execute("INSERT INTO People (Name, Age) VALUES ('Ali', 15);");
    if (!inserted.Message.StartsWith("1 ")) throw new Exception("INSERT failed");
    var nativeInserted = engine.Execute("INSERT INTO NativePeople VALUES { Name: 'Mina', Age: 31 };");
    if (nativeInserted.Documents?.Single()["Result"].AsInt32 != 1) throw new Exception("Native INSERT failed");
    var indexResult = engine.Execute("CREATE INDEX idx_age ON People(Age);");
    if (indexResult.Documents?.Single()["Result"].AsBoolean != true) throw new Exception("Native CREATE INDEX failed");
    var deleted = engine.Execute("DELETE FROM People WHERE Age < 18;");
    if (deleted.Documents?.Single()["Result"].AsInt32 != 1) throw new Exception("DELETE FROM shortcut failed");
    db.BeginTransaction();
    engine.Execute("INSERT INTO People (Name, Age) VALUES ('Temp', 99);");
    db.RollbackTransaction();
    var afterRollback = engine.Execute("SELECT * FROM People WHERE Name = 'Temp';");
    if (afterRollback.Documents?.Count != 0) throw new Exception("ROLLBACK failed");
    db.BeginTransaction();
    db.Insert("People", new BsonDocument { ["Name"] = "Kept", ["Age"] = 5 });
    db.CommitTransaction();

    db.BeginTransaction();
    for (var i = 0; i < 1005; i++)
        db.Insert("Paged", new BsonDocument { ["Sequence"] = i, ["Label"] = i == 1004 ? "Needle" : "Other" });
    db.CommitTransaction();

    var firstPage = db.GetDocumentPage("Paged", 0, 1000, "");
    var secondPage = db.GetDocumentPage("Paged", 1, 1000, "");
    if (firstPage.TotalCount != 1005 || firstPage.Documents.Count != 1000 || secondPage.Documents.Count != 5)
        throw new Exception("Document paging failed.");
    var sequences = firstPage.Documents.Concat(secondPage.Documents)
        .Select(document => document["Sequence"].AsInt32).ToHashSet();
    if (sequences.Count != 1005) throw new Exception("Document pages omitted or repeated rows.");

    var filteredPage = db.GetDocumentPage("Paged", 0, 1000, "needle");
    if (filteredPage.TotalCount != 1 || filteredPage.Documents.Single()["Sequence"].AsInt32 != 1004)
        throw new Exception("Collection-wide filtering failed.");
    if (db.GetDocumentPage("Paged", 0, 1000, "sequence").TotalCount != 1005)
        throw new Exception("Field-name filtering failed.");
    if (db.GetDocumentPage("Paged", 0, 1000, "absent").TotalCount != 0)
        throw new Exception("Empty filter result failed.");
    var largeUpdate = engine.Execute("UPDATE Paged SET Label = 'Updated' WHERE Sequence >= 1000;");
    if (largeUpdate.Documents?.Single()["Result"].AsInt32 != 5)
        throw new Exception("Native UPDATE did not reach later documents.");
    engine.Execute("BEGIN TRANSACTION;");
    if (!db.IsInTransaction) throw new Exception("SQL BEGIN did not update transaction state.");
    engine.Execute("ROLLBACK;");
    if (db.IsInTransaction) throw new Exception("SQL ROLLBACK did not update transaction state.");
    Console.WriteLine("Smoke test passed.");
}
finally { if (File.Exists(file)) File.Delete(file); }

var encryptedFile = Path.Combine(Path.GetTempPath(), $"litedb-studio-encrypted-{Guid.NewGuid():N}.db");
string? backupFile = null;
const string password = "sample;password=value";
try
{
    using var db = new DatabaseService();
    db.Open(encryptedFile, password: password);
    db.Insert("Protected", new BsonDocument { ["Name"] = "Saved" });
    db.Close();

    db.Open(encryptedFile, readOnly: true, password: password);
    if (!db.IsReadOnly || db.GetDocuments("Protected").Single()["Name"].AsString != "Saved")
        throw new Exception("Encrypted read-only opening failed.");
    try { db.Insert("Protected", new BsonDocument { ["Name"] = "Blocked" }); throw new Exception("Read-only insert succeeded."); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("read-only")) { }
    try { db.CreateCollection("Blocked"); throw new Exception("Read-only collection creation succeeded."); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("read-only")) { }
    try { db.ExecuteNativeSql("INSERT INTO Protected VALUES { Name: 'Blocked' };"); throw new Exception("Read-only native insert succeeded."); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("read-only")) { }
    try { new SqlLikeEngine(db).Execute("COMMIT;"); throw new Exception("Read-only transaction command succeeded."); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("read-only")) { }
    if (db.GetDocuments("Protected").Count != 1)
        throw new Exception("Read-only command changed the database.");

    backupFile = db.Backup();
    if (!db.IsReadOnly || db.GetDocuments("Protected").Count != 1 || !File.Exists(backupFile))
        throw new Exception("Backup did not preserve encrypted read-only connection.");
    db.SetReadOnly(false);
    if (db.IsReadOnly || !db.CreateCollection("Added"))
        throw new Exception("Switching to writable mode failed.");
    db.BeginTransaction();
    try { db.SetReadOnly(true); throw new Exception("Mode changed during a transaction."); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("transaction")) { }
    if (!db.IsInTransaction || db.IsReadOnly) throw new Exception("Mode switch interrupted transaction.");
    db.RollbackTransaction();
    db.SetReadOnly(true);
    db.RefreshReadOnlyConnection();
    if (!db.IsReadOnly || !db.GetCollections().Contains("Added"))
        throw new Exception("Read-only refresh lost the new collection.");
    try { db.DropCollection("Added"); throw new Exception("Read-only drop succeeded."); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("read-only")) { }
    db.Close();

    try { db.Open(encryptedFile, password: "wrong password"); throw new Exception("Incorrect password was accepted."); }
    catch (LiteException) { }
    if (db.IsOpen) throw new Exception("Failed opening left a database connection active.");
    db.Open(encryptedFile, password: password);
    if (db.IsReadOnly || !db.Insert("Protected", new BsonDocument { ["Name"] = "Writable" }))
        throw new Exception("Encrypted writable opening failed.");
    db.Close();
    using (var fileLock = new FileStream(encryptedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
    {
        try { db.Open(encryptedFile, password: password); throw new Exception("Locked database was opened."); }
        catch (Exception ex) when (HasSharingViolation(ex)) { }
    }
    if (db.IsOpen) throw new Exception("Locked opening left a database connection active.");
    Console.WriteLine("Encrypted and read-only opening test passed.");
}
finally
{
    if (File.Exists(encryptedFile)) File.Delete(encryptedFile);
    if (backupFile != null && File.Exists(backupFile)) File.Delete(backupFile);
}

static bool HasSharingViolation(Exception exception)
{
    for (var current = exception; current != null; current = current.InnerException)
        if (current is IOException && (current.HResult & 0xFFFF) is 32 or 33)
            return true;
    return false;
}
