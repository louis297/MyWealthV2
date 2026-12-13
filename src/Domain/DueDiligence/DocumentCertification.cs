namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-evidence R12: what the firm holds is a copy that a person certified as a true copy. The platform
/// holds no list of trusted referees and checks nothing of what it stores here (R6).
/// </summary>
public sealed class DocumentCertification : ValueObject
{
    public const int CertifierNameMaxLength = 200;

    public const int CapacityMaxLength = 100;

    public const string CertifierNameMessage = "CertifierName is required and must be at most 200 characters.";

    public const string CapacityMessage = "Capacity is required and must be at most 100 characters.";

    public const string CertifiedOnMessage = "CertifiedOn is required and must be a date from 1900-01-01 to the day after the current UTC day.";

    private DocumentCertification(string certifierName, string capacity, DateOnly certifiedOn)
    {
        CertifierName = certifierName;
        Capacity = capacity;
        CertifiedOn = certifiedOn;
    }

    public string CertifierName { get; }

    public string Capacity { get; }

    public DateOnly CertifiedOn { get; }

    /// <summary>The refusals of R12 for the values as sent; empty when they can be stored. <paramref name="today"/> is
    /// the current UTC day.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(
        string? certifierName,
        string? capacity,
        DateOnly? certifiedOn,
        DateOnly today)
    {
        throw new NotImplementedException();
    }

    /// <summary>R12: a certification, its texts trimmed; a refusal throws a <see cref="DomainException"/>.</summary>
    public static DocumentCertification Create(string? certifierName, string? capacity, DateOnly? certifiedOn, DateOnly today)
    {
        throw new NotImplementedException();
    }

    /// <summary>A certification as it was stored, checked when it was written.</summary>
    internal static DocumentCertification FromStored(string certifierName, string capacity, DateOnly certifiedOn) => throw new NotImplementedException();

    protected override IEnumerable<object> GetEqualityComponents()
    {
        throw new NotImplementedException();
    }
}

/// <summary>R11, R12, R25: the bounds of a day a person types.</summary>
public static class EvidenceDays
{
    public static readonly DateOnly Earliest = new(1900, 1, 1);

    /// <summary>The latest expiry date of a document (R11).</summary>
    public static readonly DateOnly LatestExpiry = new(2200, 12, 31);

    /// <summary>A day from 1900-01-01 to the day after <paramref name="today"/>, the current UTC day: a day begins in
    /// New Zealand before it begins in UTC (R25).</summary>
    public static bool IsTypedDay(DateOnly day, DateOnly today) => throw new NotImplementedException();
}
