using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace DroneAid.Barcelona.Api.Tests;

/// <summary>A logger that remembers what was written, for tests about what is (and is not) logged.</summary>
public sealed class ListLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Entries.Add((logLevel, formatter(state, exception), exception));
}

/// <summary>Makes the next save fail the way PostgreSQL does when two requests insert the same unique value.</summary>
public sealed class UniqueViolationInterceptor : SaveChangesInterceptor
{
    public bool Armed { get; set; }

    public static DbUpdateException CreateException() =>
        new(
            "An error occurred while saving the entity changes.",
            new PostgresException(
                messageText: "duplicate key value violates unique constraint",
                severity: "ERROR",
                invariantSeverity: "ERROR",
                sqlState: PostgresErrorCodes.UniqueViolation,
                constraintName: "IX_drones_NormalizedCode"));

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default) =>
        Armed ? throw CreateException() : base.SavingChangesAsync(eventData, result, cancellationToken);
}
