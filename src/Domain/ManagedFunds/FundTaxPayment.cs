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

    public const string CannotPayMessage = "This line cannot pay the tax of a fund.";

    private readonly List<FundTaxPaymentPart> _parts = [];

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
    public static FundTaxPayment Of(BankStatementLine line, IReadOnlyCollection<FundTaxSettlement> settlements, string? differenceReason) =>
        throw new NotImplementedException();

    /// <summary>R29: settles the quarters. <paramref name="transactionId"/> is the entry of the line on the account of the fund.</summary>
    public void Record(int transactionId, int byUserId, DateTimeOffset now) => throw new NotImplementedException();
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
