using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Tax;

/// <summary>Fund-tax R29, R46: a person records the bank's line that paid the tax of one or more quarters to Inland Revenue, or that refunded
/// it. The firm pays outside the platform; the request says what the line settles of each quarter, and why its amount differs.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class RecordFundTaxPaymentCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    public Guid? StatementLineId { get; init; }

    public IReadOnlyList<FundTaxPaymentQuarterInput>? Quarters { get; init; }

    public string? DifferenceReason { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

/// <summary>What the payment settles of one quarter: a size, above 0, whichever way the money goes.</summary>
public sealed record FundTaxPaymentQuarterInput(Guid? QuarterId, decimal? Amount, string? RowVersion);

public class RecordFundTaxPaymentCommandValidator : AbstractValidator<RecordFundTaxPaymentCommand>
{
    private const int MostQuarters = 20;

    public RecordFundTaxPaymentCommandValidator()
    {
        RuleFor(command => command.StatementLineId).NotEmpty();
        RuleFor(command => command.Quarters).Cascade(CascadeMode.Stop)
            .Must(quarters => quarters is { Count: >= 1 and <= MostQuarters }).WithMessage($"Name 1 to {MostQuarters} quarters.")
            .Must(quarters => quarters!.All(IsWhole)).WithMessage("Give the quarterId, the amount and the rowVersion of each quarter.");
        this.RefuseTenant(command => command.TenantId);
    }

    private static bool IsWhole(FundTaxPaymentQuarterInput? row) =>
        row is { QuarterId: { } id, Amount: not null } && id != Guid.Empty && !string.IsNullOrEmpty(row.RowVersion);
}

public class RecordFundTaxPaymentCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, FlowBookedAt flowBookedAt)
    : IRequestHandler<RecordFundTaxPaymentCommand>
{
    public Task Handle(RecordFundTaxPaymentCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(
            db, currentUser, request.FundId, (fund, token) => RecordAsync(fund, request, token), cancellationToken, requireOpen: false);

    private async Task RecordAsync(ManagedFund fund, RecordFundTaxPaymentCommand request, CancellationToken cancellationToken)
    {
        var settlements = new List<FundTaxSettlement>();
        foreach (var row in request.Quarters!)
        {
            var quarter = await FundTaxQuarterWrites.FindAsync(db, fund, row.QuarterId!.Value, row.RowVersion, cancellationToken);
            settlements.Add(new FundTaxSettlement(quarter, row.Amount!.Value));
        }

        var line = await db.BankStatementLines
                       .SingleOrDefaultAsync(row => row.TenantId == fund.TenantId && row.PublicId == request.StatementLineId, cancellationToken)
                   ?? throw new NotFoundException("Statement line", request.StatementLineId!.Value);
        FundTaxQuarterWrites.Apply(() => settlements.ForEach(row => row.Quarter.EnsurePaymentDue()));
        await EnsureLineOfTheFundAsync(fund, line, cancellationToken);
        var payment = FundTaxQuarterWrites.Apply(() => FundTaxPayment.Of(line, settlements, request.DifferenceReason));
        var account = await LockFundAccountAsync(fund, cancellationToken);

        // R29: it releases the reservation of the tax, so the available cash rule does not stop it.
        var booking = await flowBookedAt.DecideAsync(
            new FlowEntry(account, line.ValueDate, line.PublicId, _ => -payment.Amount), cancellationToken);
        var posted = Transaction.PostFundTaxPayment(account, payment, line, booking.BookedAt);
        db.Transactions.Add(posted);
        await db.SaveChangesAsync(cancellationToken);

        var by = FundChargeWrites.PersonId(currentUser);
        payment.Record(posted.Id, by, booking.Now);
        db.FundTaxPayments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);
        line.MatchToFundTax(account.Id, posted.Id, payment.Id, by, booking.Now);
    }

    /// <summary>400 <c>errors.StatementLineId</c> unless the line is on a bank account of the fund, active or not, in its base
    /// currency.</summary>
    private async Task EnsureLineOfTheFundAsync(ManagedFund fund, BankStatementLine line, CancellationToken cancellationToken)
    {
        var isOfTheFund = await db.ClientMoneyAccounts.AsNoTracking()
            .AnyAsync(row => row.Id == line.ClientMoneyAccountId && row.ManagedFundId == fund.Id, cancellationToken);
        if (!isOfTheFund || line.Currency.Trim() != fund.BaseCurrency.Trim())
        {
            throw ManagedFundRules.Error(nameof(RecordFundTaxPaymentCommand.StatementLineId), FundTaxPayment.CannotPayMessage);
        }
    }

    /// <summary>The Open account of the fund in its base currency, under its lock.</summary>
    private async Task<Account> LockFundAccountAsync(ManagedFund fund, CancellationToken cancellationToken)
    {
        var accounts = db.Accounts.AsNoTracking().Where(row => row.ManagedFundId == fund.Id && row.Currency == fund.BaseCurrency);
        if (await accounts.Select(row => (int?)row.Id).SingleOrDefaultAsync(cancellationToken) is { } id)
        {
            await db.LockAccountAsync(id, cancellationToken);
        }

        return await accounts.SingleOrDefaultAsync(row => row.Status == AccountStatus.Open, cancellationToken)
               ?? throw ManagedFundRules.Error(string.Empty, $"The fund has no open account in {fund.BaseCurrency.Trim()}.");
    }
}
