using HuyetMach175.SharedKernel.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HuyetMach175.SharedKernel.Common;

public static class PostgresExceptionHelper
{
    public const string UniqueViolationSqlState = "23505";
    public const string CheckViolationSqlState = "23514";
    public const int DefaultUniqueRetryCount = 3;

    public static bool IsUniqueViolation(DbUpdateException exception, string? constraintName = null) =>
        MatchesSqlState(exception, UniqueViolationSqlState, constraintName);

    public static bool IsCheckViolation(DbUpdateException exception, string? constraintName = null) =>
        MatchesSqlState(exception, CheckViolationSqlState, constraintName);

    public static async Task<T> ExecuteWithUniqueRetryAsync<T>(
        DbContext context,
        Func<Task<T>> action,
        string conflictMessage,
        string? constraintName = null,
        int maxAttempts = DefaultUniqueRetryCount)
    {
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                return await action();
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex, constraintName))
            {
                context.ChangeTracker.Clear();
                if (attempt == maxAttempts)
                {
                    throw new HttpException(StatusCodes.Status409Conflict, conflictMessage);
                }
            }
        }

        throw new HttpException(StatusCodes.Status409Conflict, conflictMessage);
    }

    private static bool MatchesSqlState(DbUpdateException exception, string sqlState, string? constraintName)
    {
        for (Exception? current = exception; current != null; current = current.InnerException)
        {
            if (current is PostgresException pgEx && pgEx.SqlState == sqlState)
            {
                if (string.IsNullOrEmpty(constraintName))
                {
                    return true;
                }

                return string.Equals(pgEx.ConstraintName, constraintName, StringComparison.OrdinalIgnoreCase);
            }
        }

        return false;
    }
}
