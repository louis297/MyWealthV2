using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Reports.FundExitNotice;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax R41: a tax line as the Account reads it, with the fund and the quarter it is of.</summary>
public sealed record AccountFundTaxLineDto : FundTaxLineDto
{
    public AccountFundTaxLineDto(FundTaxLineDto line) : base(line)
    {
    }

    public required Guid ManagedFundId { get; init; }

    public required string ManagedFundName { get; init; }

    public required string Symbol { get; init; }

    public required int TaxYear { get; init; }

    public required int Quarter { get; init; }

    public required DateOnly From { get; init; }

    public required DateOnly To { get; init; }
}

/// <summary>Fund-tax R41: what an Account was taxed on by managed funds, the latest quarter first. Only a quarter that is applied is in
/// it.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetAccountFundTaxLinesQuery(Guid AccountId, int Page = 1, int PageSize = 20) : IRequest<PagedList<AccountFundTaxLineDto>>;

public class GetAccountFundTaxLinesQueryValidator : AbstractValidator<GetAccountFundTaxLinesQuery>
{
    public GetAccountFundTaxLinesQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public class GetAccountFundTaxLinesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAccountFundTaxLinesQuery, PagedList<AccountFundTaxLineDto>>
{
    public async Task<PagedList<AccountFundTaxLineDto>> Handle(GetAccountFundTaxLinesQuery request, CancellationToken cancellationToken)
    {
        var account = await AccountScope.Readable(db, currentUser).AsNoTracking()
                          .SingleOrDefaultAsync(row => row.PublicId == request.AccountId, cancellationToken)
                      ?? throw new NotFoundException("Account", request.AccountId);
        var query = AccountFundTaxLineReader.Of(db, account.TenantId)
            .Where(row => row.Line.Line.AccountId == account.Id && row.Quarter.Status == FundTaxQuarterStatus.Applied);
        var rows = await query
            .OrderByDescending(row => row.Quarter.To).ThenByDescending(row => row.Line.Line.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<AccountFundTaxLineDto>
        {
            Items = await AccountFundTaxLineReader.ItemsAsync(db, rows, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = await query.CountAsync(cancellationToken)
        };
    }
}

/// <summary>A tax line with its quarter and its fund.</summary>
internal sealed class AccountFundTaxLineRow
{
    public required FundTaxLineRow Line { get; init; }

    public required FundTaxQuarter Quarter { get; init; }

    public required Guid FundId { get; init; }

    public required string FundName { get; init; }

    public required string Symbol { get; init; }
}

/// <summary>The tax lines as an Account reads them: R41, and the lines of a tax summary (fund-tax-statements R49).</summary>
internal static class AccountFundTaxLineReader
{
    public static IQueryable<AccountFundTaxLineRow> Of(IApplicationDbContext db, int tenantId) =>
        from line in FundTaxLineReader.Of(db, tenantId)
        join quarter in db.FundTaxQuarters.IgnoreQueryFilters().AsNoTracking() on line.Line.FundTaxQuarterId equals quarter.Id
        join fund in db.ManagedFunds.IgnoreQueryFilters().AsNoTracking() on quarter.ManagedFundId equals fund.Id
        join unit in db.Instruments.IgnoreQueryFilters().AsNoTracking() on (int?)fund.Id equals unit.ManagedFundId
        select new AccountFundTaxLineRow { Line = line, Quarter = quarter, FundId = fund.PublicId, FundName = fund.Name, Symbol = unit.Symbol };

    /// <summary>The lines in the order of <paramref name="rows"/>, each with its documents (fund-tax-statements R25).</summary>
    public static async Task<IReadOnlyList<AccountFundTaxLineDto>> ItemsAsync(
        IApplicationDbContext db, IReadOnlyCollection<AccountFundTaxLineRow> rows, CancellationToken cancellationToken)
    {
        var documents = await FundExitNotices.ForLinesAsync(db, [.. rows.Select(row => row.Line.Line.PublicId)], cancellationToken);
        return [.. rows.Select(row => Item(row, documents[row.Line.Line.PublicId]))];
    }

    private static AccountFundTaxLineDto Item(AccountFundTaxLineRow row, FundTaxLineDocumentsDto documents) => new(FundTaxLineReader.Item(row.Line, documents))
    {
        ManagedFundId = row.FundId,
        ManagedFundName = row.FundName,
        Symbol = row.Symbol,
        TaxYear = row.Quarter.TaxYear,
        Quarter = row.Quarter.Quarter,
        From = row.Quarter.From,
        To = row.Quarter.To
    };
}
