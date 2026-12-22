using MyWealthV2.Application.NetWorth;

namespace MyWealthV2.Application.FactFinds;

/// <summary>Fact-finds R23, R24: the staff item. For a Customer with no fact find the version, the four parts and the last
/// three fields before <see cref="Kept"/> are <c>null</c>. Advice-records R41: <see cref="Kept"/> is <c>true</c> when given
/// advice rests on the working version and the next write starts a new one.</summary>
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
    string? RowVersion,
    bool Kept,
    IReadOnlyList<FactFindVersionLineDto> Versions);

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
    DateTimeOffset? UpdatedAt,
    bool Kept,
    IReadOnlyList<FactFindVersionLineDto> Versions);

/// <summary>Advice-records R41: one version by its number, the staff item without the net worth, which is on the advice that
/// rests on the version, and without the row version.</summary>
public sealed record FactFindVersionDto(
    int Version,
    FactFindSituationDto? Situation,
    FactFindTextDto? Needs,
    FactFindTextDto? Experience,
    FactFindGoalsDto? Goals,
    IReadOnlyList<string> Missing,
    IReadOnlyList<FactFindTotalDto> Totals,
    FactFindUpdatedByDto? UpdatedBy,
    DateTimeOffset UpdatedAt,
    bool Kept,
    IReadOnlyList<FactFindVersionLineDto> Versions);

/// <summary>Advice-records R41: one version of the Customer's own fact find, without who wrote it.</summary>
public sealed record MyFactFindVersionDto(
    int Version,
    FactFindSituationDto? Situation,
    FactFindTextDto? Needs,
    FactFindTextDto? Experience,
    FactFindGoalsDto? Goals,
    IReadOnlyList<string> Missing,
    IReadOnlyList<FactFindTotalDto> Totals,
    DateTimeOffset UpdatedAt,
    bool Kept,
    IReadOnlyList<FactFindVersionLineDto> Versions);

/// <summary>Advice-records R41: a version of a fact find and when advice first rested on it, <c>null</c> while none
/// does.</summary>
public sealed record FactFindVersionLineDto(int Number, DateTimeOffset? KeptAt);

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
