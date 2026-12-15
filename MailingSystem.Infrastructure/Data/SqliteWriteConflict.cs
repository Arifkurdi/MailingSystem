using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Data;

internal static class SqliteWriteConflict
{
    public static bool IsContention(Exception error) => error switch
    {
        DbUpdateConcurrencyException => false,
        DbUpdateException { InnerException: SqliteException sqlite } => IsBusyOrLocked(sqlite),
        SqliteException sqlite => IsBusyOrLocked(sqlite),
        _ => false,
    };

    private static bool IsBusyOrLocked(SqliteException error) =>
        error.SqliteErrorCode is 5 or 6; // SQLITE_BUSY and SQLITE_LOCKED
}
