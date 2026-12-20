using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace DroneAid.Barcelona.Api.Infrastructure;

public static class DatabaseErrors
{
    /// <summary>True when PostgreSQL refused a save because a unique index would be violated.</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
