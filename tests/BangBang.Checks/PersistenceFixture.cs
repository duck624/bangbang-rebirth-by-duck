using BangBang.Infrastructure;
using Npgsql;

static class PersistenceFixture
{
    public static void Seed(string root, string dataRoot, string username)
    {
        root = Path.GetFullPath(root); dataRoot = Path.GetFullPath(dataRoot);
        if (!dataRoot.StartsWith(Path.Combine(root, ".run") + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || Path.GetFileName(dataRoot) != "data" || !username.StartsWith("lifecycle_", StringComparison.Ordinal))
            throw new InvalidOperationException("Persistence fixture must use isolated test data/account.");
        string? connection = Environment.GetEnvironmentVariable("BANGBANG_POSTGRES_CONNECTION");
        using var pg = connection is null ? null : NpgsqlDataSource.Create(connection);
        if (connection is not null && !new NpgsqlConnectionStringBuilder(connection).Database!.StartsWith("bb_test_", StringComparison.Ordinal))
            throw new InvalidOperationException("Persistence fixture requires a disposable bb_test_ database.");
        var catalog = new FileCatalog(Path.Combine(root, "content/catalog.json"));
        var tables = new SourceTables(Path.Combine(root, "content/templates"));
        TransactionalPlayerProfiles profiles = pg is null
            ? new SqlitePlayerProfiles(Path.Combine(dataRoot, "bangbang-csharp.sqlite3"), catalog, tables)
            : new PostgresPlayerProfiles(pg, catalog, tables);
        profiles.GrantTestCurrency(username, "persistence-shop-fixture", 0, 0, 10000);
        Console.WriteLine("PASS isolated synthetic shop wallet fixture");
    }
}
