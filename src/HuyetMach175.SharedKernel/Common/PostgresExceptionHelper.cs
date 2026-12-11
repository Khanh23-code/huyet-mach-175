using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HuyetMach175.SharedKernel.Common;

public static class PostgresExceptionHelper
{
    public const string UniqueViolationSqlState = "23505";
    public const string CheckViolationSqlState = "23514";

    public static bool IsUniqueViolation(DbUpdateException exception, string? constraintName = null) =>
        MatchesSqlState(exception, UniqueViolationSqlState, constraintName);

    public static bool IsCheckViolation(DbUpdateException exception, string? constraintName = null) =>
        MatchesSqlState(exception, CheckViolationSqlState, constraintName);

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
