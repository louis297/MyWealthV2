using Microsoft.EntityFrameworkCore;
using MyWealthV2.Simulator.Data;

namespace MyWealthV2.Simulator.Bank;

/// <summary>Fund-dealing R31: a payment whose payee is another account of the simulator bank also moves that account.</summary>
public static class BankTransfers
{
    /// <summary>The account that <paramref name="payment"/> pays, when the bank holds it in the payer's currency.</summary>
    public static async Task<int?> PayeeAccountIdAsync(
        SimulatorDbContext db, BankPayment payment, BankAccount payer, CancellationToken cancellationToken) =>
        payment.PayeeAccountNumber is null
            ? null
            : await db.BankAccounts.AsNoTracking()
                .Where(row => row.AccountNumber == payment.PayeeAccountNumber && row.Currency == payer.Currency)
                .Select(row => (int?)row.Id)
                .SingleOrDefaultAsync(cancellationToken);

    /// <summary>The credit line with which <paramref name="payment"/> arrived, while it can still be taken back.</summary>
    public static async Task<BankLine?> ArrivalAsync(
        SimulatorDbContext db, BankPayment payment, BankAccount payer, CancellationToken cancellationToken)
    {
        if (await PayeeAccountIdAsync(db, payment, payer, cancellationToken) is not int payeeId)
        {
            return null;
        }

        var line = await db.BankLines.AsNoTracking().SingleOrDefaultAsync(
            row => row.BankAccountId == payeeId && row.Direction == BankLine.CreditDirection && row.ReturnOfLineId == null
                   && row.EndToEndId == payment.InstructionId && row.PayerAccount == payer.AccountNumber, cancellationToken);
        return line is not null && await BankReturns.IsReturnableAsync(db, line, cancellationToken) ? line : null;
    }
}
