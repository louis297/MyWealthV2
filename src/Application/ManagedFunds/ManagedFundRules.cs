using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>What every write on a managed fund shares (docs/features/managed-funds.md R1, R4 to R7).</summary>
internal static class ManagedFundRules
{
    public const string NameTakenMessage = "A fund with this name already exists.";

    /// <summary>The tracked fund <paramref name="id"/> of the caller's Tenant, else 404 (R1).</summary>
    public static async Task<ManagedFund> FindOwnAsync(
        IApplicationDbContext db, ICurrentUser currentUser, Guid id, CancellationToken cancellationToken)
    {
        var tenantId = TenantIdOf(currentUser);
        return await db.ManagedFunds.SingleOrDefaultAsync(row => row.TenantId == tenantId && row.PublicId == id, cancellationToken)
               ?? throw new NotFoundException("Managed fund", id);
    }

    /// <summary>The fund as it is under its lock, inside a database transaction: an account is opened or reopened on an Open
    /// fund, and a fund is closed with no Open account, one after the other (R7, R12, R14).</summary>
    public static async Task<ManagedFund> LockAsync(IApplicationDbContext db, int fundId, CancellationToken cancellationToken)
    {
        await db.LockManagedFundAsync(fundId, cancellationToken);
        return await db.ManagedFunds.AsNoTracking().SingleAsync(row => row.Id == fundId, cancellationToken);
    }

    public static int TenantIdOf(ICurrentUser currentUser) =>
        currentUser.TenantId ?? throw new NotFoundException("Tenant", "current");

    /// <summary>409 <c>stale_row_version</c> when <paramref name="rowVersion"/> is not the stored one.</summary>
    public static void EnsureCurrent(ManagedFund fund, string? rowVersion)
    {
        if (!string.Equals(Convert.ToBase64String(fund.RowVersion ?? []), rowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }
    }

    /// <summary>R4: one name per Tenant, Open or Closed. The database collation compares without regard to case.</summary>
    public static async Task EnsureNameIsFreeAsync(
        IApplicationDbContext db, int tenantId, string name, int? exceptId, CancellationToken cancellationToken)
    {
        var trimmed = name.Trim();
        if (await db.ManagedFunds.AsNoTracking().AnyAsync(
                row => row.TenantId == tenantId && row.Name == trimmed && row.Id != (exceptId ?? 0), cancellationToken))
        {
            throw Error(nameof(ManagedFund.Name), NameTakenMessage);
        }
    }

    /// <summary>Runs a write of the Domain type and turns its two refusals into the 400s of §8.2.</summary>
    public static T Apply<T>(Func<T> write)
    {
        try
        {
            return write();
        }
        catch (ManagedFundStatusException exception)
        {
            throw Error(string.Empty, exception.Message);
        }
        catch (ManagedFundStartDateException exception)
        {
            throw Error(nameof(ManagedFund.StartDate), exception.Message);
        }
    }

    public static void Apply(Action write) => Apply(() =>
    {
        write();
        return true;
    });

    public static ValidationException Error(string field, string message) => new([new ValidationFailure(field, message)]);
}
