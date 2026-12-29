using System.Globalization;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>How a refusal names the day through which the tax of a fund has to be applied for a tax year (docs/features/fund-limits.md
/// R25).</summary>
internal static class FundTaxYearText
{
    /// <summary>31 March of <paramref name="taxYear"/>, or the last PIE day of the fund when it is a day of that tax year.</summary>
    public static string LastDayOf(int taxYear, DateOnly? multiRatePieTo) =>
        (multiRatePieTo is { } last && Domain.Tax.TaxYear.OfDay(last) == taxYear ? last : new DateOnly(taxYear, 3, 31))
        .ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
}
