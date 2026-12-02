using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.AdvisoryFees;

/// <summary>Advisory-fee-accrual R13–R17, R19: accrue one Custodial account through a date. The one place an accrual is
/// stored.</summary>
public interface IAccountAdvisoryFee
{
    /// <summary>Accrues <paramref name="account"/> through <paramref name="throughDate"/> for <paramref name="run"/>, a
    /// stored run, in one database transaction under the Account lock. Returns what it did instead of throwing.</summary>
    Task<AccruedDays> AccrueThroughAsync(Account account, DateOnly throughDate, AdvisoryFeeRun run, CancellationToken cancellationToken);

    /// <summary>Advisory-fee-at-closure R2–R5: the fee step of an account closure for <paramref name="locked"/>, an
    /// Account its caller has locked, inside the caller's database transaction, for <paramref name="run"/>, a stored run:
    /// accrue through <paramref name="throughDate"/>, bill every row not billed yet whatever its month, and collect every
    /// unpaid charge from the whole cash. Throws on a failure, so the request fails with it.</summary>
    Task<ClosureFee> ChargeAtClosureAsync(Account locked, DateOnly throughDate, AdvisoryFeeRun run, CancellationToken cancellationToken);
}

/// <summary>Advisory-fee-at-closure R6, R7: what the fee step of a closure did: the rows it stored (and of those the
/// incomplete ones), the charges it wrote, the <c>Fee</c> Transactions it posted, the amount they collected, and the
/// unpaid advisory fee of the Account after it.</summary>
public sealed record ClosureFee(int Accrued, int Incomplete, int ChargesCreated, int CollectionsPosted, decimal Collected, decimal Unpaid)
{
    /// <summary>R6: the step stored a row, wrote a charge or posted a Transaction.</summary>
    public bool Wrote => Accrued > 0 || ChargesCreated > 0 || CollectionsPosted > 0;
}

/// <summary>What accruing one account did (R21): whether it had a day to accrue, the rows stored, how many of them are
/// incomplete, and the error it stopped at, with the day, when it failed (R20). Advisory-fee-collection R23: the
/// charges the bill step wrote and the <c>Fee</c> Transactions the collect step posted.</summary>
public sealed record AccruedDays(
    bool HadDays,
    int Accrued,
    int Incomplete,
    DateOnly? FailedDay = null,
    Exception? Failure = null,
    int ChargesCreated = 0,
    int CollectionsPosted = 0)
{
    public static readonly AccruedDays None = new(false, 0, 0);
}
