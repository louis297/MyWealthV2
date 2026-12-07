namespace MyWealthV2.Application.Reports.AdviserBalances;

public sealed record AdviserBalancesBinding(
    Guid AdviserId,
    bool IncludeClosedAccounts,
    string SnapshotJson,
    DateOnly? Date = null);
