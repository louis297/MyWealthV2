using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R37: an expense of a fund. <c>AccruedAmount</c> is the sum of its accrual rows, <c>PaidAmount</c> of its
/// payments that are <c>Paid</c>, and <c>PayableAmount</c> what a request to pay would store now.</summary>
public sealed record FundExpenseDto(
    Guid Id,
    string Name,
    string Currency,
    decimal Amount,
    DateOnly From,
    DateOnly To,
    DateOnly LastDay,
    int Days,
    decimal DailyAmount,
    string Status,
    decimal AccruedAmount,
    decimal PaidAmount,
    decimal PayableAmount,
    PersonRefDto EnteredBy,
    DateTimeOffset EnteredAt,
    PersonRefDto? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    FundExpenseStopDto? Stopped,
    string? Memo,
    string RowVersion);

public sealed record FundExpenseStopDto(DateOnly LastDay, string Reason, PersonRefDto By, DateTimeOffset At);

public sealed record CreatedFundExpenseDto(Guid Id);

/// <summary>Fund-charges R37: the expenses of the fund, the latest first day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundExpensesQuery(Guid FundId, int Page = 1, int PageSize = 20, string? Status = null, Guid? TenantId = null)
    : IRequest<PagedList<FundExpenseDto>>;

public class GetFundExpensesQueryValidator : AbstractValidator<GetFundExpensesQuery>
{
    private static readonly string[] Statuses = Enum.GetNames<FundExpenseStatus>();

    public GetFundExpensesQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => GetDealingInstructionsQuery.Names(status).All(name => Statuses.Contains(name, StringComparer.OrdinalIgnoreCase)))
            .WithMessage($"Status must be one or more of {string.Join(", ", Statuses)}, comma-separated.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundExpensesQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies)
    : IRequestHandler<GetFundExpensesQuery, PagedList<FundExpenseDto>>
{
    public async Task<PagedList<FundExpenseDto>> Handle(GetFundExpensesQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = FundExpenseReader.Of(db, fund);
        var statuses = GetDealingInstructionsQuery.Names(request.Status)
            .Select(name => Enum.Parse<FundExpenseStatus>(name, ignoreCase: true)).Distinct().ToList();
        if (statuses.Count > 0)
        {
            query = query.Where(row => statuses.Contains(row.Status));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(row => row.From).ThenByDescending(row => row.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<FundExpenseDto>
        {
            Items = await FundExpenseReader.ItemsAsync(db, currencies, fund, rows, cancellationToken),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Fund-charges R37: one expense of the fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundExpenseByIdQuery(Guid FundId, Guid ExpenseId, Guid? TenantId = null) : IRequest<FundExpenseDto>;

public class GetFundExpenseByIdQueryValidator : AbstractValidator<GetFundExpenseByIdQuery>
{
    public GetFundExpenseByIdQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetFundExpenseByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies)
    : IRequestHandler<GetFundExpenseByIdQuery, FundExpenseDto>
{
    public async Task<FundExpenseDto> Handle(GetFundExpenseByIdQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var row = await FundExpenseReader.Of(db, fund).SingleOrDefaultAsync(expense => expense.PublicId == request.ExpenseId, cancellationToken)
                  ?? throw new NotFoundException("Fund expense", request.ExpenseId);
        return (await FundExpenseReader.ItemsAsync(db, currencies, fund, [row], cancellationToken)).Single();
    }
}

internal static class FundExpenseReader
{
    public static IQueryable<FundExpense> Of(IApplicationDbContext db, ManagedFund fund) =>
        db.FundExpenses.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);

    public static async Task<IReadOnlyList<FundExpenseDto>> ItemsAsync(
        IApplicationDbContext db, ICurrencyCatalog currencies, ManagedFund fund, IReadOnlyList<FundExpense> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.Id).ToList();
        var accrued = await db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.FundExpenseId != null && ids.Contains(row.FundExpenseId.Value))
            .GroupBy(row => row.FundExpenseId!.Value)
            .Select(group => new { Id = group.Key, Amount = group.Sum(row => row.Amount) })
            .ToDictionaryAsync(group => group.Id, group => group.Amount, cancellationToken);
        var payments = await db.FundChargePayments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.FundExpenseId != null && ids.Contains(row.FundExpenseId.Value))
            .Select(row => new { Id = row.FundExpenseId!.Value, row.Amount, row.Status })
            .ToListAsync(cancellationToken);
        var peopleIds = rows.SelectMany(row => new[] { row.EnteredByUserId, row.ApprovedByUserId, row.StoppedByUserId })
            .OfType<int>().Distinct().ToList();
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == fund.TenantId && peopleIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => new PersonRefDto(user.PublicId, user.Name), cancellationToken);
        var places = FundExpenseRules.Decimals(currencies, fund);
        return rows.Select(row =>
        {
            var sum = accrued.GetValueOrDefault(row.Id);
            var own = payments.Where(payment => payment.Id == row.Id).ToList();
            return new FundExpenseDto(
                row.PublicId, row.Name, row.Currency.Trim(), row.Amount, row.From, row.To, row.LastDay, row.Days, row.DailyAmount, row.Status.ToString(),
                sum, own.Where(payment => payment.Status == FundChargePaymentStatus.Paid).Sum(payment => payment.Amount),
                Math.Max(0m, FundChargeRules.PaymentAmount(sum, own.Sum(payment => payment.Amount), places)),
                people[row.EnteredByUserId], row.EnteredAt,
                row.ApprovedByUserId is { } approver ? people[approver] : null, row.ApprovedAt,
                row.StoppedByUserId is { } stopper ? new FundExpenseStopDto(row.LastDay, row.StopReason!, people[stopper], row.StoppedAt!.Value) : null,
                row.Memo, Convert.ToBase64String(row.RowVersion ?? []));
        }).ToList();
    }
}
