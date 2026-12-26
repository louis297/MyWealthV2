using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.ManagedFunds.Units;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.ManagedFunds.Charges;

/// <summary>Fund-charges R25: a TenantAdmin has the fund pay what an expense has accrued through the last stored day and was not
/// paid. The request takes no amount.</summary>
[Authorize(Policy = Policies.ManagedFundsManage)]
public sealed record PayFundExpenseCommand(Guid FundId, Guid ExpenseId, Guid? TenantId = null) : IRequest<Guid>;

public class PayFundExpenseCommandValidator : AbstractValidator<PayFundExpenseCommand>
{
    public PayFundExpenseCommandValidator() => this.RefuseTenant(command => command.TenantId);
}

public class PayFundExpenseCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies)
    : IRequestHandler<PayFundExpenseCommand, Guid>
{
    public const string NothingToPayMessage = "Nothing of this expense is accrued and unpaid.";

    public async Task<Guid> Handle(PayFundExpenseCommand request, CancellationToken cancellationToken)
    {
        var id = Guid.Empty;
        await FundChargeWrites.RunAsync(db, currentUser, request.FundId, async (fund, token) =>
        {
            var expense = await db.FundExpenses.AsNoTracking()
                              .SingleOrDefaultAsync(row => row.ManagedFundId == fund.Id && row.PublicId == request.ExpenseId, token)
                          ?? throw new NotFoundException("Fund expense", request.ExpenseId);
            if (expense.Status != FundExpenseStatus.Approved
                || fund.ValuedThrough is not { } through
                || await FundChargePayments.DueAsync(
                    db, fund, expense.Id, through, FundExpenseRules.Decimals(currencies, fund), token) is not { } due)
            {
                throw ManagedFundRules.Error(string.Empty, NothingToPayMessage);
            }

            var payment = FundChargePayment.ForExpense(fund, expense, due.Period, due.Amount, FundChargeWrites.PersonId(currentUser));
            await FundChargePayments.StoreAsync(db, fund, payment, createdBy: null, token);
            id = payment.PublicId;
        }, cancellationToken);
        return id;
    }
}
