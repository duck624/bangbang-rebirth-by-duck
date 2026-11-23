using System.Data.Common;
using BangBang.Application;
using BangBang.Domain;
using Npgsql;

namespace BangBang.Infrastructure;

public sealed class PostgresPlayerProfiles(NpgsqlDataSource source, IContentRepository catalog, ISourceTables tables)
    : TransactionalPlayerProfiles(catalog, tables)
{
    protected override DbConnection Open() => source.OpenConnection();
    protected override DbTransaction BeginWrite(DbConnection c) => c.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
    protected override void LockOwner(DbConnection c, DbTransaction tx, string username)
    {
        // Lock an existing account anchor BEFORE reading revision, state or receipts.
        // A missing game_profiles row cannot itself be locked during first login.
        using var command = c.CreateCommand(); command.Transaction = tx;
        command.CommandText = "SELECT 1 FROM profiles WHERE username=@u FOR UPDATE";
        var parameter = command.CreateParameter(); parameter.ParameterName = "u"; parameter.Value = username; command.Parameters.Add(parameter);
        if (command.ExecuteScalar() is null) throw new KeyNotFoundException("Không tìm thấy tài khoản C#.");
    }
    protected override void LockNames(DbConnection c, DbTransaction tx)
    {
        // Only names/first-profile creation share this lock. Unrelated players' purchases stay independent.
        // All paths lock owner first; name checks use plain reads, so no cross-owner lock ordering cycle.
        using var command = c.CreateCommand(); command.Transaction = tx;
        command.CommandText = "SELECT pg_advisory_xact_lock(7143391002)"; command.ExecuteNonQuery();
    }
}
