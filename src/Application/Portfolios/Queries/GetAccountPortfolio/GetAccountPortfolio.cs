using MyWealthV2.Application.Accounts;
using MyWealthV2.Application.AdviceRecords;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Rebalances;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.Portfolios.Queries.GetAccountPortfolio;

public record GetAccountPortfolioQuery(Guid AccountId) : IRequest<AccountPortfolioDto>;

public class GetAccountPortfolioQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetAccountPortfolioQuery, AccountPortfolioDto>
{
    public async Task<AccountPortfolioDto> Handle(GetAccountPortfolioQuery request, CancellationToken cancellationToken)
    {
        var account = await AccountScope.ManagedAccounts(db, currentUser)
            .SingleOrDefaultAsync(row => row.PublicId == request.AccountId, cancellationToken)
            ?? throw new NotFoundException("Account", request.AccountId);
        var assignment = await db.AccountPortfolioAssignments.AsNoTracking()
            .Include(row => row.AdviceLines)
            .SingleOrDefaultAsync(
                row => row.AccountId == account.Id && row.Status == AssignmentStatus.Active,
                cancellationToken) ?? throw new NotFoundException("Portfolio", request.AccountId);
        var portfolio = await db.Portfolios.AsNoTracking()
            .SingleAsync(row => row.Id == assignment.PortfolioId, cancellationToken);
        // Rebalances R25: the newest rebalance of the assignment, or null.
        var rebalance = await db.Rebalances.AsNoTracking()
            .Where(row => row.AssignmentId == assignment.Id)
            .OrderByDescending(row => row.ProposedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        var item = new AccountPortfolioDto(
            account.PublicId,
            portfolio.PublicId,
            assignment.Status.ToString(),
            assignment.PublicId,
            assignment.AssignedAt,
            rebalance is null
                ? null
                : new AccountRebalanceDto(
                    rebalance.PublicId,
                    rebalance.Status.ToString(),
                    rebalance.Status is RebalanceStatus.Failed or RebalanceStatus.Incomplete && rebalance.FailureCode is { } code
                        ? new RebalanceFailureDto(code, rebalance.FailureMessage ?? code)
                        : null,
                    rebalance.ProposedAt,
                    rebalance.EndedAt));

        // Advice-assignments R18, R20: the whole link for a holder of advice.read, the short form for a Customer.
        if (currentUser.Holds(Policies.AdviceRead))
        {
            return new AccountPortfolioWithAdviceDto(
                item,
                AdviceLinkReader.AdviceOf(
                    assignment,
                    await AdviceLinkReader.OfAsync(db, assignment.AdviceLines, cancellationToken),
                    await AdviceLinkReader.PeopleAsync(db, assignment.AdviceLines, cancellationToken)));
        }

        return currentUser.Role == UserRole.Customer
            ? new CustomerAccountPortfolioDto(item, await CustomerAdviceAsync(assignment, portfolio, cancellationToken))
            : item;
    }

    /// <summary>Advice-assignments R20: the advice record the portfolio follows, or null for every other status.</summary>
    private async Task<CustomerAssignmentAdviceDto?> CustomerAdviceAsync(
        AccountPortfolioAssignment assignment, Portfolio portfolio, CancellationToken cancellationToken)
    {
        var named = AdviceLinkReader.RecommendationOf(
            assignment.AdviceLinesLatestFirst().FirstOrDefault(),
            await AdviceLinkReader.OfAsync(db, assignment.AdviceLines, cancellationToken));
        return named is not null && assignment.AdviceStatus(named.State) == AdviceLinkStatus.Follows
            ? new CustomerAssignmentAdviceDto(
                new PortfolioNameDto(portfolio.Name),
                new AdviceRecordRefDto(named.Record.Id, named.Record.Title, named.Record.GivenOn))
            : null;
    }
}
