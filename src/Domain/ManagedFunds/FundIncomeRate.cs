using MyWealthV2.Domain.Valuations;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>How a figure in <paramref name="Currency"/> is folded into NZD for the income of a fund (docs/features/fund-income.md R17):
/// the stored rate row, or none, as of <paramref name="Day"/>. It is the fold of a line of a fund valuation (fund-valuation R12):
/// NZD and a figure of 0 need no row, and a row that is too old folds nothing.</summary>
public sealed record FundIncomeRate(string Currency, StoredRate? Row, DateOnly Day)
{
    /// <summary>The fold of <paramref name="figure"/>; it has a value only when it is
    /// <see cref="FundValuationLineStatus.Counted"/>.</summary>
    public FundLineFold Fold(decimal figure) => FundValuationRules.Fold(
        figure, Currency.Trim(), FundTaxSettings.Currency, FundTaxSettings.CurrencyDecimals, Row, Day);
}
