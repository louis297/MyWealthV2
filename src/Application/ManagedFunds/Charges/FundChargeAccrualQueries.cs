using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.MarketData;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R38: what one charge accrued for one day. The base, the rate and its row are those of a management fee;
/// the two fields of an expense are those of an expense.</summary>
public sealed record FundChargeAccrualDto(
    DateOnly Date,
    string Kind,
    Guid? FundExpenseId,
    string? FundExpenseName,
    decimal? Base,
    decimal? RatePercent,
    Guid? ManagementFeeRateId,
    decimal Amount,
    bool Complete);

/// <summary>Fund-charges R38: the accrual rows of one fund, newest day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundChargeAccrualsQuery(
    Guid FundId,
    int Page = 1,
    int PageSize = 20,
    string? Kind = null,
    Guid? FundExpenseId = null,
    bool? Complete = null,
    string? From = null,
    string? To = null,
    Guid? TenantId = null) : IRequest<PagedList<FundChargeAccrualDto>>;

public class GetFundChargeAccrualsQueryValidator : AbstractValidator<GetFundChargeAccrualsQuery>
{
    public GetFundChargeAccrualsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Kind).Must(FundChargeKinds.IsEmptyOrKind).WithMessage(FundChargeKinds.Message);
        RuleFor(query => query.From).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"From {MarketDataDates.FormatMessage}");
        RuleFor(query => query.To).Must(MarketDataDates.IsEmptyOrDate).WithMessage($"To {MarketDataDates.FormatMessage}");
        RuleFor(query => query.From).Must((query, from) => !MarketDataDates.FromIsAfterTo(from, query.To)).WithMessage("From must not be after To.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundChargeAccrualsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundChargeAccrualsQuery, PagedList<FundChargeAccrualDto>>
{
    public async Task<PagedList<FundChargeAccrualDto>> Handle(GetFundChargeAccrualsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var (kind, first, last) = (FundChargeKinds.Parse(request.Kind), MarketDataDates.Parse(request.From), MarketDataDates.Parse(request.To));
        var query =
            from row in db.FundChargeAccruals.IgnoreQueryFilters().AsNoTracking()
            join expense in db.FundExpenses.IgnoreQueryFilters() on row.FundExpenseId equals expense.Id into expenses
            from expense in expenses.DefaultIfEmpty()
            join rate in db.ManagementFeeRates.IgnoreQueryFilters() on row.ManagementFeeRateId equals rate.Id into rates
            from rate in rates.DefaultIfEmpty()
            where row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id
                  && (kind == null || row.Kind == kind)
                  && (request.FundExpenseId == null || expense!.PublicId == request.FundExpenseId)
                  && (request.Complete == null || row.Complete == request.Complete)
                  && (first == null || row.Date >= first) && (last == null || row.Date <= last)
            select new { row, ExpenseId = (Guid?)expense!.PublicId, ExpenseName = expense.Name, RateId = (Guid?)rate!.PublicId };
        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(item => item.row.Date).ThenBy(item => item.row.Kind).ThenBy(item => item.ExpenseName).ThenBy(item => item.row.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<FundChargeAccrualDto>
        {
            Items = rows.Select(item => new FundChargeAccrualDto(
                item.row.Date, item.row.Kind.ToString(), item.ExpenseId, item.ExpenseName, item.row.Base, item.row.RatePercent, item.RateId,
                item.row.Amount, item.row.Complete)).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>The <c>kind</c> filter of the reads of the charges of a fund (R38, R39).</summary>
internal static class FundChargeKinds
{
    public const string Message = "Kind must be ManagementFee or Expense.";

    public static bool IsEmptyOrKind(string? text) =>
        string.IsNullOrWhiteSpace(text) || Enum.GetNames<FundChargeKind>().Contains(text.Trim(), StringComparer.OrdinalIgnoreCase);

    public static FundChargeKind? Parse(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : Enum.Parse<FundChargeKind>(text.Trim(), ignoreCase: true);
}
