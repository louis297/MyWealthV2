using MyWealthV2.Application.NetWorth;

namespace MyWealthV2.Application.FactFinds;

/// <summary>Fact-finds R23, R24: the staff item. For a Customer with no fact find the version, the four parts and the last
/// three fields are <c>null</c>.</summary>
public sealed record FactFindDto(
    int? Version,
    FactFindSituationDto? Situation,
    FactFindTextDto? Needs,
    FactFindTextDto? Experience,
    FactFindGoalsDto? Goals,
    IReadOnlyList<string> Missing,
    IReadOnlyList<FactFindTotalDto> Totals,
    FactFindNetWorthDto NetWorth,
    FactFindUpdatedByDto? UpdatedBy,
    DateTimeOffset? UpdatedAt,
    string? RowVersion);

/// <summary>Fact-finds R27: the Customer's own item, the staff item without who wrote it and without the row version.</summary>
public sealed record MyFactFindDto(
    int? Version,
    FactFindSituationDto? Situation,
    FactFindTextDto? Needs,
    FactFindTextDto? Experience,
    FactFindGoalsDto? Goals,
    IReadOnlyList<string> Missing,
    IReadOnlyList<FactFindTotalDto> Totals,
    FactFindNetWorthDto NetWorth,
    DateTimeOffset? UpdatedAt);

/// <summary>Fact-finds §4.3: the financial situation.</summary>
public sealed record FactFindSituationDto(
    DateOnly StatedOn, IReadOnlyList<FactFindLineDto> Lines, FactFindAmountDto? SavingsPerYear, string? Note);

/// <summary>Fact-finds R9.</summary>
public sealed record FactFindLineDto(string Kind, string Name, decimal Amount, string Currency);

/// <summary>Fact-finds R14, R15: the needs or the investment experience.</summary>
public sealed record FactFindTextDto(DateOnly StatedOn, string Text);

/// <summary>Fact-finds §4.5.</summary>
public sealed record FactFindGoalsDto(DateOnly StatedOn, IReadOnlyList<FactFindGoalDto> Items);

/// <summary>Fact-finds R16, R17.</summary>
public sealed record FactFindGoalDto(Guid Id, string Name, FactFindAmountDto? Amount, DateOnly? TargetDate, string Importance);

public sealed record FactFindAmountDto(decimal Amount, string Currency);

/// <summary>Fact-finds R21: the sums of the lines of one currency.</summary>
public sealed record FactFindTotalDto(string Currency, decimal Income, decimal Spending, decimal Assets, decimal Debts);

/// <summary>Fact-finds R23: the person who last wrote.</summary>
public sealed record FactFindUpdatedByDto(Guid Id, string Name);

/// <summary>Fact-finds R22: four fields of the Customer's net worth read at that moment. Not stored.</summary>
public sealed record FactFindNetWorthDto(
    DateTimeOffset AsOf,
    IReadOnlyList<NetWorthCurrencyDto> Currencies,
    FoldedTotalDto Folded,
    IReadOnlyList<NetWorthCustodyModeBreakdownDto> ByCustodyMode)
{
    internal static FactFindNetWorthDto From(NetWorthDto netWorth) =>
        new(netWorth.AsOf, netWorth.Currencies, netWorth.Folded, netWorth.Breakdowns.ByCustodyMode);
}
