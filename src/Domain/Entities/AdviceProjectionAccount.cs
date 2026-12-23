using MyWealthV2.Domain.GoalProjections;

namespace MyWealthV2.Domain.Entities;

/// <summary>Goal-projections R13: an account that a projection of an advice record counts. It names the record too, so that the
/// database holds that a record counts an account once (R27).</summary>
public class AdviceProjectionAccount
{
    private AdviceProjectionAccount()
    {
    }

    public int ProjectionId { get; private set; }

    public int AccountId { get; private set; }

    public int TenantId { get; private set; }

    public int AdviceRecordId { get; private set; }

    /// <summary>R31: the value that was counted. It and the next are null before the give.</summary>
    public decimal? Value { get; private set; }

    /// <summary>Whether the valuation left nothing out.</summary>
    public bool? Complete { get; private set; }

    /// <summary>The record, so that its id reaches the row when the two are stored together.</summary>
    public AdviceRecord AdviceRecord { get; private set; } = null!;

    internal void Keep(ProjectedAccount counted) => (Value, Complete) = (counted.Value, counted.Complete);

    internal static AdviceProjectionAccount Create(AdviceRecord record, int accountId) =>
        new() { TenantId = record.TenantId, AdviceRecord = record, AccountId = accountId };
}
