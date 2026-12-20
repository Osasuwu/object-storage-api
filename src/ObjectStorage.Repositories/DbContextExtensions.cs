using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ObjectStorage.Repositories;

internal static class DbContextExtensions
{
    /// <summary>Saves changes; a PostgreSQL unique violation becomes <see cref="DuplicateKeyException"/>.</summary>
    public static async Task SaveChangesTranslatingDuplicatesAsync(this DbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new DuplicateKeyException("A unique constraint was violated.", ex);
        }
    }
}
