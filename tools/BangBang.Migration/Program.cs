using BangBang.Domain;
using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

if(args.Length==5&&args[0]=="postgres-cutover")
{
    string connection=Environment.GetEnvironmentVariable("BANGBANG_POSTGRES_CONNECTION")??throw new InvalidOperationException("Missing local PostgreSQL connection.");
    using var target=Npgsql.NpgsqlDataSource.Create(connection);
    var report=BangBang.Infrastructure.SqliteToPostgresMigration.Cutover(args[1],args[2],args[3],target,connection,()=>
    {
        var cs=new Npgsql.NpgsqlConnectionStringBuilder(connection);
        var info=new System.Diagnostics.ProcessStartInfo(args[4]){UseShellExecute=false,CreateNoWindow=true,RedirectStandardError=true,RedirectStandardOutput=true};
        foreach(string value in new[]{"-w","-h",cs.Host!,"-p",cs.Port.ToString(CultureInfo.InvariantCulture),"-U",cs.Username!,"-d",cs.Database!,"-Fc","-f",Path.Combine(args[2],"bangbang-rebirth.dump")})info.ArgumentList.Add(value);
        info.Environment["PGPASSWORD"]=cs.Password;
        using var process=System.Diagnostics.Process.Start(info)!;
        var error=process.StandardError.ReadToEndAsync();var output=process.StandardOutput.ReadToEndAsync();
        process.WaitForExit();Task.WaitAll(error,output);
        if(process.ExitCode!=0)throw new InvalidOperationException("PostgreSQL dump failed; provider unchanged.");
    });
    Console.WriteLine($"Cutover verified across {report.Tables.Count} tables. Backups kept; no account values printed.");return 0;
}

if (args.Length == 3 && args[0] == "postgres-backup")
{
    BangBang.Infrastructure.SqliteToPostgresMigration.Backup(args[1],args[2]);
    Console.WriteLine("SQLite backup verified; source unchanged."); return 0;
}
if (args.Length == 3 && args[0] is "postgres-import" or "postgres-verify")
{
    string connection=Environment.GetEnvironmentVariable("BANGBANG_POSTGRES_CONNECTION")
        ?? throw new InvalidOperationException("Set BANGBANG_POSTGRES_CONNECTION locally; do not pass credentials as CLI arguments.");
    using var target=Npgsql.NpgsqlDataSource.Create(connection);
    var report=args[0]=="postgres-import" ? BangBang.Infrastructure.SqliteToPostgresMigration.Import(args[1],target)
        : BangBang.Infrastructure.SqliteToPostgresMigration.Verify(args[1],target);
    File.WriteAllText(args[2],JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
    Console.WriteLine($"Verified {report.Tables.Count} tables; alreadyApplied={report.AlreadyApplied}. No account values printed.");return 0;
}

if (args.Length == 3 && args[0] == "maps-source")
{ SourceMapImport.Run(args[1], args[2]); return 0; }

if (args.Length == 3 && args[0] == "audit-port")
{
    PortAudit.Run(args[1], args[2]); return 0;
}

if (args.Length == 7 && args[0] == "grant-currency")
{
    string project = Path.GetFullPath(args[1]);
    if (!File.Exists(Path.Combine(project, "BangBang.sln"))) throw new ArgumentException("Not the existing C# project.");
    string dataDirectory=Path.GetFullPath(Environment.GetEnvironmentVariable("BangBang__DataRoot")??Path.Combine(project,"data"));
    string settingsFile=Path.Combine(dataDirectory,"postgres-local","database.local.json");
    JsonNode? settings=File.Exists(settingsFile)?JsonNode.Parse(File.ReadAllText(settingsFile)):null;
    string provider=Environment.GetEnvironmentVariable("BangBang__Storage__Provider")??settings?["BangBang"]?["Storage"]?["Provider"]?.GetValue<string>()??"Sqlite";
    var contentRepository = new BangBang.Infrastructure.FileCatalog(Path.Combine(project, "content", "catalog.json"));
    var grantTables = new BangBang.Infrastructure.SourceTables(Path.Combine(project, "content", "templates"));
    string? pgConnection=Environment.GetEnvironmentVariable("ConnectionStrings__BangBangDatabase")??settings?["ConnectionStrings"]?["BangBangDatabase"]?.GetValue<string>();
    using var pgSource=provider.Equals("Postgres",StringComparison.OrdinalIgnoreCase)?Npgsql.NpgsqlDataSource.Create(pgConnection??throw new InvalidOperationException("Missing PostgreSQL connection for grant.")):null;
    BangBang.Infrastructure.TransactionalPlayerProfiles profiles;
    if(pgSource is not null){BangBang.Infrastructure.PostgresDatabase.Initialize(pgSource);profiles=new BangBang.Infrastructure.PostgresPlayerProfiles(pgSource,contentRepository,grantTables);}
    else if(provider.Equals("Sqlite",StringComparison.OrdinalIgnoreCase))
    {
        string database=Path.Combine(dataDirectory,"bangbang-csharp.sqlite3");
        if(!File.Exists(database))throw new FileNotFoundException("C# account database not found.");
        var sqlite=new BangBang.Infrastructure.SqlitePlayerProfiles(database,contentRepository,grantTables);sqlite.Initialize();profiles=sqlite;
    }
    else throw new InvalidOperationException("Unsupported storage provider.");
    var granted = profiles.GrantTestCurrency(args[2], args[3], int.Parse(args[4], CultureInfo.InvariantCulture),
        int.Parse(args[5], CultureInfo.InvariantCulture), int.Parse(args[6], CultureInfo.InvariantCulture));
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        username = granted.Username,
        cash = granted.State.Currency[0],
        golden = granted.State.Currency[1],
        gift = granted.State.Currency[2],
        revision = granted.State.Revision
    }));
    return 0;
}

