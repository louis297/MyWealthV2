using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.ManagedFunds.Valuations;
using MyWealthV2.Application.TradeSettlements;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Dealing;

/// <summary>Fund-dealing R44: a payment between the Customers' bank account and the bank account of a fund, as a list item has
/// it.</summary>
public record DealingSettlementDto(
    Guid Id,
    DateOnly PricingDay,
    string Direction,
    string Currency,
    decimal Amount,
    int InstructionCount,
    string Reference,
    string Status,
    string? Failure,
    DateTimeOffset? PaidAt,
    DateTimeOffset? ReceivedAt);

/// <summary>Fund-dealing R44: a dealing settlement read by itself. A side with no active bank account when it was stored is
/// <c>null</c>.</summary>
public sealed record DealingSettlementDetailDto(
    Guid Id,
    DateOnly PricingDay,
    string Direction,
    string Currency,
    decimal Amount,
    int InstructionCount,
    string Reference,
    string Status,
    string? Failure,
    DateTimeOffset? PaidAt,
    DateTimeOffset? ReceivedAt,
    DealingBankAccountDto? PayingAccount,
    DealingBankAccountDto? ReceivingAccount,
    IReadOnlyList<DealingSettlementInstructionDto> Instructions,
    IReadOnlyList<DealingSettlementCompensationLineDto> CompensationLines,
    IReadOnlyList<TradeSettlementPaymentDto> Payments,
    string RowVersion);

/// <summary><c>Kind</c> is <c>ClientMoneyAccount</c> or <c>FundBankAccount</c>; the number is masked as on a statement line.</summary>
public sealed record DealingBankAccountDto(string Kind, Guid Id, string AccountName, string? AccountNumber);

public sealed record DealingSettlementInstructionDto(Guid Id, string AccountName, string CustomerName, decimal Amount);

/// <summary>Fund-pricing-errors R44: a compensation whose money is in a settlement of the direction <c>Compensation</c>.</summary>
public sealed record DealingSettlementCompensationLineDto(Guid Id, Guid PricingErrorId, string AccountName, string CustomerName, decimal Amount);

/// <summary>Fund-dealing R44: the dealing settlements of one managed fund, newest pricing day first.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public sealed record GetDealingSettlementsQuery(
    Guid FundId,
    int Page = 1,
    int PageSize = 20,
    string? Status = null,
    string? Direction = null,
    bool? Open = null,
    Guid? TenantId = null) : IRequest<PagedList<DealingSettlementDto>>;

public class GetDealingSettlementsQueryValidator : AbstractValidator<GetDealingSettlementsQuery>
{
    private static readonly string[] Statuses = Enum.GetNames<DealingSettlementStatus>();
    private static readonly string[] Directions = Enum.GetNames<DealingDirection>();

    public GetDealingSettlementsQueryValidator(ICurrentUser currentUser)
    {
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
        RuleFor(query => query.Status)
            .Must(status => GetDealingInstructionsQuery.Names(status).All(name => Statuses.Contains(name, StringComparer.OrdinalIgnoreCase)))
            .WithMessage($"Status must be one or more of {string.Join(", ", Statuses)}, comma-separated.");
        RuleFor(query => query.Direction)
            .Must(direction => string.IsNullOrWhiteSpace(direction) || Directions.Contains(direction.Trim(), StringComparer.OrdinalIgnoreCase))
            .WithMessage("Direction must be Applications, Redemptions or Compensation.");
        this.RefuseTenant(query => query.TenantId, currentUser);
    }
}

