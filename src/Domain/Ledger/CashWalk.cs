namespace MyWealthV2.Domain.Ledger;

/// <summary>
/// One cash leg on the Account, with what the cash walk needs of its Transaction. <paramref name="TransactionId"/> is the
/// internal <c>Transactions.Id</c>, the second ordering key (ledger-check R4).
/// </summary>
public sealed record CashWalkLeg(
    int TransactionId,
    Guid TransactionPublicId,
    DateTimeOffset BookedAt,
    TransactionType Type,
    decimal Amount);

/// <summary>One step of a cash walk (R14, R16): one Transaction, the sum of its cash legs on the Account, and the
/// balance after it.</summary>
public sealed record CashStep(
    int Sequence,
    int TransactionId,
    Guid TransactionPublicId,
    DateTimeOffset BookedAt,
    TransactionType Type,
    decimal Amount,
    decimal BalanceAfter);

/// <summary>The result of a cash walk (R16): the steps, the balance at the end and the first step below 0, or none.</summary>
public sealed record CashWalkResult(IReadOnlyList<CashStep> Steps, decimal Balance, CashStep? FirstBelowZero)
{
    /// <summary>Backdated-entries R8: the first step at or after the step of <paramref name="transactionId"/> whose
    /// balance is below 0, or none.</summary>
    public CashStep? FirstBelowZeroFrom(int transactionId)
    {
        var from = Steps.ToList().FindIndex(step => step.TransactionId == transactionId);
        return from < 0 ? null : Steps.Skip(from).FirstOrDefault(step => step.BalanceAfter < 0m);
    }

    /// <summary>Reverse-in-any-order R15: the first step that falls after the place (<paramref name="bookedAt"/>, then
    /// <paramref name="transactionId"/>, ledger-check R4) whose balance is below 0, or none. The caller walks the legs
    /// with the original left out (R14).</summary>
    public CashStep? FirstBelowZeroAfter(DateTimeOffset bookedAt, int transactionId) =>
        Steps.FirstOrDefault(step =>
            (step.BookedAt > bookedAt || (step.BookedAt == bookedAt && step.TransactionId > transactionId))
            && step.BalanceAfter < 0m);
}

/// <summary>
/// The cash walk (ledger-check R14–R16): the cash legs of one Account, one step per Transaction, in the order
/// <c>bookedAt</c>, then the internal Transaction id, as booked: a reversed Transaction and a Reversal count, each at
/// its own <c>bookedAt</c>. The balance is not rounded. It reads no clock and no store.
/// </summary>
public static class CashWalk
{
    public static CashWalkResult Walk(IEnumerable<CashWalkLeg> legs)
    {
        // R14: the legs of one Transaction have no order among themselves, so a step is their sum.
        var transactions = legs
            .GroupBy(leg => leg.TransactionId)
            .Select(group => (First: group.First(), Amount: group.Sum(leg => leg.Amount)))
            .OrderBy(row => row.First.BookedAt)
            .ThenBy(row => row.First.TransactionId);

        var balance = 0m;
        CashStep? firstBelowZero = null;
        var steps = new List<CashStep>();
        foreach (var (first, amount) in transactions)
        {
            balance += amount;
            var step = new CashStep(
                steps.Count + 1, first.TransactionId, first.TransactionPublicId, first.BookedAt, first.Type, amount, balance);
            steps.Add(step);
            if (balance < 0m)
            {
                firstBelowZero ??= step;
            }
        }

        return new CashWalkResult(steps, balance, firstBelowZero);
    }
}