if (args.Length == 3 && args[0] == "grant-all-skins")
{
    string project = Path.GetFullPath(args[1]);
    if (!File.Exists(Path.Combine(project, "BangBang.sln"))) throw new ArgumentException("Not the existing C# project.");
    string username = args[2];
    string dataDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("BangBang__DataRoot") ?? Path.Combine(project, "data"));
    string settingsFile = Path.Combine(dataDirectory, "postgres-local", "database.local.json");
    JsonNode? settings = File.Exists(settingsFile) ? JsonNode.Parse(File.ReadAllText(settingsFile)) : null;
    string provider = Environment.GetEnvironmentVariable("BangBang__Storage__Provider") ?? settings?["BangBang"]?["Storage"]?["Provider"]?.GetValue<string>() ?? "Sqlite";
    var contentRepository = new BangBang.Infrastructure.FileCatalog(Path.Combine(project, "content", "catalog.json"));
    var grantTables = new BangBang.Infrastructure.SourceTables(Path.Combine(project, "content", "templates"));
    var visuals = new BangBang.Infrastructure.PresentationCatalog(Path.Combine(project, "client", "www", "html5"), Path.Combine(project, "content", "skin-effects.json"));
    string? pgConnection = Environment.GetEnvironmentVariable("ConnectionStrings__BangBangDatabase") ?? settings?["ConnectionStrings"]?["BangBangDatabase"]?.GetValue<string>();
    using var pgSource = provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase)
        ? Npgsql.NpgsqlDataSource.Create(pgConnection ?? throw new InvalidOperationException("Missing PostgreSQL connection."))
        : null;
    BangBang.Infrastructure.TransactionalPlayerProfiles profiles;
    if (pgSource is not null)
    {
        BangBang.Infrastructure.PostgresDatabase.Initialize(pgSource);
        profiles = new BangBang.Infrastructure.PostgresPlayerProfiles(pgSource, contentRepository, grantTables);
    }
    else if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        string database = Path.Combine(dataDirectory, "bangbang-csharp.sqlite3");
        if (!File.Exists(database)) throw new FileNotFoundException("C# account database not found.");
        var sqlite = new BangBang.Infrastructure.SqlitePlayerProfiles(database, contentRepository, grantTables);
        sqlite.Initialize();
        profiles = sqlite;
    }
    else throw new InvalidOperationException("Unsupported storage provider.");

    var canonical = visuals.ReadySkins
        .GroupBy(s => (s.Tank, s.External))
        .OrderBy(g => g.Key.Tank).ThenBy(g => g.Key.External)
        .Select(g => g.OrderBy(s => s.Item).First())
        .ToArray();

    var current = profiles.Get(username);
    int added = 0;
    string opId = "grant-all-skins-" + Guid.NewGuid().ToString("N")[..12];
    var result = profiles.Execute(
        username,
        new BangBang.Contracts.ProfileCommand(current.State.Revision, opId, 0, ""),
        opId,
        state =>
        {
            var bag = state.Bag(6);
            var existing = bag.Where(i => i.Count > 0 && i.LifeTime == 0).Select(i => i.TemplateId).ToHashSet();
            var occupied = bag.Select(i => (int)i.SlotNo).ToHashSet();
            int nextSlot = 0;
            uint now = checked((uint)DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            foreach (var (itemId, _, _) in canonical)
            {
                if (existing.Contains(itemId)) continue;
                while (occupied.Contains(nextSlot)) nextSlot++;
                string rawUuid = $"skin-{itemId}-{Guid.NewGuid():N}";
                bag.Add(new BagItem
                {
                    Uuid = rawUuid[..Math.Min(32, rawUuid.Length)],
                    TemplateId = itemId,
                    LifeTime = 0,
                    ExtFlag = 1,
                    Count = 1,
                    CreateTime = now,
                    SlotNo = checked((short)nextSlot)
                });
                occupied.Add(nextSlot++);
                existing.Add(itemId);
                added++;
            }
            return [];
        });
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        provider,
        username = result.Profile.Username,
        added,
        bag6Total = result.Profile.State.Bag(6).Count,
        revision = result.Profile.State.Revision
    }));
    return 0;
}

