namespace MyWealthV2.Application.AdvisoryFees.Runs;

/// <summary>Advisory-fee-accrual R28: the run item; a list item carries the same.</summary>
public sealed record AdvisoryFeeRunDto(
    Guid Id,
    DateOnly ThroughDate,
    string Trigger,
    AdvisoryFeeRunPersonDto? RanBy,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    int AccountsProcessed,
    int AccountsFailed,
    int DaysAccrued,
    int DaysIncomplete,
    IReadOnlyList<AdvisoryFeeRunTotalDto> Totals);

public sealed record AdvisoryFeeRunPersonDto(Guid Id, string Name);

/// <summary>R28: the rows a run stored in one currency, summed on read.</summary>
public sealed record AdvisoryFeeRunTotalDto(string Currency, int DaysAccrued, decimal Amount);

public sealed record CreatedAdvisoryFeeRunDto(Guid Id);
