namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>Every field of the fund update settings of a fund, as a write sends them (docs/features/fund-update.md R4 to R6). A field that
/// is missing where it has to be is <c>null</c> here, and refused.</summary>
public sealed record FundUpdateTerms(
    string? SchemeName = null,
    string? Description = null,
    string? RiskProfileUrl = null,
    string? OfferRegisterUrl = null,
    string? CurrencyHedging = null,
    string? Notes = null,
    IReadOnlyList<KeyPersonTerms>? KeyPersonnel = null,
    StatedRiskTerms? StatedRiskCategory = null,
    bool PreparedUnderActStated = false);

/// <summary>R6: a person as a write sends them.</summary>
public sealed record KeyPersonTerms(string? Name, string? Position, DateOnly? PositionSince, OtherPositionTerms? OtherPosition = null);

/// <summary>R6: the previous position of a person, or another one they hold now.</summary>
public sealed record OtherPositionTerms(string? Title, string? Organisation, decimal? Months, bool? Current);

/// <summary>R27: the risk category that the firm worked out itself, and what it rests on.</summary>
public sealed record StatedRiskTerms(decimal? Category, string? Basis);

/// <summary>A field of the settings that is outside its shape.</summary>
public sealed record FundUpdateRefusal(string Field, string Message);

/// <summary>
/// The texts of a fund update that the platform cannot know (docs/features/fund-update.md R4 to R6): at most one record per managed fund,
/// written in place. A document prints them as they are when it is made. Every field is the firm's own text or statement, and the
/// platform checks only its shape.
/// </summary>
public class FundUpdateSettings : BaseEntity
{
    public const int MaxKeyPersonnel = 5;
    public const int MaxUrlLength = 300;
    public const int MaxOtherMonths = 1_200;
    public const string KeyPersonnelMessage = "KeyPersonnel lists at most 5 people.";

    private readonly List<FundKeyPerson> _keyPersonnel = [];

    private FundUpdateSettings()
    {
    }

    public int TenantId { get; private set; }

    public int ManagedFundId { get; private set; }

    public string? SchemeName { get; private set; }

    public string? Description { get; private set; }

    public string? RiskProfileUrl { get; private set; }

    public string? OfferRegisterUrl { get; private set; }

    public string? CurrencyHedging { get; private set; }

    public string? Notes { get; private set; }

    /// <summary>R27: the category the firm worked out itself, with what it rests on; both or neither.</summary>
    public int? StatedRiskCategory { get; private set; }

    public string? StatedRiskBasis { get; private set; }

    /// <summary>R35: the firm states that it prepares the fund updates in accordance with the Act.</summary>
    public bool PreparedUnderActStated { get; private set; }

    public int UpdatedByUserId { get; private set; }

    /// <summary>The name as it was then.</summary>
    public string UpdatedByName { get; private set; } = string.Empty;

    public DateTimeOffset UpdatedAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    /// <summary>R6: in the order they were sent.</summary>
    public IReadOnlyList<FundKeyPerson> KeyPersonnel => _keyPersonnel;

    /// <summary>R5: the first write of a fund.</summary>
    public static FundUpdateSettings First(
        ManagedFund fund, FundUpdateTerms terms, int byUserId, string byName, DateOnly today, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(fund);
        var settings = new FundUpdateSettings { TenantId = fund.TenantId, ManagedFundId = fund.Id };
        settings.Write(terms, byUserId, byName, today, now);
        return settings;
    }

    /// <summary>R5: replaces every field, and keeps who wrote them and when. A person keeps the row of their place in the list.</summary>
    public void Write(FundUpdateTerms terms, int byUserId, string byName, DateOnly today, DateTimeOffset now)
    {
        if (Refusals(terms, today) is [var first, ..])
        {
            throw new DomainException(first.Message);
        }

        SchemeName = terms.SchemeName?.Trim();
        Description = terms.Description?.Trim();
        RiskProfileUrl = terms.RiskProfileUrl;
        OfferRegisterUrl = terms.OfferRegisterUrl;
        CurrencyHedging = terms.CurrencyHedging?.Trim();
        Notes = terms.Notes?.Trim();
        StatedRiskCategory = (int?)terms.StatedRiskCategory?.Category;
        StatedRiskBasis = terms.StatedRiskCategory?.Basis?.Trim();
        PreparedUnderActStated = terms.PreparedUnderActStated;
        (UpdatedByUserId, UpdatedByName, UpdatedAt) = (byUserId, byName, now);
        var people = terms.KeyPersonnel ?? [];
        _keyPersonnel.RemoveAll(person => person.Position > people.Count);
        for (var position = 1; position <= people.Count; position++)
        {
            var person = _keyPersonnel.Find(row => row.Position == position);
            if (person is null)
            {
                _keyPersonnel.Add(person = FundKeyPerson.At(TenantId, position));
            }

            person.Set(people[position - 1]);
        }

        _keyPersonnel.Sort((left, right) => left.Position.CompareTo(right.Position));
    }

