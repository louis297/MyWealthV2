using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Income;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax-statements R27, R46, §8.1: the figures of an applied quarter under the names of Inland Revenue's periodic
/// return.</summary>
public sealed record FundTaxQuarterReturnDto(
    Guid FundTaxQuarterId,
    Guid ManagedFundId,
    string? FundIrdNumber,
    int TaxYear,
    int Quarter,
    DateOnly From,
    DateOnly PeriodEnd,
    string Currency,
    bool Complete,
    IReadOnlyList<DateOnly> IncompleteDays,
    decimal TotalInvestmentAssetValue,
    decimal GrossIncome,
    decimal DeductibleExpenses,
    decimal NetIncome,
    decimal CombinedIncome,
    decimal TaxableIncome,
    decimal TaxableLoss,
    decimal IncomeNotAttributed,
    decimal UnattributedAmount,
    decimal IncomeOfExitedInvestors,
    decimal TotalIncomeToAttribute,
    decimal TotalLossToAttribute,
    AttributedAtRatesDto Attributed,
    decimal TaxLiability,
    decimal ExitedInvestorsTaxPayment,
    decimal NetTaxLiability,
    decimal ForeignTaxCredit,
    decimal ImputationCredit,
    decimal TaxPayable,
    DateOnly ReturnDueOn);

/// <summary>Fund-tax-statements R27: what was attributed at 0%, 10.5%, 17.5% and 28%.</summary>
public sealed record AttributedAtRatesDto(AttributedAtRateDto Zero, AttributedAtRateDto Low, AttributedAtRateDto Mid, AttributedAtRateDto Top);

public sealed record AttributedAtRateDto(decimal Income, decimal Loss);

/// <summary>Fund-tax-statements R46: the return figures of a quarter; 404 until it is applied.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundTaxQuarterReturnQuery(Guid FundId, Guid QuarterId, Guid? TenantId = null) : IRequest<FundTaxQuarterReturnDto>;

public class GetFundTaxQuarterReturnQueryValidator : AbstractValidator<GetFundTaxQuarterReturnQuery>
{
    public GetFundTaxQuarterReturnQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetFundTaxQuarterReturnQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundTaxQuarterReturnQuery, FundTaxQuarterReturnDto>
{
    public async Task<FundTaxQuarterReturnDto> Handle(GetFundTaxQuarterReturnQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var quarter = await FundTaxQuarterReader.Of(db, fund).Include(row => row.Lines)
                          .SingleOrDefaultAsync(row => row.PublicId == request.QuarterId && row.Status == FundTaxQuarterStatus.Applied, cancellationToken)
                      ?? throw new NotFoundException("Fund tax quarter", request.QuarterId);
        var figures = await QuarterReturnReader.ReadAsync(db, fund, quarter, cancellationToken);
        var settings = await FundTaxSettingsReader.Of(db, fund).SingleOrDefaultAsync(cancellationToken);
        return new FundTaxQuarterReturnDto(
            quarter.PublicId, fund.PublicId, settings?.IrdNumber?.Digits, quarter.TaxYear, quarter.Quarter, quarter.From, figures.PeriodEnd,
            fund.BaseCurrency.Trim(), figures.Complete, figures.IncompleteDays, figures.TotalInvestmentAssetValue, figures.GrossIncome,
            figures.DeductibleExpenses, figures.NetIncome, figures.CombinedIncome, figures.TaxableIncome, figures.TaxableLoss, figures.IncomeNotAttributed,
            figures.UnattributedAmount, figures.IncomeOfExitedInvestors, figures.TotalIncomeToAttribute, figures.TotalLossToAttribute,
            new AttributedAtRatesDto(Item(figures.Zero), Item(figures.Low), Item(figures.Mid), Item(figures.Top)), figures.TaxLiability,
            figures.ExitedInvestorsTaxPayment, figures.NetTaxLiability, figures.ForeignTaxCredit, figures.ImputationCredit, quarter.TaxPayable!.Value,
            figures.ReturnDueOn);
    }

    private static AttributedAtRateDto Item(AttributedAtRate rate) => new(rate.Income, rate.Loss);
}

/// <summary>Fund-tax-statements R27: the return figures of an applied quarter, for the read, the report and the file.</summary>
internal static class QuarterReturnReader
{
    /// <summary><paramref name="quarter"/>: with its lines.</summary>
    public static async Task<QuarterReturnFigures> ReadAsync(
        IApplicationDbContext db, ManagedFund fund, FundTaxQuarter quarter, CancellationToken cancellationToken)
    {
        var incomes = await db.FundIncomes.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date >= quarter.From && row.Date <= quarter.To)
            .ToListAsync(cancellationToken);
        var attributions = await db.FundAttributions.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date >= quarter.From && row.Date <= quarter.To)
            .ToListAsync(cancellationToken);
        var assets = await db.FundValuations.IgnoreQueryFilters()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id && row.Date == quarter.To)
            .Select(row => row.Assets)
            .SingleAsync(cancellationToken);
        return QuarterReturnFigures.From(quarter, incomes, attributions, assets);
    }
}
