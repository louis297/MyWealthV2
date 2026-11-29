using System.Globalization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Ledger;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// Period-close R14, R15, R20: the close date of a Tenant bounds the <c>bookedAt</c> of a hand entry on an External
/// account and the reverse of a Transaction by hand. A handler reads the date after every leg account is locked, with a
/// shared lock on the Tenant row held to the end of its database transaction.
/// </summary>
public static class ClosedPeriodGuard
{
    /// <summary>R15: the close date of <paramref name="tenantId"/>, under the shared lock on its row.</summary>
    public static Task<DateOnly?> ReadAsync(IApplicationDbContext db, int tenantId, CancellationToken cancellationToken) =>
        db.ReadClosedThroughAsync(tenantId, cancellationToken);

    /// <summary>R14: reads the date under the lock, then refuses a <paramref name="bookedAt"/> in the closed period.</summary>
    public static async Task EnsureOpenAsync(
        IApplicationDbContext db,
        int tenantId,
        DateTimeOffset bookedAt,
        CancellationToken cancellationToken) =>
        EnsureOpen(await ReadAsync(db, tenantId, cancellationToken), bookedAt);

    /// <summary>R14, R34: a <paramref name="bookedAt"/> in the closed period → 400 <c>errors.BookedAt</c>.</summary>
    public static void EnsureOpen(DateOnly? closedThrough, DateTimeOffset bookedAt)
    {
        if (closedThrough is { } day && ClosedPeriod.Contains(day, bookedAt))
        {
            throw new ValidationException([new ValidationFailure("BookedAt",
                $"The period is closed through {Date(day)} (UTC). bookedAt must be {Instant(ClosedPeriod.OpensAt(day))} or later.")]);
        }
    }

    /// <summary>R20, R34: the reverse by hand of a Transaction booked in the closed period → 400 under the empty key.</summary>
    public static void EnsureNotClosed(DateOnly? closedThrough, DateTimeOffset originalBookedAt)
    {
        if (closedThrough is { } day && ClosedPeriod.Contains(day, originalBookedAt))
        {
            throw new ValidationException([new ValidationFailure(string.Empty,
                $"This transaction was booked in a period that is closed through {Date(day)} (UTC) and cannot be reversed. Enter the correction as a new transaction.")]);
        }
    }

    private static string Date(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Instant(DateTimeOffset instant) =>
        instant.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
