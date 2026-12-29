using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>A tax summary with its fund, its Account and its Customer.</summary>
public sealed record UnitHolderTaxSummaryRow(UnitHolderTaxSummary Summary, ManagedFund Fund, string Symbol, Account Account, User Customer)
{
    /// <summary>R11: what names the summary to the Customer and to Inland Revenue.</summary>
    public string Reference => CertificateReference.Of(Account.DepositReference!, Summary.TaxYear);

    /// <summary>The last PIE day of the fund, when the firm states one (fund-limits R25).</summary>
    public DateOnly? LastPieDay { get; init; }
}

/// <summary>
/// The tax summaries of a fund, of an Account and of a Customer (docs/features/fund-tax-statements.md R9 to R13), from the tax lines of
/// the applied quarters. Every read, document and file gets its summaries here; <see cref="UnitHolderTaxSummary"/> sums them.
/// </summary>
internal static class UnitHolderTaxSummaries
{
    /// <summary>R30: the tax years of a fund that are among <paramref name="taxYears"/>, the latest first.</summary>
    public static async Task<List<FundTaxYear>> YearsOfFundAsync(
        IApplicationDbContext db, ManagedFund fund, IReadOnlyCollection<int> taxYears, CancellationToken cancellationToken)
    {
        var quarters = await FundTaxQuarterReader.Of(db, fund).AsNoTrackingWithIdentityResolution().Include(quarter => quarter.Lines)
            .Where(quarter => taxYears.Contains(quarter.TaxYear))
            .ToListAsync(cancellationToken);
        var lastPieDay = (await FundTaxSettingsReader.LastPieDaysAsync(db, fund.TenantId, [fund.Id], cancellationToken))[fund.Id];
        return quarters.GroupBy(quarter => quarter.TaxYear).OrderByDescending(year => year.Key)
            .Select(year => FundTaxYear.Of([.. year], lastPieDay)).ToList();
    }

    /// <summary>R9: the summaries of Accounts of one Tenant in every fund, of one tax year or of all: the latest year first, then by the
    /// name of the fund and that of the Account.</summary>
    public static async Task<List<UnitHolderTaxSummaryRow>> OfAccountsAsync(
        IApplicationDbContext db, int tenantId, IReadOnlyCollection<int> accountIds, int? taxYear, CancellationToken cancellationToken)
    {
        var lines = await db.FundTaxLines.IgnoreQueryFilters().AsNoTrackingWithIdentityResolution().Include(line => line.FundTaxQuarter)
            .Where(line => line.TenantId == tenantId && accountIds.Contains(line.AccountId)
                           && line.FundTaxQuarter.Status == FundTaxQuarterStatus.Applied
                           && (taxYear == null || line.FundTaxQuarter.TaxYear == taxYear))
            .ToListAsync(cancellationToken);
        var fundIds = lines.Select(line => line.FundTaxQuarter.ManagedFundId).Distinct().ToList();
        var quarters = (await db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking()
                .Where(quarter => quarter.TenantId == tenantId && fundIds.Contains(quarter.ManagedFundId))
                .ToListAsync(cancellationToken))
            .ToLookup(quarter => (quarter.ManagedFundId, quarter.TaxYear));
        var lastPieDays = await FundTaxSettingsReader.LastPieDaysAsync(db, tenantId, fundIds, cancellationToken);
        var summaries = lines
            .GroupBy(line => (line.FundTaxQuarter.ManagedFundId, line.FundTaxQuarter.TaxYear, line.AccountId))
            .Select(group => UnitHolderTaxSummary.From(
                [.. group], FundTaxYear.IsFinal(quarters[(group.Key.ManagedFundId, group.Key.TaxYear)], lastPieDays[group.Key.ManagedFundId])))
            .ToList();
        return (await RowsAsync(db, tenantId, summaries, cancellationToken))
            .OrderByDescending(row => row.Summary.TaxYear)
            .ThenBy(row => row.Fund.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>The summaries with what they name, by the names of the Customer and of the Account, then its id.</summary>
    public static async Task<List<UnitHolderTaxSummaryRow>> RowsAsync(
        IApplicationDbContext db, int tenantId, IReadOnlyCollection<UnitHolderTaxSummary> summaries, CancellationToken cancellationToken)
    {
        var fundIds = summaries.Select(summary => summary.ManagedFundId).Distinct().ToList();
        var funds = await (
                from fund in db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
                join unit in db.Instruments.IgnoreQueryFilters().AsNoTracking() on (int?)fund.Id equals unit.ManagedFundId
                where fund.TenantId == tenantId && fundIds.Contains(fund.Id)
                select new { fund, unit.Symbol })
            .ToDictionaryAsync(row => row.fund.Id, cancellationToken);
        var accountIds = summaries.Select(summary => summary.AccountId).Distinct().ToList();
        var accounts = await (
                from account in db.Accounts.IgnoreQueryFilters().AsNoTracking()
                join customer in db.Users.IgnoreQueryFilters().AsNoTracking() on account.CustomerId equals customer.Id
                where account.TenantId == tenantId && accountIds.Contains(account.Id)
                orderby customer.Name, account.Name, account.Id
                select new { account, customer })
            .ToListAsync(cancellationToken);
        var lastPieDays = await FundTaxSettingsReader.LastPieDaysAsync(db, tenantId, fundIds, cancellationToken);
        var ofAccount = summaries.ToLookup(summary => summary.AccountId);
        return accounts
            .SelectMany(row => ofAccount[row.account.Id].Select(summary => new UnitHolderTaxSummaryRow(
                summary, funds[summary.ManagedFundId].fund, funds[summary.ManagedFundId].Symbol, row.account, row.customer)
            {
                LastPieDay = lastPieDays[summary.ManagedFundId]
            }))
            .ToList();
    }

    /// <summary>R49: a summary as every read shows it.</summary>
    public static UnitHolderTaxSummaryDto Item(UnitHolderTaxSummaryRow row)
    {
        var summary = row.Summary;
        return new UnitHolderTaxSummaryDto(
            row.Fund.PublicId, row.Fund.Name, row.Symbol, row.Account.PublicId, row.Account.Name, row.Customer.PublicId, row.Customer.Name,
            summary.TaxYear, row.Reference, summary.Through, summary.Final, summary.AttributedIncome, summary.GrossTax, summary.ForeignTaxCreditsUsed,
            summary.ImputationCreditsUsed, summary.CreditsUsed, summary.NetTax, summary.ForeignTaxCreditsNotUsed, summary.ZeroRatedIncome,
            summary.ZeroRatedForeignTaxCredits, summary.ZeroRatedImputationCredits, summary.ExitPayment, summary.UnitsCancelled, summary.UnitsIssued,
            summary.RateAtYearEnd, summary.RateChanged,
            [.. summary.ByRate.Select(rate => new TaxAtRateDto(rate.RatePercent, rate.AttributedIncome, rate.GrossTax, rate.CreditsUsed, rate.NetTax))],
            summary.LowerRates is { } lower ? new TaxAtLowerRatesDto(lower.AttributedIncome, lower.NetTax, lower.CreditsAttributed) : null);
    }
}
