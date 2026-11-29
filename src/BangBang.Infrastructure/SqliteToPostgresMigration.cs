using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace BangBang.Infrastructure;

public sealed record MigrationTable(string Name, int Rows, string Sha256);
public sealed record DatabaseMigrationReport(string DatasetSha256, string SnapshotSha256, long IdentityHighWater,
    IReadOnlyList<MigrationTable> Tables, bool AlreadyApplied);

/// <summary>Offline cutover: online-consistent SQLite backup, raw data copy into an EMPTY PostgreSQL target,
/// exact per-table verification inside the same transaction, then a durable idempotency marker.</summary>
public static class SqliteToPostgresMigration
{
    private static readonly (string Name, string Columns, string Order)[] Tables = [
        ("users","username,password_hash,created_utc,session_version","username"),
        ("profiles","username,selected_tank,completed_matches","username"),
        ("player_ids","id,username","id"),
        ("game_profiles","username,state_json","username"),
        ("game_receipts","username,operation_id,fingerprint,notifications,created_utc","username,operation_id"),
        ("game_grants","username,grant_id,cash,golden,gift,created_utc","username,grant_id")];
    private sealed record Snapshot(Dictionary<string,List<object[]>> Rows, long HighWater, DatabaseMigrationReport Report);
    public static void Backup(string sourceFile, string backupFile)
    {
        if (!File.Exists(sourceFile)) throw new FileNotFoundException("Không tìm thấy SQLite nguồn.");
        if (Path.GetFullPath(sourceFile).Equals(Path.GetFullPath(backupFile),StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Bản sao lưu phải là file khác.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(backupFile))!);
        using (File.Open(backupFile,FileMode.CreateNew,FileAccess.Write,FileShare.None)) { }
        using var source = OpenSnapshot(sourceFile);
        using var target = new SqliteConnection(new SqliteConnectionStringBuilder {DataSource=backupFile,Mode=SqliteOpenMode.ReadWrite,Pooling=false}.ToString());
        target.Open(); source.BackupDatabase(target);
        using var check = target.CreateCommand(); check.CommandText="PRAGMA integrity_check";
        if ((string?)check.ExecuteScalar()!="ok") throw new InvalidDataException("Bản sao SQLite không qua kiểm tra toàn vẹn.");
    }
    private static SqliteConnection OpenSnapshot(string file)
    {
        var c = new SqliteConnection(new SqliteConnectionStringBuilder {DataSource=Path.GetFullPath(file),Mode=SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
        c.Open(); return c;
    }
    private static List<object[]> ReadRows(DbConnection c, DbTransaction? tx, (string Name,string Columns,string Order) table)
    {
        using var command=c.CreateCommand(); command.Transaction=tx;
        command.CommandText=$"SELECT {table.Columns} FROM {table.Name} ORDER BY {table.Order}";
        using var reader=command.ExecuteReader(); var rows=new List<object[]>();
        while(reader.Read()) { var row=new object[reader.FieldCount]; reader.GetValues(row); rows.Add(row); }
        return rows;
    }
    private static string Digest(IEnumerable<object[]> rows)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach(var row in rows) foreach(var value in row)
        {
            if(value is DBNull) throw new InvalidDataException("Không hỗ trợ NULL trong schema game hiện tại.");
            string text=Convert.ToString(value,CultureInfo.InvariantCulture)!;
            byte[] bytes=Encoding.UTF8.GetBytes(text); hash.AppendData(BitConverter.GetBytes(bytes.Length)); hash.AppendData(bytes);
        }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
    private static Snapshot ReadSnapshot(string file)
    {
        using var c=OpenSnapshot(file); using var tx=c.BeginTransaction(deferred:true);
        using var command=c.CreateCommand(); command.Transaction=tx; command.CommandText="PRAGMA user_version";
        if(Convert.ToInt64(command.ExecuteScalar(),CultureInfo.InvariantCulture)!=2) throw new InvalidDataException("Chỉ chuyển SQLite schema2; không tự sửa nguồn.");
        command.CommandText="PRAGMA integrity_check"; if((string?)command.ExecuteScalar()!="ok") throw new InvalidDataException("SQLite nguồn hỏng.");
        command.CommandText="PRAGMA foreign_key_check"; using(var r=command.ExecuteReader()) if(r.Read()) throw new InvalidDataException("SQLite có liên kết tài khoản không hợp lệ.");
        command.CommandText="SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
        var actual=new List<string>(); using(var r=command.ExecuteReader()) while(r.Read())actual.Add(r.GetString(0));
        if(!actual.SequenceEqual(Tables.Select(t=>t.Name).Order(StringComparer.Ordinal))) throw new InvalidDataException("Schema có bảng thiếu/thêm; cần cập nhật migration trước để không bỏ sót dữ liệu.");
        foreach(var table in Tables)
        {
            command.CommandText=$"PRAGMA table_info({table.Name})";var columns=new List<string>();
            using(var r=command.ExecuteReader())while(r.Read())columns.Add(r.GetString(1));
            if(!columns.SequenceEqual(table.Columns.Split(',')))throw new InvalidDataException("Schema có cột thay đổi tại "+table.Name+"; không tự bỏ dữ liệu.");
        }
        var rows=Tables.ToDictionary(t=>t.Name,t=>ReadRows(c,tx,t));
        command.CommandText="SELECT COALESCE(MAX(seq),0) FROM sqlite_sequence WHERE name='player_ids'";
        long high=Math.Max(Convert.ToInt64(command.ExecuteScalar(),CultureInfo.InvariantCulture),rows["player_ids"].Select(r=>Convert.ToInt64(r[0],CultureInfo.InvariantCulture)).DefaultIfEmpty(0).Max());
        var manifests=Tables.Select(t=>new MigrationTable(t.Name,rows[t.Name].Count,Digest(rows[t.Name]))).ToArray();
        string digest=Digest(manifests.Select(t=>new object[]{t.Name,t.Rows,t.Sha256}).Append(["identity",high]));
        // No username/password/wallet dump in reports: only counts and content hashes.
        using var bytes=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
        string snapshotHash=Convert.ToHexStringLower(SHA256.HashData(bytes));
        tx.Commit(); return new(rows,high,new(digest,snapshotHash,high,manifests,false));
    }
    public static DatabaseMigrationReport Import(string snapshotFile,NpgsqlDataSource target)
    {
        var snapshot=ReadSnapshot(snapshotFile); PostgresDatabase.Initialize(target);
        using var c=target.OpenConnection(); using var tx=c.BeginTransaction();
        using var command=new NpgsqlCommand("SELECT pg_advisory_xact_lock(7143391001)",c,tx);command.ExecuteNonQuery();
        command.CommandText="LOCK TABLE users,profiles,player_ids,game_profiles,game_receipts,game_grants,bb_migrations IN ACCESS EXCLUSIVE MODE";command.ExecuteNonQuery();
        command.CommandText="SELECT manifest_json FROM bb_migrations WHERE source_sha256=@s";command.Parameters.AddWithValue("s",snapshot.Report.DatasetSha256);
        if(command.ExecuteScalar() is string previous)
        { tx.Commit(); return JsonSerializer.Deserialize<DatabaseMigrationReport>(previous)! with { AlreadyApplied=true }; }
        command.Parameters.Clear();
        foreach(var table in Tables)
        { command.CommandText=$"SELECT COUNT(*) FROM {table.Name}";if(Convert.ToInt64(command.ExecuteScalar(),CultureInfo.InvariantCulture)!=0) throw new InvalidOperationException("PostgreSQL đích đã có dữ liệu: không ghi đè hoặc trộn tài khoản."); }
        command.CommandText="SELECT COUNT(*) FROM bb_migrations";
        if((long)command.ExecuteScalar()! !=0)throw new InvalidOperationException("Đích đã nhận migration khác.");
        foreach(var table in Tables)
        {
            string[] columns=table.Columns.Split(','); command.CommandText=$"INSERT INTO {table.Name}({table.Columns}) VALUES({string.Join(',',columns.Select((_,i)=>"@p"+i))})";
            foreach(var row in snapshot.Rows[table.Name])
            {
                command.Parameters.Clear();for(int i=0;i<row.Length;i++)command.Parameters.AddWithValue("p"+i,row[i]);command.ExecuteNonQuery();
            }
        }
        command.Parameters.Clear();
        foreach(var table in Tables)
        {
            var imported=ReadRows(c,tx,table);var expected=snapshot.Report.Tables.Single(t=>t.Name==table.Name);
            if(imported.Count!=expected.Rows||Digest(imported)!=expected.Sha256)throw new InvalidDataException("Đối chiếu dữ liệu thất bại; transaction đã hủy.");
        }
        command.CommandText="SELECT setval(pg_get_serial_sequence('player_ids','id'),@high,@used)";
        command.Parameters.AddWithValue("high",Math.Max(1,snapshot.HighWater));command.Parameters.AddWithValue("used",snapshot.HighWater>0);command.ExecuteNonQuery();
        command.Parameters.Clear();command.CommandText="INSERT INTO bb_migrations(source_sha256,manifest_json) VALUES(@s,@m)";
        command.Parameters.AddWithValue("s",snapshot.Report.DatasetSha256);command.Parameters.AddWithValue("m",JsonSerializer.Serialize(snapshot.Report));command.ExecuteNonQuery();
        tx.Commit();return snapshot.Report;
    }
    public static DatabaseMigrationReport Cutover(string sourceFile,string backupFolder,string settingsFile,NpgsqlDataSource target,string connectionString,Action backupPostgres)
    {
        if(File.Exists(settingsFile))throw new InvalidOperationException("Đã có cấu hình DB; không tự ghi đè lần chuyển trước.");
        Directory.CreateDirectory(backupFolder);
        using var fence=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=sourceFile,Mode=SqliteOpenMode.ReadWrite,Pooling=false,DefaultTimeout=5}.ToString());
        fence.Open();using var tx=fence.BeginTransaction(deferred:false);
        // Hold SQLite's writer fence until the configuration is atomically published.
        // It is rolled back without changing source data; the old server must be stopped too.
        string snapshot=Path.Combine(backupFolder,"bangbang-csharp.sqlite3");Backup(sourceFile,snapshot);
        var report=Import(snapshot,target);Verify(snapshot,target);Verify(sourceFile,target);
        backupPostgres(); // Verified dump before changing the default provider.
        File.WriteAllText(Path.Combine(backupFolder,"verify-report.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
        string pending=settingsFile+"."+Guid.NewGuid().ToString("N")+".tmp";
        var settings=new {BangBang=new {Storage=new {Provider="Postgres"}},ConnectionStrings=new {BangBangDatabase=connectionString}};
        File.WriteAllText(pending,JsonSerializer.Serialize(settings,new JsonSerializerOptions{WriteIndented=true}));
        File.Move(pending,settingsFile,false);tx.Rollback();return report;
    }
    public static DatabaseMigrationReport Verify(string snapshotFile,NpgsqlDataSource target)
    {
        var snapshot=ReadSnapshot(snapshotFile);using var c=target.OpenConnection();using var tx=c.BeginTransaction(System.Data.IsolationLevel.RepeatableRead);
        foreach(var table in Tables)
        {
            var rows=ReadRows(c,tx,table);var expected=snapshot.Report.Tables.Single(t=>t.Name==table.Name);
            if(rows.Count!=expected.Rows||Digest(rows)!=expected.Sha256)throw new InvalidDataException("Dữ liệu đích khác bản sao lưu tại bảng "+table.Name+".");
        }
        tx.Commit();return snapshot.Report;
    }
}