    /// <summary>R4 to R6: every field that is outside its shape; empty when the settings can be stored.</summary>
    public static IReadOnlyList<FundUpdateRefusal> Refusals(FundUpdateTerms terms, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(terms);
        var refusals = new List<FundUpdateRefusal>();
        Text(nameof(SchemeName), terms.SchemeName, 200);
        Text(nameof(Description), terms.Description, 1_000);
        Url(nameof(RiskProfileUrl), terms.RiskProfileUrl);
        Url(nameof(OfferRegisterUrl), terms.OfferRegisterUrl);
        Text(nameof(CurrencyHedging), terms.CurrencyHedging, 500);
        Text(nameof(Notes), terms.Notes, 2_000);
        if (terms.StatedRiskCategory is { } stated)
        {
            Whole($"{nameof(StatedRiskCategory)}.Category", stated.Category, 1, 7);
            Text($"{nameof(StatedRiskCategory)}.Basis", stated.Basis, 1_000, required: true);
        }

        var people = terms.KeyPersonnel ?? [];
        if (people.Count > MaxKeyPersonnel)
        {
            refusals.Add(new FundUpdateRefusal(nameof(KeyPersonnel), KeyPersonnelMessage));
            return refusals;
        }

        for (var index = 0; index < people.Count; index++)
        {
            Person($"{nameof(KeyPersonnel)}[{index}]", people[index]);
        }

        return refusals;

        void Person(string at, KeyPersonTerms person)
        {
            Text($"{at}.Name", person.Name, 200, required: true);
            Text($"{at}.Position", person.Position, 200, required: true);
            if (person.PositionSince is not { } since || since > today)
            {
                refusals.Add(new FundUpdateRefusal($"{at}.PositionSince", "PositionSince must be a day on or before today (UTC)."));
            }

            if (person.OtherPosition is not { } other)
            {
                return;
            }

            Text($"{at}.OtherPosition.Title", other.Title, 200, required: true);
            Text($"{at}.OtherPosition.Organisation", other.Organisation, 200, required: true);
            Whole($"{at}.OtherPosition.Months", other.Months, 0, MaxOtherMonths);
            if (other.Current is null)
            {
                refusals.Add(new FundUpdateRefusal($"{at}.OtherPosition.Current", "Current is required: true or false."));
            }
        }

        void Text(string field, string? value, int maxLength, bool required = false)
        {
            if (value is null ? required : value.Trim().Length is 0 || value.Trim().Length > maxLength)
            {
                refusals.Add(new FundUpdateRefusal(field, $"{NameOf(field)} must be 1 to {maxLength:N0} characters."));
            }
        }

        void Url(string field, string? value)
        {
            if (value is not null
                && (value.Length > MaxUrlLength || !Uri.TryCreate(value, UriKind.Absolute, out var url) || url.Scheme != Uri.UriSchemeHttps))
            {
                refusals.Add(new FundUpdateRefusal(field, $"{field} must be an https address of at most {MaxUrlLength} characters."));
            }
        }

        void Whole(string field, decimal? value, int least, int most)
        {
            if (value is null || value < least || value > most || value != decimal.Truncate(value.Value))
            {
                refusals.Add(new FundUpdateRefusal(field, $"{NameOf(field)} must be a whole number from {least:N0} to {most:N0}."));
            }
        }

        static string NameOf(string field) => field[(field.LastIndexOf('.') + 1)..];
    }
}

/// <summary>One of the people who have the most impact on the investment decisions of a fund, as the firm states it (R6).</summary>
public class FundKeyPerson : BaseEntity
{
    private const int DaysThatCountAsAMonth = 15;

    private FundKeyPerson()
    {
    }

    public int TenantId { get; private set; }

    public int FundUpdateSettingsId { get; private set; }

    /// <summary>1 to 5: the place in the list.</summary>
    public int Position { get; private set; }

    public string Name { get; private set; } = string.Empty;

    /// <summary>What the person is in the firm.</summary>
    public string Title { get; private set; } = string.Empty;

    public DateOnly PositionSince { get; private set; }

    /// <summary>With the three below: a previous position, or another one held now. All or none.</summary>
    public string? OtherTitle { get; private set; }

    public string? OtherOrganisation { get; private set; }

    public int? OtherMonths { get; private set; }

    public bool? OtherIsCurrent { get; private set; }

    internal static FundKeyPerson At(int tenantId, int position) => new() { TenantId = tenantId, Position = position };

    internal void Set(KeyPersonTerms terms)
    {
        Name = terms.Name!.Trim();
        Title = terms.Position!.Trim();
        PositionSince = terms.PositionSince!.Value;
        OtherTitle = terms.OtherPosition?.Title!.Trim();
        OtherOrganisation = terms.OtherPosition?.Organisation!.Trim();
        OtherMonths = (int?)terms.OtherPosition?.Months;
        OtherIsCurrent = terms.OtherPosition?.Current;
    }

    /// <summary>R6: the whole months in the position on <paramref name="quarterEnd"/>, plus one when 15 days or more are left over;
    /// <c>null</c> for a person who was not in it yet.</summary>
    public int? MonthsInPosition(DateOnly quarterEnd)
    {
        if (PositionSince > quarterEnd)
        {
            return null;
        }

        var months = ((quarterEnd.Year - PositionSince.Year) * 12) + quarterEnd.Month - PositionSince.Month;
        if (PositionSince.AddMonths(months) > quarterEnd)
        {
            months--;
        }

        return quarterEnd.DayNumber - PositionSince.AddMonths(months).DayNumber >= DaysThatCountAsAMonth ? months + 1 : months;
    }
}
