namespace MyWealthV2.Domain.DueDiligence;

/// <summary>Due-diligence-entities R16: the positions each kind of holder has.</summary>
public static class PartyPositions
{
    public static IReadOnlyList<PartyPosition> Of(HolderKind holderKind) => [];
}

/// <summary>
/// Due-diligence-entities R16 to R21: what a related party is to the Customer in one submission: its positions, whether
/// the firm says it is a beneficial owner and on which basis, whether it acts on behalf of the Customer and on what
/// authority, whether it holds the Customer's login, and a note.
/// </summary>
public sealed class PartyStanding : ValueObject
{
    public const int AuthorityMaxLength = 500;

    public const int NoteMaxLength = 1000;

    public const string PositionsMessage = "Positions must name positions of this kind of holder, without a repeat.";

    public const string BeneficialOwnerMessage = "BeneficialOwner must name Ownership, Control or both, without a repeat.";

    public const string BeneficialOwnerPersonMessage = "A beneficial owner is a person.";

    public const string AuthorityWithoutActingMessage = "Authority is given for a party that acts on behalf.";

    public const string AuthorityMessage = "Authority must be at most 500 characters.";

    public const string HoldsLoginMessage = "HoldsLogin names one person who acts on behalf.";

    public const string NoteMessage = "Note must be at most 1000 characters.";

    public const string NothingMessage = "A related party needs a position, a beneficial ownership or an authority to act.";

    private PartyStanding()
    {
    }

    public static PartyStanding Empty { get; } = new();

    public IReadOnlyList<PartyPosition> Positions { get; private init; } = [];

    public IReadOnlyList<BeneficialOwnershipBasis>? BeneficialOwner { get; private init; }

    public bool ActsOnBehalf { get; private init; }

    public string? Authority { get; private init; }

    public bool HoldsLogin { get; private init; }

    public string? Note { get; private init; }

    public bool UnderDueDiligence => false;

    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(
        HolderKind holderKind,
        PartyKind kind,
        IReadOnlyList<PartyPosition> positions,
        IReadOnlyList<BeneficialOwnershipBasis>? beneficialOwner,
        bool actsOnBehalf,
        string? authority,
        bool holdsLogin,
        string? note) => [];

    public static PartyStanding Create(
        HolderKind holderKind,
        PartyKind kind,
        IReadOnlyList<PartyPosition> positions,
        IReadOnlyList<BeneficialOwnershipBasis>? beneficialOwner,
        bool actsOnBehalf,
        string? authority,
        bool holdsLogin,
        string? note) => Empty;

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return string.Join(",", Positions);
        yield return BeneficialOwner is null ? "-" : string.Join(",", BeneficialOwner);
        yield return ActsOnBehalf;
        yield return Authority ?? string.Empty;
        yield return HoldsLogin;
        yield return Note ?? string.Empty;
    }
}
