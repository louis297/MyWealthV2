using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Domain.ManagedFunds;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Reports.FundTaxStatement;

/// <summary>Fund-tax-statements R16: a statement is made of final tax years only.</summary>
internal static class FinalFundTaxYears
{
    /// <summary>Throws at <c>taxYear</c> for the first fund by name that attributed income on a day of the tax year, to an Account of
    /// <paramref name="customerId"/> or without one to any Account of the Tenant, and whose tax year is not final.</summary>
    public static async Task EnsureAsync(
        IApplicationDbContext db, int tenantId, int? customerId, int taxYear, CancellationToken cancellationToken)
    {
        var (first, last) = (new DateOnly(taxYear - 1, 4, 1), new DateOnly(taxYear, 3, 31));
        var funds = await db.ManagedFunds.IgnoreQueryFilters().AsNoTracking()
            .Where(fund => fund.TenantId == tenantId && (
                from attribution in db.FundAttributions.IgnoreQueryFilters()
                join line in db.FundAttributionLines.IgnoreQueryFilters() on attribution.Id equals line.FundAttributionId
                join account in db.Accounts.IgnoreQueryFilters() on line.AccountId equals account.Id
                where attribution.ManagedFundId == fund.Id && attribution.Date >= first && attribution.Date <= last
                      && (customerId == null || account.CustomerId == customerId)
                select line.AccountId).Any())
            .OrderBy(fund => fund.Name).ThenBy(fund => fund.Id)
            .Select(fund => new { fund.Id, fund.Name })
            .ToListAsync(cancellationToken);
        var fundIds = funds.Select(fund => fund.Id).ToList();
        var quarters = (await db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking()
                .Where(quarter => quarter.TenantId == tenantId && fundIds.Contains(quarter.ManagedFundId) && quarter.TaxYear == taxYear)
                .ToListAsync(cancellationToken))
            .ToLookup(quarter => quarter.ManagedFundId);
        var lastPieDays = await FundTaxSettingsReader.LastPieDaysAsync(db, tenantId, fundIds, cancellationToken);
        if (funds.FirstOrDefault(fund => !FundTaxYear.IsFinal(quarters[fund.Id], lastPieDays[fund.Id])) is { } open)
        {
            throw new ValidationException([new ValidationFailure("taxYear", Message(open.Name, taxYear, lastPieDays[open.Id]))]);
        }
    }

    public static string Message(string fundName, int taxYear, DateOnly? multiRatePieTo = null) =>
        $"The tax of {fundName} for tax year {taxYear} is not applied through {FundTaxYearText.LastDayOf(taxYear, multiRatePieTo)} yet.";
}