public class GetDealingSettlementsQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetDealingSettlementsQuery, PagedList<DealingSettlementDto>>
{
    public async Task<PagedList<DealingSettlementDto>> Handle(GetDealingSettlementsQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var query = DealingSettlementReader.Of(db, fund);
        var statuses = GetDealingInstructionsQuery.Names(request.Status)
            .Select(name => Enum.Parse<DealingSettlementStatus>(name, ignoreCase: true)).Distinct().ToList();
        if (statuses.Count > 0)
        {
            query = query.Where(row => statuses.Contains(row.Status));
        }

        if (!string.IsNullOrWhiteSpace(request.Direction))
        {
            var direction = Enum.Parse<DealingDirection>(request.Direction.Trim(), ignoreCase: true);
            query = query.Where(row => row.Direction == direction);
        }

        if (request.Open == true)
        {
            query = query.Where(row => row.Status != DealingSettlementStatus.Completed);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(row => row.PricingDay).ThenBy(row => row.Direction)
            .Skip((request.Page - 1) * request.PageSize).Take(request.PageSize)
            .Select(row => new
            {
                Settlement = row,
                Count = db.DealingInstructions.IgnoreQueryFilters().Count(item => item.TenantId == row.TenantId && item.DealingSettlementId == row.Id)
            })
            .ToListAsync(cancellationToken);
        return new PagedList<DealingSettlementDto>
        {
            Items = rows.Select(row => new DealingSettlementDto(
                row.Settlement.PublicId, row.Settlement.PricingDay, row.Settlement.Direction.ToString(), row.Settlement.Currency.Trim(),
                row.Settlement.Amount, row.Count, row.Settlement.Reference, row.Settlement.Status.ToString(), row.Settlement.Failure?.ToString(),
                row.Settlement.PaidAt, row.Settlement.ReceivedAt)).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount
        };
    }
}

/// <summary>Fund-dealing R44: one dealing settlement of a managed fund.</summary>
[Authorize(Policy = Policies.ManagedFundsRead)]
public sealed record GetDealingSettlementByIdQuery(Guid FundId, Guid SettlementId, Guid? TenantId = null) : IRequest<DealingSettlementDetailDto>;

public class GetDealingSettlementByIdQueryValidator : AbstractValidator<GetDealingSettlementByIdQuery>
{
    public GetDealingSettlementByIdQueryValidator(ICurrentUser currentUser) => this.RefuseTenant(query => query.TenantId, currentUser);
}

public class GetDealingSettlementByIdQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetDealingSettlementByIdQuery, DealingSettlementDetailDto>
{
    public async Task<DealingSettlementDetailDto> Handle(GetDealingSettlementByIdQuery request, CancellationToken cancellationToken)
    {
        var fund = await FundValuationReader.FindFundAsync(db, currentUser, request.FundId, cancellationToken);
        var row = await DealingSettlementReader.Of(db, fund)
                      .SingleOrDefaultAsync(settlement => settlement.PublicId == request.SettlementId, cancellationToken)
                  ?? throw new NotFoundException("Dealing settlement", request.SettlementId);
        var instructions = await (
                from instruction in db.DealingInstructions.IgnoreQueryFilters().AsNoTracking()
                join account in db.Accounts.IgnoreQueryFilters() on instruction.AccountId equals account.Id
                join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
                where instruction.TenantId == fund.TenantId && instruction.DealingSettlementId == row.Id
                orderby instruction.Id
                select new DealingSettlementInstructionDto(instruction.PublicId, account.Name, customer.Name, instruction.Amount!.Value))
            .ToListAsync(cancellationToken);
        var compensationLines = await (
                from line in db.PricingErrorCompensationLines.IgnoreQueryFilters().AsNoTracking()
                join error in db.PricingErrors.IgnoreQueryFilters() on line.PricingErrorId equals error.Id
                join account in db.Accounts.IgnoreQueryFilters() on line.AccountId equals account.Id
                join customer in db.Users.IgnoreQueryFilters() on account.CustomerId equals customer.Id
                where line.TenantId == fund.TenantId && line.DealingSettlementId == row.Id
                orderby line.Id
                select new DealingSettlementCompensationLineDto(line.PublicId, error.PublicId, account.Name, customer.Name, line.Amount!.Value))
            .ToListAsync(cancellationToken);
        var payments = await db.OutgoingPayments.IgnoreQueryFilters().AsNoTracking()
            .Where(payment => payment.TenantId == fund.TenantId && payment.DealingSettlementId == row.Id)
            .OrderBy(payment => payment.Id)
            .ToListAsync(cancellationToken);
        var bankIds = new[] { row.PayingAccountId, row.ReceivingAccountId }.OfType<int>().ToList();
        var banks = await db.ClientMoneyAccounts.IgnoreQueryFilters().AsNoTracking()
            .Where(bank => bank.TenantId == fund.TenantId && bankIds.Contains(bank.Id))
            .ToDictionaryAsync(bank => bank.Id, cancellationToken);
        return new DealingSettlementDetailDto(
            row.PublicId, row.PricingDay, row.Direction.ToString(), row.Currency.Trim(), row.Amount, instructions.Count, row.Reference,
            row.Status.ToString(), row.Failure?.ToString(), row.PaidAt, row.ReceivedAt,
            Bank(row.PayingAccountId), Bank(row.ReceivingAccountId), instructions, compensationLines,
            payments.Select(payment => new TradeSettlementPaymentDto(
                payment.Status.ToString(), payment.Attempts, payment.LastFailure?.ToString(), payment.Created)).ToList(),
            Convert.ToBase64String(row.RowVersion ?? []));

        DealingBankAccountDto? Bank(int? id) => id is { } bankId && banks[bankId] is var bank
            ? new DealingBankAccountDto(
                bank.ManagedFundId is null ? "ClientMoneyAccount" : "FundBankAccount", bank.PublicId, bank.AccountName, AccountNumberMask.Mask(bank.AccountNumber))
            : null;
    }
}

internal static class DealingSettlementReader
{
    public static IQueryable<DealingSettlement> Of(IApplicationDbContext db, ManagedFund fund) =>
        db.DealingSettlements.IgnoreQueryFilters().AsNoTracking()
            .Where(row => row.TenantId == fund.TenantId && row.ManagedFundId == fund.Id);
}
