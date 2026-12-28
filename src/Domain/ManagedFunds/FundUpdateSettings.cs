namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>
/// The texts of a fund update that the platform cannot know (docs/features/fund-update.md R4 to R6): at most one record per managed fund,
/// written in place. A document prints them as they are when it is made. Every field is the firm's own text or statement, and the
/// platform checks only its shape.
/// </summary>
public class FundUpdateSettings : BaseEntity
{
    public const int MaxKeyPersonnel = 5;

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
}