if (args.Length >= 2 && args[0] is "balance-list" or "balance-set" or "balance-reset")
{
    string project = Path.GetFullPath(args[1]);
    if (!File.Exists(Path.Combine(project, "BangBang.sln"))) throw new ArgumentException("Not the existing C# project.");
    string dataDirectory = Path.GetFullPath(Environment.GetEnvironmentVariable("BangBang__DataRoot") ?? Path.Combine(project, "data"));
    string settingsFile = Path.Combine(dataDirectory, "postgres-local", "database.local.json");
    JsonNode? settings = File.Exists(settingsFile) ? JsonNode.Parse(File.ReadAllText(settingsFile)) : null;
    string provider = Environment.GetEnvironmentVariable("BangBang__Storage__Provider") ?? settings?["BangBang"]?["Storage"]?["Provider"]?.GetValue<string>() ?? "Sqlite";
    string? pgConnection = Environment.GetEnvironmentVariable("ConnectionStrings__BangBangDatabase") ?? settings?["ConnectionStrings"]?["BangBangDatabase"]?.GetValue<string>();
    using var pgSource = provider.Equals("Postgres", StringComparison.OrdinalIgnoreCase)
        ? Npgsql.NpgsqlDataSource.Create(pgConnection ?? throw new InvalidOperationException("Missing PostgreSQL connection."))
        : null;
    IBalanceOverrideStore store;
    if (pgSource is not null)
    {
        BangBang.Infrastructure.PostgresDatabase.Initialize(pgSource);
        store = new BangBang.Infrastructure.PostgresBalanceOverrideStore(pgSource);
    }
    else
    {
        string database = Path.Combine(dataDirectory, "bangbang-csharp.sqlite3");
        var sqlite = new BangBang.Infrastructure.SqliteBalanceOverrideStore(database);
        sqlite.Initialize();
        store = sqlite;
    }

    if (args[0] == "balance-list")
    {
        Console.WriteLine(JsonSerializer.Serialize(new { provider, overrides = store.ListAll() }, new JsonSerializerOptions { WriteIndented = true }));
        return 0;
    }
    if (args[0] == "balance-set" && args.Length == 5)
    {
        var patch = JsonSerializer.Deserialize<Dictionary<string, string>>(args[4])
            ?? throw new ArgumentException("Patch phải là JSON object dạng {\"iHp\":\"5000\"}.");
        var saved = store.Upsert(args[2], args[3], patch, "cli-admin");
        Console.WriteLine(JsonSerializer.Serialize(new { provider, saved }));
        return 0;
    }
    if (args[0] == "balance-reset" && args.Length == 4)
    {
        bool deleted = store.Delete(args[2], args[3]);
        Console.WriteLine(JsonSerializer.Serialize(new { provider, deleted }));
        return 0;
    }
    throw new ArgumentException("Usage: balance-list <project> | balance-set <project> <table> <rowKey> <patchJson> | balance-reset <project> <table> <rowKey>");
}

