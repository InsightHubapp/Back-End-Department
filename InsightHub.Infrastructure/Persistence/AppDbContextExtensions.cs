using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace InsightHub.Infrastructure.Persistence;

public static class AppDbContextExtensions
{
    /// <summary>Reads the user and makes other callers of this method wait until the current transaction ends.</summary>
    public static Task<ApplicationUser?> LockUserAsync(this AppDbContext db, string userId) =>
        db.Users
            .FromSql($"SELECT * FROM AspNetUsers WITH (UPDLOCK, ROWLOCK) WHERE Id = {userId}")
            .FirstOrDefaultAsync();

    /// <summary>
    /// Saves new rows. If some already exist in the database, only those are skipped. The context must have no
    /// other unsaved changes.
    /// </summary>
    public static async Task AddSkippingDuplicatesAsync<T>(this AppDbContext db, IReadOnlyCollection<T> rows)
        where T : class
    {
        db.AddRange(rows);
        try
        {
            await db.SaveChangesAsync();
            return;
        }
        catch (DbUpdateException ex) when (IsDuplicate(ex))
        {
            db.ChangeTracker.Clear();
        }

        foreach (var row in rows)
        {
            db.Add(row);
            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                db.ChangeTracker.Clear();
            }
        }
    }

    private static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };
}
