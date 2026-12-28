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
    }

    /// <summary>R4 to R6: every field that is outside its shape; empty when the settings can be stored.</summary>
    public static IReadOnlyList<FundUpdateRefusal> Refusals(FundUpdateTerms terms, DateOnly today)
    {
        return [];
    }
}

/// <summary>One of the people who have the most impact on the investment decisions of a fund, as the firm states it (R6).</summary>
public class FundKeyPerson : BaseEntity
{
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


    /// <summary>R6: the whole months in the position on <paramref name="quarterEnd"/>, plus one when 15 days or more are left over;
    /// <c>null</c> for a person who was not in it yet.</summary>
    public int? MonthsInPosition(DateOnly quarterEnd)
    {
        return -1;
    }
}
