using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Income;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax-statements R49: what managed funds taxed an Account on, by tax year and fund, the latest year first.</summary>
[Authorize(Policy = Policies.AccountsRead)]
public record GetAccountFundTaxSummariesQuery(Guid AccountId, int Page = 1, int PageSize = 20, string? TaxYear = null)
    : IRequest<PagedList<AccountFundTaxSummaryDto>>;

public class GetAccountFundTaxSummariesQueryValidator : AbstractValidator<GetAccountFundTaxSummariesQuery>
{
    public GetAccountFundTaxSummariesQueryValidator()
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.TaxYear)
            .Must(value => value is null || GetFundIncomesQueryValidator.IsYear(value, out _))
            .WithMessage("TaxYear must be a whole number.");
    }
}

public class GetAccountFundTaxSummariesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAccountFundTaxSummariesQuery, PagedList<AccountFundTaxSummaryDto>>
{
    public async Task<PagedList<AccountFundTaxSummaryDto>> Handle(GetAccountFundTaxSummariesQuery request, CancellationToken cancellationToken)
    {
        var account = await AccountScope.Readable(db, currentUser).AsNoTracking()
                          .SingleOrDefaultAsync(row => row.PublicId == request.AccountId, cancellationToken)
                      ?? throw new NotFoundException("Account", request.AccountId);
        int? taxYear = GetFundIncomesQueryValidator.IsYear(request.TaxYear, out var year) ? year : null;
        var rows = await UnitHolderTaxSummaries.OfAccountsAsync(db, account.TenantId, [account.Id], taxYear, cancellationToken);
        var page = rows.Skip((request.Page - 1) * request.PageSize).Take(request.PageSize).ToList();
        var lineIds = page.SelectMany(row => row.Summary.Lines).Select(line => line.Id).ToList();
        var rowsOfLines = await AccountFundTaxLineReader.Of(db, account.TenantId)
            .Where(row => lineIds.Contains(row.Line.Line.Id))
            .ToListAsync(cancellationToken);
        var lines = (await AccountFundTaxLineReader.ItemsAsync(db, rowsOfLines, cancellationToken)).ToDictionary(line => line.Id);
        return new PagedList<AccountFundTaxSummaryDto>
        {
            Items =
            [
                .. page.Select(row => new AccountFundTaxSummaryDto(UnitHolderTaxSummaries.Item(row))
                {
                    Lines = [.. row.Summary.Lines.Select(line => lines[line.PublicId])]
                })
            ],
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = rows.Count
        };
    }
}