if (args.Length == 3 && args[0] == "client")
{
    ClientImport.Run(args[1], args[2]);
    return 0;
}

if (args.Length != 2) { Console.Error.WriteLine("Usage: BangBang.Migration <Python-source-directory> <CSharp-project-directory>"); return 2; }
string source = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]);
if (!File.Exists(Path.Combine(output, "BangBang.sln")))
    throw new ArgumentException("Output must be the existing BangBang C# project directory.");
if (source.Equals(output, StringComparison.OrdinalIgnoreCase) || output.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
    throw new ArgumentException("Output must be a separate project.");
string finalContent = Path.Combine(output, "content");
string stagingRoot = Path.Combine(output, ".run");
if (Directory.Exists(stagingRoot) && (File.GetAttributes(stagingRoot) & FileAttributes.ReparsePoint) != 0)
    throw new IOException("Linked import staging directory refused.");
string content = Path.Combine(output, ".run", "content-staging-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(content);
string www = Path.Combine(source, "www");
var vietnamese = new VietnameseText(www, Path.Combine(output, "tools", "BangBang.Migration", "vietnamese-reviewed.json"));
using var db = new SqliteConnection(new SqliteConnectionStringBuilder
{
    DataSource = Path.Combine(source, "data", "bangbang.sqlite3"),
    Mode = SqliteOpenMode.ReadOnly,
    Pooling = false
}.ToString());
db.Open(); using var transaction = db.BeginTransaction(deferred: true);
var tables = new Dictionary<string, List<Dictionary<string, string>>>(StringComparer.Ordinal);
using (var cmd = db.CreateCommand())
{
    cmd.Transaction = transaction; cmd.CommandText = "SELECT filename,sql_table FROM template_sources ORDER BY filename";
    using var r = cmd.ExecuteReader(); var sources = new List<(string File, string Table)>(); while (r.Read()) sources.Add((r.GetString(0), r.GetString(1)));
    r.Close();
    foreach (var (filename, table) in sources)
    {
        using var read = db.CreateCommand(); read.Transaction = transaction;
        read.CommandText = "SELECT * FROM \"" + table.Replace("\"", "\"\"", StringComparison.Ordinal) + "\" ORDER BY _ordinal";
        using var rows = read.ExecuteReader(); var records = new List<Dictionary<string, string>>();
        while (rows.Read())
        {
            var record = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < rows.FieldCount; i++) if (!rows.IsDBNull(i)) record[rows.GetName(i)] = Convert.ToString(rows.GetValue(i), CultureInfo.InvariantCulture)!;
            records.Add(record);
        }
        tables.Add(filename, records);
    }
}
// Export ONLY static client tables. No users, sessions, credentials, mail or admin keys.
string templates = Path.Combine(content, "templates"); Directory.CreateDirectory(templates);
foreach (var (name, rows) in tables)
{
    if (Path.GetFileName(name) != name || !name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Unexpected static template filename.");
    foreach (var row in rows)
        foreach (var field in row.Keys.ToArray())
            row[field] = vietnamese.Translate(row[field], name, field,
                row.GetValueOrDefault("_ordinal") ?? "unknown");
    File.WriteAllText(Path.Combine(templates, Path.ChangeExtension(name, "json")), JsonSerializer.Serialize(rows, CatalogJson.Options));
}
using var names = JsonDocument.Parse(File.ReadAllText(Path.Combine(www, "html5", "tank_catalog.json")));
using var icons = JsonDocument.Parse(File.ReadAllText(Path.Combine(www, "html5", "m3_asset_catalog.json")));
Dictionary<string, string> Row(string table, string key, int value, int? level = null)
{
    var rows = tables[table].Where(r => r.GetValueOrDefault(key) == value.ToString(CultureInfo.InvariantCulture) &&
        (level is null || r.GetValueOrDefault("nLevel") == level.Value.ToString(CultureInfo.InvariantCulture))).ToList();
    return rows.Count == 1 ? rows[0] : throw new InvalidDataException($"Missing/ambiguous {table} {value} level {level}.");
}
decimal Number(Dictionary<string, string> r, string key) => decimal.Parse(r[key], CultureInfo.InvariantCulture);
var copied = new Dictionary<string, string>(StringComparer.Ordinal);
string? CopyAsset(string? url)
{
    if (string.IsNullOrWhiteSpace(url)) return null;
    string relative = url.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
    string origin = Path.GetFullPath(Path.Combine(www, relative));
    if (!origin.StartsWith(www + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Asset path escape.");
    if (!File.Exists(origin)) return null;
    // New content is independently copied. Never symlink back to the old game.
    string target = Path.Combine(content, "public", relative); Directory.CreateDirectory(Path.GetDirectoryName(target)!);
    File.Copy(origin, target, true); copied[url] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(target))).ToLowerInvariant();
    return "/content/" + url.TrimStart('/');
}
var tanks = new List<TankDefinition>();
foreach (var item in names.RootElement.EnumerateObject())
{
    int id = int.Parse(item.Name, CultureInfo.InvariantCulture);
    var basis = Row("TankBaseTemplate_table.xml", "nTankId", id); var stats = Row("TankUpTemplate_table.xml", "nTankId", id, 6);
    string? icon = null;
    if (icons.RootElement.GetProperty("tanks").TryGetProperty(item.Name, out var art) && art.TryGetProperty("icon", out var image) && image.ValueKind == JsonValueKind.Object)
        icon = CopyAsset(image.GetProperty("url").GetString());
    var skills = new List<SkillReference>();
    foreach (string field in new[] { "nSkill1", "nSkill2", "nSkill3", "nSkill4", "nSkill5" })
        if (basis.TryGetValue(field, out var skillText) && int.TryParse(skillText, out int sid) && sid > 0)
        {
            var row = tables["SkillTemplate_table.xml"].LastOrDefault(r => r.GetValueOrDefault("nId") == sid.ToString(CultureInfo.InvariantCulture));
            skills.Add(new(sid, row?.GetValueOrDefault("szName") ?? "Chưa có tên", row?.GetValueOrDefault("szDesc") ?? "",
                int.TryParse(row?.GetValueOrDefault("iCoolTime"), out int cd) ? cd : null, "pending-runtime-port"));
        }
    tanks.Add(new(id, vietnamese.Translate(item.Value.GetProperty("name").GetString()!, "tank_catalog.json", "name", item.Name), 6, new(Number(stats, "iHp"), Number(stats, "iAttack"), Number(stats, "iArmor"),
        Number(stats, "iCentesis"), Number(stats, "iSpeed"), Number(stats, "nFireRange"), (int)Number(stats, "iFireInterv")), icon, id is 10000077 or 10000064, skills));
}
// Preserve the original map definitions and their dependencies for the next port.
// Lab does not silently substitute their collision/map-object semantics.
using var mapDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(www, "html5", "m89_pk_catalog.json")));
var localizedMap = JsonNode.Parse(mapDoc.RootElement.GetRawText())!;
void LocalizeNode(JsonNode node, string trail)
{
    if (node is JsonObject obj)
        foreach (var pair in obj.ToArray())
        {
            if (pair.Value is JsonValue v && v.TryGetValue<string>(out var text))
                obj[pair.Key] = vietnamese.Translate(text, "m89_pk_catalog.json", pair.Key, trail);
            else if (pair.Value is not null) LocalizeNode(pair.Value, trail + "/" + pair.Key);
        }
    else if (node is JsonArray array)
        for (int i = 0; i < array.Count; i++)
        {
            if (array[i] is JsonValue value && value.TryGetValue<string>(out var text))
                array[i] = vietnamese.Translate(text, "m89_pk_catalog.json", "array", trail + "/" + i);
            else if (array[i] is not null) LocalizeNode(array[i]!, trail + "/" + i);
        }
}
LocalizeNode(localizedMap, "maps");
File.WriteAllText(Path.Combine(content, "source-maps.json"), localizedMap.ToJsonString(CatalogJson.Options));
void Collect(JsonElement value)
{
    if (value.ValueKind == JsonValueKind.Object)
    {
        foreach (var prop in value.EnumerateObject())
        {
            if (prop.Name == "url" && prop.Value.ValueKind == JsonValueKind.String)
            {
                string url = prop.Value.GetString()!;
                if (url.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || url.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)) _ = CopyAsset(url);
            }
            else Collect(prop.Value);
        }
    }
    else if (value.ValueKind == JsonValueKind.Array) foreach (var child in value.EnumerateArray()) Collect(child);
}
Collect(mapDoc.RootElement);
string commit = "unknown";
string gitHead = Path.Combine(source, ".git", "refs", "heads", "main"); if (File.Exists(gitHead)) commit = File.ReadAllText(gitHead).Trim();
var catalog = new ContentCatalog(1, "BangBang_Offline static templates; current Python V1 balance is provisional", commit, DateTimeOffset.UtcNow,
    tanks.OrderBy(t => t.Name, StringComparer.Ordinal).ToArray(),
    ["Native Sixcube wire compatibility","Tank active skills/passives/skins","Native map collision/objectives/turrets",
     "Inventory/shop/guild/mail/PvE","Bots with combat AI","Existing account/progress migration"]);
