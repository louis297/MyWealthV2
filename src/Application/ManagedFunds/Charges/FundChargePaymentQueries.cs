using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Dealing;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.TradeSettlements;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R39: a payment of a fund charge from the fund to the firm, as a list item has it.</summary>
public record FundChargePaymentDto(
    Guid Id,
    string Kind,
    Guid? FundExpenseId,
    string? FundExpenseName,
    DateOnly PeriodFrom,
    DateOnly PeriodTo,
    int Days,
    decimal AccruedAmount,
    decimal? AverageBase,
    string Currency,
    decimal Amount,
    string Reference,
    string Status,
    string? Failure,
    DateTimeOffset? PaidAt,
    DateTimeOffset CreatedAt);

/// <summary>Fund-charges R39: a payment read by itself. A side with no active bank account when it was started is
/// <c>null</c>.</summary>
public sealed record FundChargePaymentDetailDto(
    Guid Id,
    string Kind,
    Guid? FundExpenseId,
    string? FundExpenseName,
    DateOnly PeriodFrom,
    DateOnly PeriodTo,
    int Days,
    decimal AccruedAmount,
    decimal? AverageBase,
    string Currency,
    decimal Amount,
    string Reference,
    string Status,
    string? Failure,
    DateTimeOffset? PaidAt,
    DateTimeOffset CreatedAt,
    FundChargeBankAccountDto? PayingAccount,
    FundChargeBankAccountDto? Payee,
    PersonRefDto? RequestedBy,
    Guid? TransactionId,
    IReadOnlyList<TradeSettlementPaymentDto> Payments,
    string RowVersion);

/// <summary>The number is masked as on a statement line.</summary>
public sealed record FundChargeBankAccountDto(Guid Id, string AccountName, string? AccountNumber);

public sealed record CreatedFundChargePaymentDto(Guid Id);

/// <summary>Fund-charges R39: the payments of the charges of one fund, the latest <c>periodTo</c> first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundChargePaymentsQuery(
    Guid FundId,
    int Page = 1,
    int PageSize = 20,
    string? Kind = null,
    Guid? FundExpenseId = null,
    string? Status = null,
    bool? Open = null,
    Guid? TenantId = null) : IRequest<PagedList<FundChargePaymentDto>>;

public class GetFundChargePaymentsQueryValidator : AbstractValidator<GetFundChargePaymentsQuery>
{
    private static readonly string[] Statuses = Enum.GetNames<FundChargePaymentStatus>();

