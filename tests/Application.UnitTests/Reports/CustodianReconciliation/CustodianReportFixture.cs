using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.CustodianReconciliations;
using MyWealthV2.Application.Reports.CustodianReconciliation;

namespace MyWealthV2.Application.UnitTests.Reports.CustodianReconciliation;

/// <summary>
/// The run of custodian-reconciliation-report §1.1 (in-kind-transfers §8.1): the USD safekeeping account of the demo
/// firm, run by Avery Admin on 24 November 2026 at 02:00 UTC, with a break, a timing line and an agreed line.
/// </summary>
internal static class CustodianReportFixture
{
    public static readonly Guid AccountId = Guid.Parse("1b2c3d4e-0000-4000-8000-00000000000a");
    public static readonly Guid RunId = Guid.Parse("5f6a7b8c-0000-4000-8000-00000000000b");

    public static readonly DateTimeOffset RanAt = new(2026, 11, 24, 2, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset PositionsAt = new(2026, 11, 24, 1, 59, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset GeneratedAt = new(2026, 11, 24, 2, 5, 0, TimeSpan.Zero);

    public const string TenantName = "Demo Advisory";

    public static CustodianReconciliationBinding Newest { get; } =
        new(AccountId, null, null, $$"""{"safekeepingAccountId":"{{AccountId}}"}""");

    public static CustodianReconciliationBinding Named { get; } =
        new(AccountId, null, RunId, $$"""{"safekeepingAccountId":"{{AccountId}}","reconciliationId":"{{RunId}}"}""");

    public static CustodianReconciliationAccountDto Account { get; } =
        new(AccountId, "USD", "Simulator Custody", "Demo Advisory Nominees", "SIM-DEMO-CUSTODY-USD", true);

    public static CustodianReconciliationLineDto Line(
        string symbol, string? name, decimal custodian, decimal platform, string @class,
        decimal notProcessed = 0m, decimal unsettledTrades = 0m, decimal suspense = 0m, decimal unbookedFills = 0m, decimal unexplained = 0m) =>
        new(name is null ? null : new CustodianReconciliationInstrumentDto(Guid.NewGuid(), symbol, name), symbol, custodian, platform,
            custodian - platform, notProcessed, unsettledTrades, suspense, unbookedFills, unexplained, @class);

    public static CustodianReconciliationDto Example { get; } = new()
    {
        Id = RunId,
        SafekeepingAccount = Account,
        FundSafekeepingAccount = null,
        ManagedFundId = null,
        ManagedFundName = null,
        Trigger = "Manual",
        RanAt = RanAt,
        RanBy = new PersonRefDto(Guid.NewGuid(), "Avery Admin"),
        Status = "Breaks",
        PositionsAt = PositionsAt,
        BreakCount = 1,
        TimingCount = 1,
        AgreedCount = 1,
        TransfersInFlight = 0,
        FillsNotDelivered = 1,
        Feed = new CustodianReconciliationFeedDto(PositionsAt, null, null),
        Lines =
        [
            Line("ACME.SIM", "Acme Simulated", 100m, 100m, "Agreed"),
            Line("BETA.SIM", "Beta Simulated", 50m, 60m, "Timing", unsettledTrades: -10m),
            Line("VTI", "Vanguard Total Stock Market ETF", 0m, 1200m, "Break", unexplained: -1200m)
        ]
    };

    /// <summary>The run of a new account whose custodian positions were never read (in-kind-transfers R54).</summary>
    public static CustodianReconciliationDto NoPositions { get; } = new()
    {
        Id = RunId,
        SafekeepingAccount = Account,
        FundSafekeepingAccount = null,
        ManagedFundId = null,
        ManagedFundName = null,
        Trigger = "Scheduled",
        RanAt = RanAt,
        RanBy = null,
        Status = "NoPositions",
        PositionsAt = null,
        BreakCount = 0,
        TimingCount = 0,
        AgreedCount = 0,
        TransfersInFlight = 0,
        FillsNotDelivered = 0,
        Feed = new CustodianReconciliationFeedDto(null, null, null),
        Lines = []
    };

    /// <summary>A copy of <paramref name="run"/> with the fields given.</summary>
    public static CustodianReconciliationDto With(
        CustodianReconciliationDto run,
        CustodianReconciliationAccountDto? account = null,
        string? trigger = null,
        PersonRefDto? ranBy = null,
        string? status = null,
        int? breakCount = null,
        CustodianReconciliationFeedDto? feed = null,
        IReadOnlyList<CustodianReconciliationLineDto>? lines = null) => new()
    {
        Id = run.Id,
        SafekeepingAccount = account ?? run.SafekeepingAccount,
        FundSafekeepingAccount = null,
        ManagedFundId = null,
        ManagedFundName = null,
        Trigger = trigger ?? run.Trigger,
        RanAt = run.RanAt,
        RanBy = trigger == "Scheduled" ? null : ranBy ?? run.RanBy,
        Status = status ?? run.Status,
        PositionsAt = run.PositionsAt,
        BreakCount = breakCount ?? run.BreakCount,
        TimingCount = run.TimingCount,
        AgreedCount = run.AgreedCount,
        TransfersInFlight = run.TransfersInFlight,
        FillsNotDelivered = run.FillsNotDelivered,
        Feed = feed ?? run.Feed,
        Lines = lines ?? run.Lines
    };

    public static CustodianReconciliationContent Build(
        CustodianReconciliationDto? run = null, CustodianReconciliationBinding? snapshot = null, DateTimeOffset? generatedAt = null) =>
        CustodianReconciliationReport.Build(run ?? Example, TenantName, snapshot ?? Newest, generatedAt ?? GeneratedAt);
}
