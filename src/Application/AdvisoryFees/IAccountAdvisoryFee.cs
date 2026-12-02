using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.AdvisoryFees;

/// <summary>Advisory-fee-accrual R13–R17, R19: accrue one Custodial account through a date. The one place an accrual is
/// stored.</summary>
public interface IAccountAdvisoryFee
{
    /// <summary>Accrues <paramref name="account"/> through <paramref name="throughDate"/> for <paramref name="run"/>, a
    /// stored run, in one database transaction under the Account lock. Returns what it did instead of throwing.</summary>
    Task<AccruedDays> AccrueThroughAsync(Account account, DateOnly throughDate, AdvisoryFeeRun run, CancellationToken cancellationToken);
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