    public GetFundChargePaymentsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Kind).Must(FundChargeKinds.IsEmptyOrKind).WithMessage(FundChargeKinds.Message);
        RuleFor(query => query.Status)
            .Must(status => GetDealingInstructionsQuery.Names(status).All(name => Statuses.Contains(name, StringComparer.OrdinalIgnoreCase)))
            .WithMessage($"Status must be one or more of {string.Join(", ", Statuses)}, comma-separated.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetFundChargePaymentsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundChargePaymentsQuery, PagedList<FundChargePaymentDto>>
{
    public async Task<PagedList<FundChargePaymentDto>> Handle(GetFundChargePaymentsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = FundChargePaymentReader.Of(db, fund);
        if (FundChargeKinds.Parse(request.Kind) is { } kind)
        {
            query = query.Where(row => row.Payment.Kind == kind);
        }

        if (request.FundExpenseId is { } expenseId)
        {
            query = query.Where(row => row.ExpenseId == expenseId);
        }

        var statuses = GetDealingInstructionsQuery.Names(request.Status)
            .Select(name => Enum.Parse<FundChargePaymentStatus>(name, ignoreCase: true)).Distinct().ToList();
        if (statuses.Count > 0)
        {
            query = query.Where(row => statuses.Contains(row.Payment.Status));
        }

        if (request.Open == true)
        {
            query = query.Where(row => row.Payment.Status != FundChargePaymentStatus.Paid);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(row => row.Payment.PeriodTo).ThenByDescending(row => row.Payment.Id)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .ToListAsync(cancellationToken);
        return new PagedList<FundChargePaymentDto>
        {
            Items = rows.Select(Item).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }

    private static FundChargePaymentDto Item(FundChargePaymentRow row) => new(
        row.Payment.PublicId, row.Payment.Kind.ToString(), row.ExpenseId, row.ExpenseName, row.Payment.PeriodFrom, row.Payment.PeriodTo,
        row.Payment.Days, row.Payment.AccruedAmount, row.Payment.AverageBase, row.Payment.Currency.Trim(), row.Payment.Amount,
        row.Payment.Reference, row.Payment.Status.ToString(), row.Payment.Failure?.ToString(), row.Payment.PaidAt, row.Payment.Created);
}

/// <summary>Fund-charges R39: one payment of a fund charge.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public record GetFundChargePaymentByIdQuery(Guid FundId, Guid PaymentId, Guid? TenantId = null) : IRequest<FundChargePaymentDetailDto>;

public class GetFundChargePaymentByIdQueryValidator : AbstractValidator<GetFundChargePaymentByIdQuery>
{
    public GetFundChargePaymentByIdQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetFundChargePaymentByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetFundChargePaymentByIdQuery, FundChargePaymentDetailDto>
{
    public async Task<FundChargePaymentDetailDto> Handle(GetFundChargePaymentByIdQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var row = await FundChargePaymentReader.Of(db, fund)
                      .SingleOrDefaultAsync(item => item.Payment.PublicId == request.PaymentId, cancellationToken)
                  ?? throw new NotFoundException("Fund charge payment", request.PaymentId);
        var payment = row.Payment;
        var paying = await db.ClientMoneyAccounts.IgnoreQueryFilters().AsNoTracking()
            .Where(bank => bank.TenantId == fund.TenantId && bank.Id == payment.FundBankAccountId)
            .SingleOrDefaultAsync(cancellationToken);
        var payee = await db.FirmBankAccounts.IgnoreQueryFilters().AsNoTracking()
            .Where(bank => bank.TenantId == fund.TenantId && bank.Id == payment.FirmBankAccountId)
            .SingleOrDefaultAsync(cancellationToken);
        var requestedBy = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(user => user.TenantId == fund.TenantId && user.Id == payment.RequestedByUserId)
            .Select(user => new PersonRefDto(user.PublicId, user.Name))
            .SingleOrDefaultAsync(cancellationToken);
        var transactionId = await db.Transactions.IgnoreQueryFilters()
            .Where(posting => posting.TenantId == fund.TenantId && posting.Id == payment.FeeTransactionId)
            .Select(posting => (Guid?)posting.PublicId)
            .SingleOrDefaultAsync(cancellationToken);
        var outgoing = await db.OutgoingPayments.IgnoreQueryFilters().AsNoTracking()
            .Where(item => item.TenantId == fund.TenantId && item.FundChargePaymentId == payment.Id)
            .OrderBy(item => item.Id)
            .ToListAsync(cancellationToken);
        return new FundChargePaymentDetailDto(
            payment.PublicId, payment.Kind.ToString(), row.ExpenseId, row.ExpenseName, payment.PeriodFrom, payment.PeriodTo, payment.Days,
            payment.AccruedAmount, payment.AverageBase, payment.Currency.Trim(), payment.Amount, payment.Reference, payment.Status.ToString(),
            payment.Failure?.ToString(), payment.PaidAt, payment.Created,
            paying is null ? null : new FundChargeBankAccountDto(paying.PublicId, paying.AccountName, AccountNumberMask.Mask(paying.AccountNumber)),
            payee is null ? null : new FundChargeBankAccountDto(payee.PublicId, payee.AccountName, AccountNumberMask.Mask(payee.AccountNumber)),
            requestedBy, transactionId,
            outgoing.Select(item => new TradeSettlementPaymentDto(
                item.Status.ToString(), item.Attempts, item.LastFailure?.ToString(), item.Created)).ToList(),
            Convert.ToBase64String(payment.RowVersion ?? []));
    }
}

/// <summary>A payment and the expense it is for, if any.</summary>
internal sealed class FundChargePaymentRow
{
    public required FundChargePayment Payment { get; init; }

    public Guid? ExpenseId { get; init; }

    public string? ExpenseName { get; init; }
}

internal static class FundChargePaymentReader
{
    public static IQueryable<FundChargePaymentRow> Of(IApplicationDbContext db, ManagedFund fund) =>
        from payment in db.FundChargePayments.IgnoreQueryFilters().AsNoTracking()
        join expense in db.FundExpenses.IgnoreQueryFilters() on payment.FundExpenseId equals expense.Id into expenses
        from expense in expenses.DefaultIfEmpty()
        where payment.TenantId == fund.TenantId && payment.ManagedFundId == fund.Id
        select new FundChargePaymentRow { Payment = payment, ExpenseId = (Guid?)expense!.PublicId, ExpenseName = expense.Name };

    /// <summary>R40: how many payments of each fund are not <c>Paid</c>; a fund with none is missing.</summary>
    public static Task<Dictionary<int, int>> OpenCountsAsync(
        IApplicationDbContext db, IReadOnlyCollection<int> fundIds, CancellationToken cancellationToken) =>
        db.FundChargePayments.IgnoreQueryFilters().AsNoTracking()
            .Where(row => fundIds.Contains(row.ManagedFundId) && row.Status != FundChargePaymentStatus.Paid)
            .GroupBy(row => row.ManagedFundId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.Key, row => row.Count, cancellationToken);
}
