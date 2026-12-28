using System.Collections.Concurrent;
using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

/// <summary>
/// Process identity for worker claims and leases. It includes machine, process and a random
/// per-process suffix so two workers on the same host are distinguishable.
/// </summary>
public static class LinkWorkOwner
{
    public static string Current { get; } = BuildOwner();

    private static string BuildOwner()
    {
        var value = $"{Environment.MachineName}:{Environment.ProcessId}:{Guid.NewGuid():N}";
        return value.Length <= 128 ? value : value[..128];
    }
}

/// <summary>
/// SQL Server based coordination primitives for hard quotas and worker jobs.
/// Uses sp_getapplock inside a database transaction (SQL Server) so multiple Management API
/// processes sharing the same database are serialized correctly. For InMemory/SQLite test
/// providers it falls back to a process-local semaphore (not a production substitute).
/// </summary>
public static class LinkSqlCoordination
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> LocalLocks = new(StringComparer.Ordinal);

    public static bool IsSqlServer(TaraDbContext db) =>
        db.Database.IsRelational() &&
        string.Equals(db.Database.ProviderName, "Microsoft.EntityFrameworkCore.SqlServer", StringComparison.Ordinal);

    public static async Task<T> ExecuteWithAppLockAsync<T>(
        TaraDbContext db,
        string resource,
        Func<Task<T>> action,
        CancellationToken cancellationToken,
        int lockTimeoutMs = 15_000)
    {
        if (!IsSqlServer(db))
        {
            var gate = LocalLocks.GetOrAdd(resource, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(cancellationToken);
            try { return await action(); }
            finally { gate.Release(); }
        }

        IDbContextTransaction? ownedTransaction = null;
        if (db.Database.CurrentTransaction is null)
            ownedTransaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await AcquireSqlAppLockAsync(db, resource, lockTimeoutMs, cancellationToken);
            var result = await action();
            if (ownedTransaction is not null) await ownedTransaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            if (ownedTransaction is not null)
            {
                try { await ownedTransaction.RollbackAsync(CancellationToken.None); } catch { /* preserve original exception */ }
            }
            throw;
        }
        finally
        {
            if (ownedTransaction is not null) await ownedTransaction.DisposeAsync();
        }
    }

    public static async Task ExecuteWithAppLockAsync(
        TaraDbContext db,
        string resource,
        Func<Task> action,
        CancellationToken cancellationToken,
        int lockTimeoutMs = 15_000)
    {
        await ExecuteWithAppLockAsync<object?>(db, resource, async () => { await action(); return null; }, cancellationToken, lockTimeoutMs);
    }

    private static async Task AcquireSqlAppLockAsync(TaraDbContext db, string resource, int lockTimeoutMs, CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandText = "DECLARE @result int; EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout; SELECT @result;";
        AddParameter(command, "@resource", resource);
        AddParameter(command, "@timeout", lockTimeoutMs);
        var scalar = await command.ExecuteScalarAsync(cancellationToken);
        var result = scalar is null ? -999 : Convert.ToInt32(scalar);
        if (result < 0)
            throw new LinkConflictException($"Timed out acquiring coordination lock for resource '{resource}'.", "coordination_lock_timeout");
    }

    internal static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}

/// <summary>
/// Atomic row claiming for background workers. ClaimToken is also configured as an EF concurrency
/// token so a stale worker whose lease expired cannot overwrite a row re-claimed by another worker.
/// </summary>
public static class LinkWorkClaim
{
    private static string Owner => LinkWorkOwner.Current;

    public static Task<Guid?> TryClaimWebhookDeliveryAsync(TaraDbContext db, Guid id, DateTime now, DateTime until, CancellationToken ct) =>
        ClaimRowAsync(db, "links", "WebhookDeliveries", id, now, until, ct,
            "[Status] IN ('Pending','Retrying') AND [NextAttemptUtc] IS NOT NULL AND [NextAttemptUtc] <= @now AND ([ClaimedUntilUtc] IS NULL OR [ClaimedUntilUtc] < @now)");

