using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.Reports.FundUpdate;

/// <summary>What a Fund Update prints: the firm block, the fund, its figures of the quarter end and its settings, which are
/// <c>null</c> for a fund that has none (docs/features/fund-update.md R33, R34).</summary>
public sealed record FundUpdateSources(
    IReadOnlyList<string> FirmBlock, string FundName, string Symbol, string Currency, FundUpdateFigures Figures, FundUpdateSettings? Settings);
