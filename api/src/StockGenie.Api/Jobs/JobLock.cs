using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using StockGenie.Api.Data;

namespace StockGenie.Api.Jobs;

/// <summary>Lets only one of the daily job, <c>seed</c> and <c>import</c> write prices at a time.</summary>
public static class JobLock
{
    private const long Key = 7_325_001;

    /// <summary>The lock belongs to the returned transaction and is released with it.</summary>
    public static async Task<IDbContextTransaction> BeginAsync(Db db, CancellationToken cancel)
    {
        // Waiting for the other run may take longer than an ordinary query is allowed to.
        db.Database.SetCommandTimeout(TimeSpan.FromMinutes(5));
        var transaction = await db.Database.BeginTransactionAsync(cancel);
        await db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({Key})", cancel);
        return transaction;
    }
}
