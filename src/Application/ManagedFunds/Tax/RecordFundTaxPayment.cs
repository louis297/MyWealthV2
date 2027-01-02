using System.Globalization;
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

/// <summary>Fund-tax R29: a person records the bank's line that paid the tax of a quarter to Inland Revenue, or that refunded it. The firm
/// pays outside the platform; the request only joins the platform's amount and the bank's line.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public class RecordFundTaxPaymentCommand : IRequest
{
    /// <summary>The fund from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid FundId { get; set; }

    /// <summary>The quarter from the route. Not read from the body.</summary>
    [JsonIgnore]
    public Guid QuarterId { get; set; }

    public Guid? StatementLineId { get; init; }

    public string? RowVersion { get; init; }

    /// <summary>Present only so that a value for it is refused (R1).</summary>
    public Guid? TenantId { get; init; }
}

public class RecordFundTaxPaymentCommandValidator : AbstractValidator<RecordFundTaxPaymentCommand>
{
    public RecordFundTaxPaymentCommandValidator()
    {
        RuleFor(command => command.StatementLineId).NotEmpty();
        RuleFor(command => command.RowVersion).NotEmpty();
        this.RefuseTenant(command => command.TenantId);
    }
}

public class RecordFundTaxPaymentCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, FlowBookedAt flowBookedAt)
    : IRequestHandler<RecordFundTaxPaymentCommand>
{
    private const string CannotPayMessage = "This line cannot pay the tax of a fund.";

    public Task Handle(RecordFundTaxPaymentCommand request, CancellationToken cancellationToken) =>
        FundChargeWrites.RunAsync(
            db, currentUser, request.FundId, (fund, token) => RecordAsync(fund, request, token), cancellationToken, requireOpen: false);

    private async Task RecordAsync(ManagedFund fund, RecordFundTaxPaymentCommand request, CancellationToken cancellationToken)
    {
        var quarter = await FundTaxQuarterWrites.FindAsync(db, fund, request.QuarterId, request.RowVersion, cancellationToken);
        var line = await db.BankStatementLines
                       .SingleOrDefaultAsync(row => row.TenantId == fund.TenantId && row.PublicId == request.StatementLineId, cancellationToken)
                   ?? throw new NotFoundException("Statement line", request.StatementLineId!.Value);
        FundTaxQuarterWrites.Apply(quarter.EnsurePaymentDue);
        await EnsureLinePaysAsync(fund, quarter, line, cancellationToken);
        var account = await LockFundAccountAsync(fund, cancellationToken);

        var payment = FundTaxPayment.Of(line, [new FundTaxSettlement(quarter, quarter.Outstanding)], null);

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

    /// <summary>400 <c>errors.StatementLineId</c> unless the line is on a bank account of the fund, active or not, in its base currency,
    /// can be this payment, and has its amount.</summary>
    private async Task EnsureLinePaysAsync(ManagedFund fund, FundTaxQuarter quarter, BankStatementLine line, CancellationToken cancellationToken)
    {
        var (payable, currency) = (quarter.TaxPayable!.Value, fund.BaseCurrency.Trim());
        var isOfTheFund = await db.ClientMoneyAccounts.AsNoTracking()
            .AnyAsync(row => row.Id == line.ClientMoneyAccountId && row.ManagedFundId == fund.Id, cancellationToken);
        if (!isOfTheFund || line.Currency.Trim() != currency || !line.CanPayFundTax(payable))
        {
            throw ManagedFundRules.Error(nameof(RecordFundTaxPaymentCommand.StatementLineId), CannotPayMessage);
        }

        if (line.Amount != Math.Abs(payable))
        {
            throw ManagedFundRules.Error(
                nameof(RecordFundTaxPaymentCommand.StatementLineId),
                $"The line is {Money(line.Amount)} {currency} and the tax of this quarter is {Money(Math.Abs(payable))} {currency}.");
        }
    }

    private static string Money(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture);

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
