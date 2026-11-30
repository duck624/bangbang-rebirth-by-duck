using System.Security.Cryptography;
using System.Text.Json;
using BangBang.Application;
using BangBang.Contracts;
using BangBang.Domain;
using BangBang.Infrastructure;
using Microsoft.Data.Sqlite;
using Npgsql;

static class PostgresChecks
{
    private static NpgsqlDataSource TestSource(string key)
    {
        string connection=Environment.GetEnvironmentVariable(key)??throw new InvalidOperationException("Missing test connection");
        var cs=new NpgsqlConnectionStringBuilder(connection);
        if(!cs.Database!.StartsWith("bb_test_",StringComparison.Ordinal))throw new InvalidOperationException("Only disposable bb_test_ databases allowed.");
        return NpgsqlDataSource.Create(connection);
    }
    public static async Task Run(string root,Action<bool,string> check)
    {
        using var source=TestSource("BANGBANG_POSTGRES_CONNECTION");
        await PlayerChecks.Run(root,check,source); // Same native economy/garage/helper/shop rules as SQLite.
        var tables=new SourceTables(Path.Combine(root,"content","templates"));var catalog=new FileCatalog(Path.Combine(root,"content","catalog.json"));
        var accounts=new PostgresAccounts(source);var store=new PostgresPlayerProfiles(source,catalog,tables);var passwords=new PasswordService();
        await accounts.CreateAsync(new("concurrent",passwords.Hash("Local-PG-test-891")),default);
        var firstLoads=await Task.WhenAll(Enumerable.Range(0,12).Select(_=>Task.Run(()=>store.Get("concurrent"))));
        check(firstLoads.Select(r=>r.State.Bag(5).Single().Uuid).Distinct().Count()==1,"PG parallel first login grants one starter and retains one item identity");
        check(firstLoads.All(r=>r.State.Bag(3).Single().Count==10),"PG parallel initialization cannot duplicate starter chips");
        store.GrantTestCurrency("concurrent","fund",1000,0,0);
        long revision=store.Get("concurrent").State.Revision;int executions=0;
        var same=new ProfileCommand(revision,"same",1,"");
        var results=await Task.WhenAll(Enumerable.Range(0,12).Select(_=>Task.Run(()=>store.Execute("concurrent",same,"fp",state=>{Interlocked.Increment(ref executions);state.Currency[0]-=10;return [];}))));
        check(executions==1&&results.Count(r=>!r.Replayed)==1&&store.Get("concurrent").State.Currency[0]==990,"PG concurrent identical operation commits debit once and returns replay to others");
        bool different=false;try{store.Execute("concurrent",same,"different",_=>[]);}catch(ArgumentException){different=true;}
        check(different,"PG same operation ID cannot be reused for a different payload");
        revision=store.Get("concurrent").State.Revision;int committed=0,stale=0;
        await Task.WhenAll(Enumerable.Range(0,8).Select(i=>Task.Run(()=>{
            try{store.Execute("concurrent",new(revision,"race-"+i,1,""),"fp",state=>{state.Currency[0]-=5;return [];});Interlocked.Increment(ref committed);}
            catch(StaleProfileException){Interlocked.Increment(ref stale);}
        })));
        check(committed==1&&stale==7&&store.Get("concurrent").State.Currency[0]==985,"PG competing stale revisions never overwrite newer wallet state");
        var before=store.Get("concurrent");bool rolled=false;
        try{store.Execute("concurrent",new(before.State.Revision,"rollback",1,""),"fp",state=>{state.Currency[0]=0;state.Bag(3).Clear();throw new ArgumentException("fixture");});}catch(ArgumentException){rolled=true;}
        var after=store.Get("concurrent");check(rolled&&JsonSerializer.Serialize(before)==JsonSerializer.Serialize(after)&&store.Receipt("concurrent","rollback") is null,"PG failed mutation rolls back wallet/items/revision and leaves no receipt");
        foreach(string user in new[]{"rename_a","rename_b"}){await accounts.CreateAsync(new(user,passwords.Hash("Local-PG-test-891")),default);store.Get(user);}
        var renameResults=await Task.WhenAll(new[]{"rename_a","rename_b"}.Select(user=>Task.Run(()=>{
            var state=store.Get(user);try{store.Execute(user,new(state.State.Revision,"rename",1,""),"fp",p=>{p.Name="Tên trùng thử nghiệm";p.Currency[0]-=1;return [];});return true;}catch(ArgumentException){return false;}
        })));
        check(renameResults.Count(r=>r)==1,"PG simultaneous cross-account rename enforces normalized display-name uniqueness");
        check(new[]{"rename_a","rename_b"}.Select(user=>store.Get(user).State.Currency[0]).Order().SequenceEqual(new[]{-1,0}),"PG rejected rename rolls back consumed funds");
        await using(var held=await source.OpenConnectionAsync())await using(var tx=await held.BeginTransactionAsync())
        {
            await using var command=new NpgsqlCommand("SELECT 1 FROM profiles WHERE username='concurrent' FOR UPDATE",held,tx);await command.ExecuteNonQueryAsync();
            var independent=Task.Run(()=>store.Get("rename_a"));
            check(await Task.WhenAny(independent,Task.Delay(3000))==independent,"PG one locked player does not lock unrelated account reads/mutations");
            await independent;await tx.RollbackAsync();
        }
        var registered=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>accounts.CreateAsync(new("duplicate",passwords.Hash("Local-PG-test-891")),default)));
        check(registered.Count(r=>r)==1,"PG parallel duplicate registration creates one complete account");
        var accountService=new AccountService(accounts,passwords,catalog);
        check(await accountService.LoginAsync("duplicate","Local-PG-test-891",default),"PG PBKDF2 account login works without changed hashing");
        async Task<string> TryPgChange(string next){try{_=await accountService.ChangePasswordAsync("duplicate","Local-PG-test-891",next,next,default);return "ok";}catch(PasswordChangeException ex){return ex.Code;}}
        var pgPwRace=await Task.WhenAll(Task.Run(()=>TryPgChange("PgRacePass-Alpha1!")),Task.Run(()=>TryPgChange("PgRacePass-Beta22!")));
        check(pgPwRace.Count(r=>r=="ok")==1&&pgPwRace.Count(r=>r=="invalid_current_password")==1&&await accountService.GetSessionVersionAsync("duplicate",default)==2,"PG atomic ChangePasswordAsync allows exactly one concurrent winner and bumps session_version");
        var pgMailRepo=new PostgresMailbox(source);var pgMailbox=new MailboxService(pgMailRepo,accounts,store,tables);
        var pgMailReq=new AdminSendMailRequest("pg-mail-req-1","duplicate",null,"Quà PG","Test PG mail",[new("currency","cash",250)]);
        var pgSend1=await pgMailbox.AdminSendAsync(pgMailReq,default);var pgSend2=await pgMailbox.AdminSendAsync(pgMailReq,default);
        check(!pgSend1.Replayed&&pgSend2.Replayed&&pgSend1.MailId==pgSend2.MailId,"PG mailbox send request_id is idempotent");
        int pgCashBefore=store.Get("duplicate").State.Currency[0];
        var pgClaim1=await pgMailbox.ClaimAsync("duplicate",pgSend1.MailId,default);
        var pgClaim2=await pgMailbox.ClaimAsync("duplicate",pgSend1.MailId,default);
        check(!pgClaim1.AlreadyClaimed&&pgClaim2.AlreadyClaimed&&store.Get("duplicate").State.Currency[0]==pgCashBefore+250,"PG mailbox atomic claim credits once and blocks replay");
        await Migration(root,check,catalog,tables,passwords);
    }
    private static async Task Migration(string root,Action<bool,string> check,IContentRepository catalog,ISourceTables tables,PasswordService passwords)
    {
        using var target=TestSource("BANGBANG_POSTGRES_MIGRATION_CONNECTION");
        string folder=Path.Combine(root,".run","postgres-migration-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
        string db=Path.Combine(folder,"source.sqlite3"),backup=Path.Combine(folder,"snapshot.sqlite3");
        var accounts=new SqliteAccounts(db);accounts.Initialize();var store=new SqlitePlayerProfiles(db,catalog,tables);store.Initialize();
        await accounts.CreateAsync(new("Migrated",passwords.Hash("Migrated-PG-test-892")),default);await accounts.CreateAsync(new("migrated",passwords.Hash("Migrated-PG-test-892")),default);
        var initial=store.GrantTestCurrency("Migrated","preserve-grant",100000,1000000,100000);
        var request=new ProfileCommand(initial.State.Revision,"preserve-receipt",1,"");
        store.Execute("Migrated",request,"original-fingerprint",s=>{s.Currency[0]-=123;s.Name="Tên tiếng Việt 🦆";s.AvatarId=42;s.Tanks[0].Exp=987;s.SettingFlag=543;s.Boards[1].Name="Ngọc thử";s.BotSetup.Mode="pk_totem";return [new NativeNotification(60009,"cHJlc2VydmVk")];});
        store.Get("migrated");
        using(var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=db}.ToString()))
        {c.Open();using var cmd=c.CreateCommand();cmd.CommandText="UPDATE sqlite_sequence SET seq=300 WHERE name='player_ids'";cmd.ExecuteNonQuery();}
        SqliteToPostgresMigration.Backup(db,backup);
        string sourceHash=Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(backup)));
        string cutover=Path.Combine(folder,"cutover");Directory.CreateDirectory(cutover);string settings=Path.Combine(folder,"database.local.json");
        var report=SqliteToPostgresMigration.Cutover(db,cutover,settings,target,Environment.GetEnvironmentVariable("BANGBANG_POSTGRES_MIGRATION_CONNECTION")!,()=>{
            check(!File.Exists(settings),"Cutover does not publish new provider before backup and verification");
            bool fenced=false;using var competing=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=db,DefaultTimeout=1}.ToString());competing.Open();
            try{using var write=competing.BeginTransaction(deferred:false);}catch(SqliteException e)when(e.SqliteErrorCode==5){fenced=true;}
            check(fenced,"Cutover fences SQLite writers until atomic PostgreSQL provider publication");
        });
        check(File.Exists(settings),"Verified cutover atomically publishes PostgreSQL configuration");
        check(!report.AlreadyApplied&&report.Tables.Count==6,"Migration copies all six tables into an empty PostgreSQL database");
        check(SqliteToPostgresMigration.Verify(backup,target).DatasetSha256==report.DatasetSha256,"Migration exact row counts and hashes verify IDs/password hashes/state JSON/receipts/grants");
        check(SqliteToPostgresMigration.Import(backup,target).AlreadyApplied,"Migration rerun is a no-op, not a second grant or account import");
        check(sourceHash==Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(backup))),"Migration reads snapshot without changing SQLite bytes");
        var pgAccounts=new PostgresAccounts(target);var pgStore=new PostgresPlayerProfiles(target,catalog,tables);
        check((await pgAccounts.GetProfileAsync("Migrated",default)).AccountId==(await accounts.GetProfileAsync("Migrated",default)).AccountId,"Migration preserves account IDs referenced by inventory UUIDs");
        check((await pgAccounts.GetProfileAsync("Migrated",default)).AccountId!=(await pgAccounts.GetProfileAsync("migrated",default)).AccountId,"Migration retains case-sensitive username identities");
        check(await new AccountService(pgAccounts,passwords,catalog).LoginAsync("Migrated","Migrated-PG-test-892",default),"Migrated password hash accepts original password without resetting it");
        var before=pgStore.Get("Migrated");
        check(pgStore.Execute("Migrated",request,"original-fingerprint",_=>throw new Exception("must not rerun")).Replayed,"Migrated receipt prevents historical operation from applying again");
        pgStore.GrantTestCurrency("Migrated","preserve-grant",100000,1000000,100000);
        check(JsonSerializer.Serialize(before)==JsonSerializer.Serialize(pgStore.Get("Migrated")),"Migrated currency grant marker prevents another wallet credit");
        await pgAccounts.CreateAsync(new("after_import",passwords.Hash("Local-PG-test-891")),default);
        check((await pgAccounts.GetProfileAsync("after_import",default)).AccountId==301,"PostgreSQL identity advances beyond SQLite historical sequence, not just maximum live ID");
        await accounts.CreateAsync(new("different_snapshot",passwords.Hash("Local-PG-test-891")),default);string changed=Path.Combine(folder,"changed.sqlite3");SqliteToPostgresMigration.Backup(db,changed);
        bool refused=false;try{SqliteToPostgresMigration.Import(changed,target);}catch(InvalidOperationException){refused=true;}
        check(refused,"Migration refuses another source on nonempty destination instead of overwriting current players");
        using(var c=new SqliteConnection(new SqliteConnectionStringBuilder{DataSource=db}.ToString()))
        {c.Open();using var cmd=c.CreateCommand();cmd.CommandText="ALTER TABLE users ADD COLUMN unknown_data text";cmd.ExecuteNonQuery();}
        string unknown=Path.Combine(folder,"unknown.sqlite3");SqliteToPostgresMigration.Backup(db,unknown);bool unsupported=false;
        try{SqliteToPostgresMigration.Import(unknown,target);}catch(InvalidDataException){unsupported=true;}
        check(unsupported,"Migration rejects unknown source columns so new data cannot be silently discarded");
    }
}
