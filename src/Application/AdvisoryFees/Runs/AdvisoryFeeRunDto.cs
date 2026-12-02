namespace MyWealthV2.Application.AdvisoryFees.Runs;

/// <summary>Advisory-fee-accrual R28 and advisory-fee-collection R30: the run item, with its billing date and the
/// charges and collections it wrote; a list item carries the same.</summary>
public sealed record AdvisoryFeeRunDto(
    Guid Id,
    DateOnly ThroughDate,
    DateOnly BillingDate,
    string Trigger,
    AdvisoryFeeRunPersonDto? RanBy,
    Guid? AccountId,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    int AccountsProcessed,
    int AccountsFailed,
    int DaysAccrued,
    int DaysIncomplete,
    int ChargesCreated,
    int CollectionsPosted,
    IReadOnlyList<AdvisoryFeeRunTotalDto> Totals);

public sealed record AdvisoryFeeRunPersonDto(Guid Id, string Name);

/// <summary>R28: the rows a run stored in one currency, and the charges it wrote and the fees it collected in it
/// (advisory-fee-collection R30), summed on read.</summary>
public sealed record AdvisoryFeeRunTotalDto(string Currency, int DaysAccrued, decimal Amount, decimal ChargedAmount, decimal CollectedAmount);

public sealed record CreatedAdvisoryFeeRunDto(Guid Id);
