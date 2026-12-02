using Microsoft.EntityFrameworkCore;
using Npgsql;
using ReqMapper.Infrastructure.Persistence.Configurations;

namespace ReqMapper.Infrastructure.Persistence.Repositories;

/// <summary>
/// Recognises the database refusing a plan version because another version of the same project already has its
/// number (PostgreSQL unique violation on the number index). Shared by every repository that saves plan versions.
/// </summary>
internal static class PlanVersionNumberConflict
{
    public static bool IsCausedBy(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: PlanVersionConfiguration.UniqueNumberIndex,
        };
}