    public static Task<Guid?> TryClaimNotificationAsync(TaraDbContext db, Guid id, DateTime now, DateTime until, CancellationToken ct) =>
        ClaimRowAsync(db, "links", "Notifications", id, now, until, ct,
            "[Status] IN ('Pending','Retrying') AND [NextAttemptUtc] IS NOT NULL AND [NextAttemptUtc] <= @now AND ([ClaimedUntilUtc] IS NULL OR [ClaimedUntilUtc] < @now)");

    public static Task<Guid?> TryClaimScheduledReportAsync(TaraDbContext db, Guid id, DateTime now, DateTime until, CancellationToken ct) =>
        ClaimRowAsync(db, "links", "ScheduledReports", id, now, until, ct,
            "[Enabled] = 1 AND [Paused] = 0 AND [NextRunUtc] IS NOT NULL AND [NextRunUtc] <= @now AND ([ClaimedUntilUtc] IS NULL OR [ClaimedUntilUtc] < @now)");

    public static Task<Guid?> TryClaimOutboxAsync(TaraDbContext db, Guid id, DateTime now, DateTime until, CancellationToken ct) =>
        ClaimRowAsync(db, "integrations", "Outbox", id, now, until, ct,
            "[SentUtc] IS NULL AND [NextAttemptUtc] <= @now AND ([ClaimedUntilUtc] IS NULL OR [ClaimedUntilUtc] < @now)");

    public static Task<Guid?> TryClaimJobAsync(TaraDbContext db, Guid id, DateTime now, DateTime until, CancellationToken ct) =>
        ClaimRowAsync(db, "links", "Jobs", id, now, until, ct,
            "[Status] IN ('Pending','Running') AND ([ClaimedUntilUtc] IS NULL OR [ClaimedUntilUtc] < @now)");

    private static async Task<Guid?> ClaimRowAsync(
        TaraDbContext db, string schema, string table, Guid id, DateTime now, DateTime until, CancellationToken ct, string predicate)
    {
        var token = Guid.NewGuid();
        var owner = Owner;
        if (LinkSqlCoordination.IsSqlServer(db))
        {
            var sql = $"UPDATE [{schema}].[{table}] SET [ClaimedBy] = @owner, [ClaimToken] = @token, [ClaimedUntilUtc] = @until " +
                      $"WHERE [{(table == "Outbox" ? "EventId" : "Id")}] = @id AND {predicate}";
            var affected = await db.Database.ExecuteSqlRawAsync(sql, new object[]
            {
                new Microsoft.Data.SqlClient.SqlParameter("@owner", owner),
                new Microsoft.Data.SqlClient.SqlParameter("@token", token),
                new Microsoft.Data.SqlClient.SqlParameter("@until", until),
                new Microsoft.Data.SqlClient.SqlParameter("@now", now),
                new Microsoft.Data.SqlClient.SqlParameter("@id", id),
            }, ct);
            return affected == 1 ? token : null;
        }

        // Non-relational test providers (InMemory): single-process local claim.
        return await LinkSqlCoordination.ExecuteWithAppLockAsync(db, $"claim:{schema}.{table}:{id:N}", async () =>
        {
            return table switch
            {
                "WebhookDeliveries" => await ClaimInMemoryAsync(await db.LinkWebhookDeliveries.FirstOrDefaultAsync(x => x.Id == id, ct),
                    x => (x.Status is "Pending" or "Retrying") && x.NextAttemptUtc.HasValue && x.NextAttemptUtc <= now && (!x.ClaimedUntilUtc.HasValue || x.ClaimedUntilUtc < now),
                    (x, t) => { x.ClaimedBy = owner; x.ClaimToken = t; x.ClaimedUntilUtc = until; },
                    () => db.SaveChangesAsync(ct), token),
                "Notifications" => await ClaimInMemoryAsync(await db.LinkNotifications.FirstOrDefaultAsync(x => x.Id == id, ct),
                    x => (x.Status is "Pending" or "Retrying") && x.NextAttemptUtc.HasValue && x.NextAttemptUtc <= now && (!x.ClaimedUntilUtc.HasValue || x.ClaimedUntilUtc < now),
                    (x, t) => { x.ClaimedBy = owner; x.ClaimToken = t; x.ClaimedUntilUtc = until; },
                    () => db.SaveChangesAsync(ct), token),
                "ScheduledReports" => await ClaimInMemoryAsync(await db.LinkScheduledReports.FirstOrDefaultAsync(x => x.Id == id, ct),
                    x => x.Enabled && !x.Paused && x.NextRunUtc.HasValue && x.NextRunUtc <= now && (!x.ClaimedUntilUtc.HasValue || x.ClaimedUntilUtc < now),
                    (x, t) => { x.ClaimedBy = owner; x.ClaimToken = t; x.ClaimedUntilUtc = until; },
                    () => db.SaveChangesAsync(ct), token),
                "Outbox" => await ClaimInMemoryAsync(await db.Outbox.FirstOrDefaultAsync(x => x.EventId == id, ct),
                    x => x.SentUtc == null && x.NextAttemptUtc <= now && (!x.ClaimedUntilUtc.HasValue || x.ClaimedUntilUtc < now),
                    (x, t) => { x.ClaimedBy = owner; x.ClaimToken = t; x.ClaimedUntilUtc = until; },
                    () => db.SaveChangesAsync(ct), token),
                "Jobs" => await ClaimInMemoryAsync(await db.LinkJobs.FirstOrDefaultAsync(x => x.Id == id, ct),
                    x => (x.Status is "Pending" or "Running") && (!x.ClaimedUntilUtc.HasValue || x.ClaimedUntilUtc < now),
                    (x, t) => { x.ClaimedBy = owner; x.ClaimToken = t; x.ClaimedUntilUtc = until; },
                    () => db.SaveChangesAsync(ct), token),
                _ => null,
            };
        }, ct);
    }

