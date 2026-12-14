using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-records §4.4: the relationship of a submission, why the Customer is with the firm. Each part may be
/// <c>null</c>; a text that is empty after trimming is <c>null</c>. The platform holds no list of purposes or sources.
/// </summary>
public sealed class DueDiligenceRelationship : ValueObject
{
    public const int TextMaxLength = 1000;

    /// <summary>R16: an expected deposit is below this amount.</summary>
    public const decimal AmountLimit = 1_000_000_000_000m;

    public const string AmountMessage = "Amount must be 0 or more, below 1,000,000,000,000, with at most 4 decimal places.";

    private DueDiligenceRelationship(
        string? purpose,
        string? sourceOfFunds,
        Money? expectedDeposits,
        string? expectedActivity,
        string? sourceOfWealth)
    {
        Purpose = purpose;
        SourceOfFunds = sourceOfFunds;
        ExpectedDeposits = expectedDeposits;
        ExpectedActivity = expectedActivity;
        SourceOfWealth = sourceOfWealth;
    }

    /// <summary>A relationship with nothing provided.</summary>
    public static DueDiligenceRelationship Empty { get; } = new(null, null, null, null, null);

    public string? Purpose { get; }

    public string? SourceOfFunds { get; }

    public Money? ExpectedDeposits { get; }

    public string? ExpectedActivity { get; }

    /// <summary>Due-diligence-enhanced R10: where the whole of the Customer's wealth comes from, at either level.</summary>
    public string? SourceOfWealth { get; }

    /// <summary>R14, R15, R17: the refusal of one text of the relationship, at <paramref name="field"/>, or <c>null</c>.</summary>
    public static DueDiligenceRefusal? TextRefusalOf(string field, string? text) =>
        PersonParticulars.Normalise(text) is { Length: > TextMaxLength }
            ? new DueDiligenceRefusal(field, $"{field} must be at most {TextMaxLength} characters.")
            : null;

    /// <summary>R16: the refusal of the amount of the expected deposits, or <c>null</c>.</summary>
    public static DueDiligenceRefusal? AmountRefusalOf(decimal amount) =>
        amount < 0m || amount >= AmountLimit || amount != decimal.Round(amount, 4)
            ? new DueDiligenceRefusal("Amount", AmountMessage)
            : null;

    /// <summary>R14 to R17, due-diligence-enhanced R10: the relationship, the texts trimmed and an empty one as <c>null</c>; a refusal throws a
    /// <see cref="DomainException"/>. Whether the currency is enabled is the caller's.</summary>
    public static DueDiligenceRelationship Create(
        string? purpose,
        string? sourceOfFunds,
        Money? expectedDeposits,
        string? expectedActivity,
        string? sourceOfWealth = null)
    {
        var refusal = TextRefusalOf(nameof(Purpose), purpose)
                      ?? TextRefusalOf(nameof(SourceOfFunds), sourceOfFunds)
                      ?? TextRefusalOf(nameof(ExpectedActivity), expectedActivity)
                      ?? TextRefusalOf(nameof(SourceOfWealth), sourceOfWealth)
                      ?? (expectedDeposits is null ? null : AmountRefusalOf(expectedDeposits.Amount));
        if (refusal is not null)
        {
            throw new DomainException(refusal.Message);
        }

        return new DueDiligenceRelationship(
            PersonParticulars.Normalise(purpose),
            PersonParticulars.Normalise(sourceOfFunds),
            expectedDeposits,
            PersonParticulars.Normalise(expectedActivity),
            PersonParticulars.Normalise(sourceOfWealth));
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Purpose ?? string.Empty;
        yield return SourceOfFunds ?? string.Empty;
        yield return (object?)ExpectedDeposits ?? string.Empty;
        yield return ExpectedActivity ?? string.Empty;
        yield return SourceOfWealth ?? string.Empty;
    }
}
