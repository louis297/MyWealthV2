namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-records R11: where a person lives, as 1 to 4 lines and a country code of
/// <see cref="Instruments.Countries"/>. The platform does not check that the address exists.
/// </summary>
public sealed class Address : ValueObject
{
    public const int MaxLines = 4;

    public const int LineMaxLength = 100;

    public const string LinesMessage = "Lines must hold 1 to 4 lines, each of 1 to 100 characters.";

    public const string CountryMessage = "Country must be an ISO 3166-1 alpha-2 country code.";

    private Address(IReadOnlyList<string> lines, string country)
    {
        Lines = lines;
        Country = country;
    }

    public IReadOnlyList<string> Lines { get; }

    public string Country { get; }

    /// <summary>The refusals of R11 for the lines and the country as sent; empty when they can be stored.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(IReadOnlyList<string?>? lines, string? country) =>
        throw new NotImplementedException();

    /// <summary>The address of R11, trimmed, the country upper case; a refusal throws a <see cref="DomainException"/>.</summary>
    public static Address Create(IReadOnlyList<string?>? lines, string? country) =>
        throw new NotImplementedException();

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return Country;
        foreach (var line in Lines)
        {
            yield return line;
        }
    }
}