File.WriteAllText(Path.Combine(content, "catalog.json"), JsonSerializer.Serialize(catalog, CatalogJson.Options));
File.WriteAllText(Path.Combine(content, "localization-todo.json"), JsonSerializer.Serialize(new
{
    locale = "vi-VN",
    translatedFields = vietnamese.Translated,
    pendingFields = vietnamese.Pending,
    policy = "Exact existing Vietnamese translations first, reviewed overrides second. Missing translations are explicit pending references, never fabricated or Chinese fallbacks.",
    originalTextLocation = "Untouched original Python source database; not copied into the new C# source.",
    pending = vietnamese.PendingReferences
}, CatalogJson.Options));
File.WriteAllText(Path.Combine(content, "import-manifest.json"), JsonSerializer.Serialize(new
{
    schema = 1,
    sourceCommit = commit,
    tables = tables.ToDictionary(t => t.Key, t => t.Value.Count),
    tankCount = tanks.Count,
    assets = copied,
    excluded = new[] { "users", "sessions", "passwords", "admin_buff.key", "Python runtime" },
    runtimeDependencyOnPython = false,
    sourceOpenedReadOnly = true
}, CatalogJson.Options));
transaction.Commit();
// Install only after every table, image and translation manifest was produced.
// Keep one uniquely named previous import as a recoverable derived-data backup.
string? previousContent = null;
if (Directory.Exists(finalContent))
{
    if ((File.GetAttributes(finalContent) & FileAttributes.ReparsePoint) != 0 ||
        !File.Exists(Path.Combine(finalContent, "import-manifest.json")))
        throw new IOException("Refusing to replace unrecognized or linked content directory.");
    previousContent = Path.GetFullPath(Path.Combine(output, ".run", "content-backup-" + Guid.NewGuid().ToString("N")));
    if (!previousContent.StartsWith(output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        throw new IOException("Unexpected import backup path.");
    Directory.Move(finalContent, previousContent);
}
try { Directory.Move(content, finalContent); }
catch
{
    if (previousContent is not null && !Directory.Exists(finalContent)) Directory.Move(previousContent, finalContent);
    throw;
}
Console.WriteLine($"Imported {tables.Count} static tables, {tanks.Count} level-6 tanks, {copied.Count} images. Vietnamese: {vietnamese.Translated} translated fields, {vietnamese.Pending} pending references. No accounts/secrets copied.");
return 0;
