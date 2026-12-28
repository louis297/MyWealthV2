using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.CorporateActions;
using MyWealthV2.Application.ManagedFunds.Charges;
using MyWealthV2.Application.ManagedFunds.PricingErrors;
using MyWealthV2.Application.ManagedFunds.Tax;
using MyWealthV2.Application.Orders;
using MyWealthV2.Application.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.Accounts.Commands.CloseAccount;

[Authorize(Policy = Policies.AccountsManage)]
public class CloseAccountCommand : IRequest
{
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

public class CloseAccountCommandValidator : AbstractValidator<CloseAccountCommand>
{
    public CloseAccountCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
    }
}

public class CloseAccountCommandHandler(
    IApplicationDbContext db, ICurrentUser currentUser, ICurrencyCatalog currencies, TimeProvider time)
    : IRequestHandler<CloseAccountCommand>
{
    public async Task Handle(CloseAccountCommand request, CancellationToken cancellationToken)
    {
        var account = await AccountScope.Writable(db, currentUser)
                          .SingleOrDefaultAsync(row => row.PublicId == request.Id, cancellationToken)
                      ?? throw new NotFoundException("Account", request.Id);

        var expected = Convert.ToBase64String(account.RowVersion ?? []);
        if (!string.Equals(expected, request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        // Account closure R22: an Open Custodial account is closed only by an account closure, for every caller.
        // A Closed one is still 204 (accounts R12). A fund account has no Customer to pay out to: it is closed here, empty
        // (managed-funds R14).
        if (account.CustodyMode == CustodyMode.Custodial && !account.IsFundAccount && account.Status == AccountStatus.Open)
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, "A Custodial account is closed with an account closure.")
            ]);
        }

        await db.ExecuteInTransactionAsync(async token =>
        {
            await db.LockAccountAsync(account.Id, token);
            var cashSum = await TransactionCash.SumAsync(db, account.Id, token);
            if (cashSum != 0m)
            {
                throw new ValidationException([
                    new ValidationFailure(string.Empty, "Cannot close an account while the cash balance is not zero.")
                ]);
            }

            if (await db.Holdings.AnyAsync(row => row.AccountId == account.Id, token))
            {
                throw new ValidationException([
                    new ValidationFailure(string.Empty, "Cannot close an account while a holding remains.")
                ]);
            }

            if (account.IsFundAccount)
            {
                await EnsureNothingWaitsAsync(account.Id, token);
                await EnsureNobodyHasAPartAsync(account, token);
            }

            account.Close();
            await db.SaveChangesAsync(token);
        }, cancellationToken);
    }

    /// <summary>Fund-dealing R36: the account in the base currency of the fund takes and pays the money of its unit holders.
    /// Fund-charges R35: and it pays the fund's charges.</summary>
    private async Task EnsureNobodyHasAPartAsync(Account account, CancellationToken cancellationToken)
    {
        var fund = await db.ManagedFunds.AsNoTracking().SingleAsync(row => row.Id == account.ManagedFundId, cancellationToken);
        if (fund.BaseCurrency.Trim() != account.Currency.Trim())
        {
            return;
        }

        var unitsOnIssue = await db.UnitRegisterLines
            .Where(row => row.ManagedFundId == fund.Id)
            .SumAsync(row => row.Kind == UnitRegisterLineKind.Issue ? row.Units : -row.Units, cancellationToken);
        if (unitsOnIssue != 0m)
        {
            throw StaysOpen("the fund has units on issue");
        }

        if (await db.DealingInstructions.AnyAsync(
                row => row.ManagedFundId == fund.Id && row.Status == DealingInstructionStatus.Waiting, cancellationToken))
        {
            throw StaysOpen("an application or a redemption of the fund waits");
        }

        if (await db.DealingSettlements.AnyAsync(
                row => row.ManagedFundId == fund.Id && row.Status != DealingSettlementStatus.Completed, cancellationToken))
        {
            throw StaysOpen("a dealing settlement of the fund is not completed");
        }

        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        if (await db.FundExpenses.AnyAsync(
                row => row.ManagedFundId == fund.Id && row.Status == FundExpenseStatus.Approved && row.LastDay >= today, cancellationToken))
        {
            throw StaysOpen("an expense of the fund still accrues");
        }

        if (await FundChargePayments.AnyOwedAsync(db, fund, FundExpenseRules.Decimals(currencies, fund), cancellationToken))
        {
            throw StaysOpen("the fund owes fund charges");
        }

        // Fund-pricing-errors R45: the money of the firm and of the unit holders goes through this account.
        if (await db.PricingErrors.Where(row => row.ManagedFundId == fund.Id).AnyAsync(PricingErrorReader.IsOpen(db), cancellationToken))
        {
            throw StaysOpen("a pricing error of the fund is open");
        }

        // Fund-tax R34: and so does the tax of the unit holders.
        if (await db.FundTaxQuarters.Where(row => row.ManagedFundId == fund.Id).AnyAsync(FundTaxQuarterReader.IsOpen, cancellationToken))
        {
            throw StaysOpen("tax of the fund is not applied or not paid");
        }

        static ValidationException StaysOpen(string reason) =>
            new([new ValidationFailure(string.Empty, $"Cannot close an account while {reason}.")]);
    }

    /// <summary>Managed-funds R14: a fund account with a live order or a <c>Pending</c> entitlement stays Open.</summary>
    private async Task EnsureNothingWaitsAsync(int accountId, CancellationToken cancellationToken)
    {
        if (await OrderReservations.HasLiveOrderAsync(db, accountId, cancellationToken))
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, "Cannot close an account while it has an open order.")
            ]);
        }

        if (await PendingDividends.AnyAsync(db, accountId, cancellationToken))
        {
            throw new ValidationException([
                new ValidationFailure(string.Empty, "Cannot close an account while a dividend waits to be posted.")
            ]);
        }
    }
}
