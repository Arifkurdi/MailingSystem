using MailingSystem.Core.Entities;
using MailingSystem.Core.Enums;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace MailingSystem.Infrastructure.Persistence;

public static class SqliteWriteConflict
{
    internal static bool IsContention(Exception error) =>
        error switch
        {
            DbUpdateConcurrencyException => false,
            DbUpdateException { InnerException: SqliteException sqlite } => IsBusyOrLocked(sqlite),
            SqliteException sqlite => IsBusyOrLocked(sqlite),
            _ => false,
        };

    private static bool IsBusyOrLocked(SqliteException error) => error.SqliteErrorCode is 5 or 6; // SQLITE_BUSY and SQLITE_LOCKED

    internal static bool IsDuplicateWorkflowStart(DbUpdateException error) =>
        IsUniqueInsert<WorkflowInstance>(error);

    internal static bool IsCompetingDelegationInsert(DbUpdateException error) =>
        IsUniqueInsert<WorkflowTaskDelegation>(error);

    public static bool IsCompetingDraftInsert(DbUpdateException error) =>
        IsUniqueInsert<WorkflowVersion>(error)
        && error.Entries[0].Entity is WorkflowVersion { Status: WorkflowVersionStatus.Draft };

    private static bool IsUniqueInsert<TEntity>(DbUpdateException error) =>
        error.InnerException is SqliteException { SqliteExtendedErrorCode: 2067 }
        && error.Entries is [{ State: EntityState.Added, Entity: TEntity }];
}
