using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The execution of the Fund Update that a TenantAdmin released for a managed fund and a quarter end (docs/features/fund-update.md R40,
/// R41). A later release replaces it and a withdrawal ends it; it is never deleted, and its execution never changes. A fund and a
/// quarter end have at most one that is <see cref="IsCurrent"/>.
/// </summary>
public class FundUpdateRelease : BaseEntity
{
    public const int WithdrawnReasonMaxLength = 500;

    public static readonly string ReasonMessage = $"Reason must be 1 to {WithdrawnReasonMaxLength} characters.";

    private FundUpdateRelease()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public DateOnly QuarterEnd { get; private set; }

    public int ReportExecutionId { get; private set; }

    public int ReleasedByUserId { get; private set; }

    /// <summary>The name as it was then.</summary>
    public string ReleasedByName { get; private set; } = string.Empty;

    public DateTimeOffset ReleasedAt { get; private set; }

    public DateTimeOffset? ReplacedAt { get; private set; }

    /// <summary>R41: with the three below, set by a withdrawal.</summary>
    public string? WithdrawnReason { get; private set; }

    public int? WithdrawnByUserId { get; private set; }

    public string? WithdrawnByName { get; private set; }

    public DateTimeOffset? WithdrawnAt { get; private set; }

    public bool IsCurrent => ReplacedAt is null && WithdrawnAt is null;

    /// <summary>R40: <paramref name="reportExecutionId"/> is the fund update of the quarter from now.</summary>
    public static FundUpdateRelease Of(
        ManagedFund fund, DateOnly quarterEnd, int reportExecutionId, int releasedByUserId, string releasedByName, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(fund);
        if (!FundUpdateQuarter.IsQuarterEnd(quarterEnd))
        {
            throw new DomainException("A fund update is released for a quarter end.");
        }

        return new FundUpdateRelease
        {
            PublicId = Guid.NewGuid(),
            TenantId = fund.TenantId,
            ManagedFundId = fund.Id,
            QuarterEnd = quarterEnd,
            ReportExecutionId = reportExecutionId,
            ReleasedByUserId = releasedByUserId,
            ReleasedByName = releasedByName,
            ReleasedAt = now
        };
    }

    /// <summary>R40: another execution is released for the quarter. This one is kept.</summary>
    public void Replace(DateTimeOffset now)
    {
        EnsureCurrent();
        ReplacedAt = now;
    }

    /// <summary>R41: the quarter has no released update from now. This one is kept, with the reason.</summary>
    public void Withdraw(string? reason, int withdrawnByUserId, string withdrawnByName, DateTimeOffset now)
    {
        EnsureCurrent();
        if (!IsReason(reason))
        {
            throw new DomainException(ReasonMessage);
        }

        (WithdrawnReason, WithdrawnByUserId, WithdrawnByName, WithdrawnAt) = (reason!.Trim(), withdrawnByUserId, withdrawnByName, now);
    }

    public static bool IsReason(string? reason) => reason?.Trim().Length is >= 1 and <= WithdrawnReasonMaxLength;

    private void EnsureCurrent()
    {
        if (!IsCurrent)
        {
            throw new DomainException("Only the current release of a quarter can end.");
        }
    }
}
