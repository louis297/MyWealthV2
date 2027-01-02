using System.Globalization;
using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>What a payment settles of one quarter (docs/features/fund-tax.md R29): a size, above 0, whichever way the money goes.</summary>
public sealed record FundTaxSettlement(FundTaxQuarter Quarter, decimal Amount);

/// <summary>
/// One line of the bank account of a managed fund that paid its tax to Inland Revenue, or brought a refund (docs/features/fund-tax.md R29,
/// R46): what it settles of one or more quarters, and the difference of the line from their net, with the reason a person gave. Every amount
/// is above 0 for money to Inland Revenue and below 0 for money from it. In NZD. Never changed after it is stored.
/// </summary>
public class FundTaxPayment : BaseEntity
{
    public const int DifferenceReasonMaxLength = 200;

    /// <summary>R46: what a payment to Inland Revenue may settle beyond the money of its line.</summary>
    public const decimal LargestShortfall = 1.00m;

    /// <summary>The field of the request that names the quarters and their amounts.</summary>
    public const string QuartersField = "Quarters";

    public const string CannotPayMessage = "This line cannot pay the tax of a fund.";

    private readonly List<FundTaxPaymentPart> _parts = [];
    private IReadOnlyCollection<FundTaxSettlement> _settlements = [];

    private FundTaxPayment()
    {
    }

    public Guid PublicId { get; private set; }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public int StatementLineId { get; private set; }

    public int TransactionId { get; private set; }

    /// <summary>What the line moved.</summary>
    public decimal Amount { get; private set; }

    /// <summary>R46: <see cref="Amount"/> less the net of the parts. Above 0 the fund paid more, or received less, than the tax.</summary>
    public decimal Difference { get; private set; }

    public string? DifferenceReason { get; private set; }

    public int RecordedByUserId { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public IReadOnlyList<FundTaxPaymentPart> Parts => _parts;

    /// <summary>R29, R46: the payment of <paramref name="line"/> for <paramref name="settlements"/>, when it may be one. Nothing is settled
    /// before <see cref="Record"/>.</summary>
    public static FundTaxPayment Of(BankStatementLine line, IReadOnlyCollection<FundTaxSettlement> settlements, string? differenceReason)
    {
        ArgumentNullException.ThrowIfNull(line);
        ArgumentNullException.ThrowIfNull(settlements);
        EnsureQuarters(settlements);
        var net = settlements.Sum(Signed);
        if (net == 0m)
        {
            throw Refused(QuartersField, "These amounts cancel each other out, and a line of the bank has an amount.");
        }

        if (!line.CanPayFundTax(net))
        {
            throw Refused(nameof(StatementLineId), CannotPayMessage);
        }

        var currency = line.Currency.Trim();
        var amount = net > 0m ? line.Amount : -line.Amount;
        var difference = amount - net;
        if (amount > 0m && difference < -LargestShortfall)
        {
            throw Refused(
                QuartersField,
                $"The line is {Money(amount)} {currency}, and a payment settles at most {Money(LargestShortfall)} {currency} more than its line. "
                + $"These amounts are {Money(net)} {currency}.");
        }

        var quarter = settlements.First().Quarter;
        var payment = new FundTaxPayment
        {
            PublicId = Guid.NewGuid(),
            TenantId = quarter.TenantId,
            ManagedFundId = quarter.ManagedFundId,
            StatementLineId = line.Id,
            Amount = amount,
            Difference = difference,
            DifferenceReason = ReasonOf(difference, differenceReason, currency),
            _settlements = settlements
        };
        payment._parts.AddRange(settlements.Select(row => FundTaxPaymentPart.Of(row.Quarter, Signed(row))));
        return payment;
    }

    /// <summary>R29: settles the quarters. <paramref name="transactionId"/> is the entry of the line on the account of the fund.</summary>
    public void Record(int transactionId, int byUserId, DateTimeOffset now)
    {
        if (TransactionId != 0)
        {
            throw new DomainException("A fund tax payment is recorded once.");
        }

        foreach (var (quarter, amount) in _settlements)
        {
            quarter.Settle(amount, now);
        }

        TransactionId = transactionId;
        RecordedByUserId = byUserId;
        RecordedAt = now;
    }

    /// <summary>R29: quarters of one fund that wait for a payment, each once, each for no more than is outstanding.</summary>
    private static void EnsureQuarters(IReadOnlyCollection<FundTaxSettlement> settlements)
    {
        if (settlements.Count == 0)
        {
            throw Refused(QuartersField, "Name at least one quarter.");
        }

        if (settlements.Select(row => row.Quarter.PublicId).Distinct().Count() != settlements.Count)
        {
            throw Refused(QuartersField, "A quarter is named twice.");
        }

        if (settlements.Select(row => (row.Quarter.TenantId, row.Quarter.ManagedFundId)).Distinct().Count() != 1)
        {
            throw new DomainException("A payment settles the tax of one fund.");
        }

        foreach (var (quarter, amount) in settlements)
        {
            quarter.EnsurePaymentDue();
            if (amount <= 0m || decimal.Round(amount, 2) != amount)
            {
                throw Refused(QuartersField, "An amount must be above 0, with at most 2 decimals.");
            }

            if (amount > quarter.Outstanding)
            {
                throw Refused(
                    QuartersField,
                    $"{Money(amount)} {FundTaxSettings.Currency} is more than the {Money(quarter.Outstanding)} {FundTaxSettings.Currency} outstanding of "
                    + $"quarter {quarter.Quarter} of tax year {quarter.TaxYear}.");
            }
        }
    }

    /// <summary>R46: a reason if and only if there is a difference.</summary>
    private static string? ReasonOf(decimal difference, string? reason, string currency)
    {
        var text = reason?.Trim() ?? string.Empty;
        if (difference == 0m)
        {
            return text.Length == 0 ? null : throw Refused(nameof(DifferenceReason), "This payment has no difference to explain.");
        }

        return text.Length switch
        {
            0 => throw Refused(nameof(DifferenceReason), $"Give a reason for the difference of {Money(Math.Abs(difference))} {currency}."),
            > DifferenceReasonMaxLength => throw Refused(
                nameof(DifferenceReason), $"DifferenceReason must be 1 to {DifferenceReasonMaxLength} characters."),
            _ => text
        };
    }

    /// <summary>The amount of a settlement with the sign of the tax of its quarter.</summary>
    private static decimal Signed(FundTaxSettlement settlement) =>
        settlement.Quarter.TaxPayable > 0m ? settlement.Amount : -settlement.Amount;

    private static FundTaxPaymentFieldException Refused(string field, string message) => new(field, message);

    private static string Money(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture);
}

/// <summary>Fund-tax R29: what a payment settled of one quarter, with the sign of the tax of that quarter.</summary>
public class FundTaxPaymentPart
{
    private FundTaxPaymentPart()
    {
    }

    public int Id { get; private set; }

    public int TenantId { get; private set; }

    public int FundTaxPaymentId { get; private set; }

    public int FundTaxQuarterId { get; private set; }

    public decimal Amount { get; private set; }

    internal static FundTaxPaymentPart Of(FundTaxQuarter quarter, decimal amount) =>
        new() { TenantId = quarter.TenantId, FundTaxQuarterId = quarter.Id, Amount = amount };
}