    private static async Task<Guid?> ClaimInMemoryAsync<T>(T? entity, Func<T, bool> claimable, Action<T, Guid> apply, Func<Task> save, Guid token)
    {
        if (entity is null || !claimable(entity)) return null;
        apply(entity, token);
        try { await save(); return token; }
        catch (DbUpdateConcurrencyException) { return null; }
    }

    public static async Task<bool> RenewClaimAsync(TaraDbContext db, string schema, string table, Guid id, string owner, Guid token, DateTime until, CancellationToken ct)
    {
        var keyColumn = table == "Outbox" ? "EventId" : "Id";
        if (LinkSqlCoordination.IsSqlServer(db))
        {
            var sql = $"UPDATE [{schema}].[{table}] SET [ClaimedUntilUtc] = @until WHERE [{keyColumn}] = @id AND [ClaimToken] = @token AND [ClaimedBy] = @owner";
            var affected = await db.Database.ExecuteSqlRawAsync(sql, new object[]
            {
                new Microsoft.Data.SqlClient.SqlParameter("@until", until),
                new Microsoft.Data.SqlClient.SqlParameter("@id", id),
                new Microsoft.Data.SqlClient.SqlParameter("@token", token),
                new Microsoft.Data.SqlClient.SqlParameter("@owner", owner),
            }, ct);
            return affected == 1;
        }
        var local = table switch
        {
            "ScheduledReports" => await db.LinkScheduledReports.FirstOrDefaultAsync(x => x.Id == id && x.ClaimToken == token && x.ClaimedBy == owner, ct) is { } r ? (Action)(() => r.ClaimedUntilUtc = until) : null,
            "WebhookDeliveries" => await db.LinkWebhookDeliveries.FirstOrDefaultAsync(x => x.Id == id && x.ClaimToken == token && x.ClaimedBy == owner, ct) is { } d ? (Action)(() => d.ClaimedUntilUtc = until) : null,
            "Notifications" => await db.LinkNotifications.FirstOrDefaultAsync(x => x.Id == id && x.ClaimToken == token && x.ClaimedBy == owner, ct) is { } n ? (Action)(() => n.ClaimedUntilUtc = until) : null,
            "Outbox" => await db.Outbox.FirstOrDefaultAsync(x => x.EventId == id && x.ClaimToken == token && x.ClaimedBy == owner, ct) is { } o ? (Action)(() => o.ClaimedUntilUtc = until) : null,
            "Jobs" => await db.LinkJobs.FirstOrDefaultAsync(x => x.Id == id && x.ClaimToken == token && x.ClaimedBy == owner, ct) is { } j ? (Action)(() => j.ClaimedUntilUtc = until) : null,
            _ => null,
        };
        if (local is null) return false;
        local();
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>
    /// Lease renewal for long-running work using an independent SQL connection so a heartbeat does not
    /// use the same DbContext concurrently with the worker's EF operations.
    /// </summary>
    public static async Task<bool> RenewClaimIsolatedAsync(TaraDbContext db, string schema, string table, Guid id, string owner, Guid token, DateTime until, CancellationToken ct)
    {
        if (!LinkSqlCoordination.IsSqlServer(db)) return true; // single-process test fallback; lease covers short test execution
        var keyColumn = table == "Outbox" ? "EventId" : "Id";
        var connectionString = db.Database.GetDbConnection().ConnectionString;
        await using var connection = new Microsoft.Data.SqlClient.SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = $"UPDATE [{schema}].[{table}] SET [ClaimedUntilUtc] = @until WHERE [{keyColumn}] = @id AND [ClaimToken] = @token AND [ClaimedBy] = @owner";
        command.Parameters.AddWithValue("@until", until);
        command.Parameters.AddWithValue("@id", id);
        command.Parameters.AddWithValue("@token", token);
        command.Parameters.AddWithValue("@owner", owner);
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }

    public static async Task ReleaseClaimAsync(TaraDbContext db, string schema, string table, Guid id, string owner, Guid token, CancellationToken ct)
    {
        var keyColumn = table == "Outbox" ? "EventId" : "Id";
        if (LinkSqlCoordination.IsSqlServer(db))
        {
            var sql = $"UPDATE [{schema}].[{table}] SET [ClaimedBy] = NULL, [ClaimToken] = NULL, [ClaimedUntilUtc] = NULL WHERE [{keyColumn}] = @id AND [ClaimToken] = @token AND [ClaimedBy] = @owner";
            await db.Database.ExecuteSqlRawAsync(sql, new object[]
            {
                new Microsoft.Data.SqlClient.SqlParameter("@id", id),
                new Microsoft.Data.SqlClient.SqlParameter("@token", token),
                new Microsoft.Data.SqlClient.SqlParameter("@owner", owner),
            }, ct);
            return;
        }
        // In-memory fallback clears via tracked entities matching token.
        switch (table)
        {
            case "WebhookDeliveries":
                var d = await db.LinkWebhookDeliveries.FirstOrDefaultAsync(x => x.Id == id && x.ClaimToken == token, ct);
                if (d is not null) { d.ClaimedBy = null; d.ClaimToken = null; d.ClaimedUntilUtc = null; }
                break;
            case "Notifications":
                var n = await db.LinkNotifications.FirstOrDefaultAsync(x => x.Id == id && x.ClaimToken == token, ct);
                if (n is not null) { n.ClaimedBy = null; n.ClaimToken = null; n.ClaimedUntilUtc = null; }
                break;
            case "ScheduledReports":
                var r = await db.LinkScheduledReports.FirstOrDefaultAsync(x => x.Id == id && x.ClaimToken == token, ct);
                if (r is not null) { r.ClaimedBy = null; r.ClaimToken = null; r.ClaimedUntilUtc = null; }
                break;
            case "Outbox":
                var o = await db.Outbox.FirstOrDefaultAsync(x => x.EventId == id && x.ClaimToken == token, ct);
                if (o is not null) { o.ClaimedBy = null; o.ClaimToken = null; o.ClaimedUntilUtc = null; }
                break;
            case "Jobs":
                var j = await db.LinkJobs.FirstOrDefaultAsync(x => x.Id == id && x.ClaimToken == token, ct);
                if (j is not null) { j.ClaimedBy = null; j.ClaimToken = null; j.ClaimedUntilUtc = null; }
                break;
        }
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>
/// Lease table coordination for environment/global workers where there is no single queue row.
/// </summary>
public sealed class LinkWorkerLeaseService(TaraDbContext db)
{
    public static readonly TimeSpan DefaultLease = TimeSpan.FromSeconds(60);

    public async Task<Guid?> TryAcquireAsync(string workerName, string resourceKey, TimeSpan lease, CancellationToken cancellationToken, string? ownerOverride = null)
    {
        var owner = ownerOverride ?? LinkWorkOwner.Current;
        var token = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var expires = now.Add(lease);
        return await LinkSqlCoordination.ExecuteWithAppLockAsync<Guid?>(db, $"lease:{workerName}:{resourceKey}", async () =>
        {
            var row = await db.LinkWorkerLeases.FirstOrDefaultAsync(l => l.WorkerName == workerName && l.ResourceKey == resourceKey, cancellationToken);
            if (row is null)
            {
                row = new LinkWorkerLeaseRecord
                {
                    Id = Guid.NewGuid(), WorkerName = workerName, ResourceKey = resourceKey, OwnerId = owner,
                    LeaseToken = token, AcquiredUtc = now, RenewedUtc = now, ExpiresUtc = expires,
                };
                db.LinkWorkerLeases.Add(row);
                try { await db.SaveChangesAsync(cancellationToken); return token; }
                catch (DbUpdateException) { db.Entry(row).State = EntityState.Detached; return null; }
            }
            if (row.ExpiresUtc > now && row.OwnerId != owner) return null;
            row.OwnerId = owner;
            row.LeaseToken = token;
            row.AcquiredUtc = row.OwnerId == owner && row.ExpiresUtc > now ? row.AcquiredUtc : now;
            row.RenewedUtc = now;
            row.ExpiresUtc = expires;
            try { await db.SaveChangesAsync(cancellationToken); return token; }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); return null; }
        }, cancellationToken);
    }

    public async Task<bool> RenewAsync(string workerName, string resourceKey, Guid token, TimeSpan lease, CancellationToken cancellationToken, string? ownerOverride = null)
    {
        var owner = ownerOverride ?? LinkWorkOwner.Current;
        var expires = DateTime.UtcNow.Add(lease);
        return await LinkSqlCoordination.ExecuteWithAppLockAsync<bool>(db, $"lease:{workerName}:{resourceKey}", async () =>
        {
            var row = await db.LinkWorkerLeases.FirstOrDefaultAsync(l => l.WorkerName == workerName && l.ResourceKey == resourceKey && l.LeaseToken == token && l.OwnerId == owner, cancellationToken);
            if (row is null) return false;
            row.RenewedUtc = DateTime.UtcNow;
            row.ExpiresUtc = expires;
            try { await db.SaveChangesAsync(cancellationToken); return true; }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); return false; }
        }, cancellationToken);
    }

    public async Task ReleaseAsync(string workerName, string resourceKey, Guid token, CancellationToken cancellationToken, string? ownerOverride = null)
    {
        var owner = ownerOverride ?? LinkWorkOwner.Current;
        await LinkSqlCoordination.ExecuteWithAppLockAsync(db, $"lease:{workerName}:{resourceKey}", async () =>
        {
            var row = await db.LinkWorkerLeases.FirstOrDefaultAsync(l => l.WorkerName == workerName && l.ResourceKey == resourceKey && l.LeaseToken == token && l.OwnerId == owner, cancellationToken);
            if (row is null) return;
            row.ExpiresUtc = DateTime.UtcNow;
            row.RenewedUtc = DateTime.UtcNow;
            row.OwnerId = "expired";
            try { await db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); }
        }, cancellationToken);
    }
}
