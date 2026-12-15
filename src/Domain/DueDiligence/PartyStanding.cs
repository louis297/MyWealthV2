namespace MyWealthV2.Domain.DueDiligence;

/// <summary>Due-diligence-entities R16: the positions each kind of holder has.</summary>
public static class PartyPositions
{
    private static readonly PartyPosition[] Trust =
        [PartyPosition.Trustee, PartyPosition.Settlor, PartyPosition.Protector, PartyPosition.Beneficiary];

    private static readonly PartyPosition[] Company =
        [PartyPosition.Director, PartyPosition.Shareholder, PartyPosition.NomineeDirector, PartyPosition.NomineeShareholder];

    /// <summary>The four positions of a trust or of a company; none for an individual.</summary>
    public static IReadOnlyList<PartyPosition> Of(HolderKind holderKind) => holderKind switch
    {
        HolderKind.Trust => Trust,
        HolderKind.Company => Company,
        _ => []
    };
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

    /// <summary>Nothing: the standing of the Customer party, and of a row whose party left the submission.</summary>
    public static PartyStanding Empty { get; } = new();

    /// <summary>R16: none to four positions of the kind of holder, in the order of <see cref="PartyPosition"/>.</summary>
    public IReadOnlyList<PartyPosition> Positions { get; private init; } = [];

    /// <summary>R17: null, or the one or two bases on which the firm says this person is a beneficial owner.</summary>
    public IReadOnlyList<BeneficialOwnershipBasis>? BeneficialOwner { get; private init; }

    /// <summary>R18.</summary>
    public bool ActsOnBehalf { get; private init; }

    /// <summary>R18: on what authority, for a party that acts on behalf.</summary>
    public string? Authority { get; private init; }

    /// <summary>R19: the Customer's login is this person's.</summary>
    public bool HoldsLogin { get; private init; }

    /// <summary>R20.</summary>
    public string? Note { get; private init; }

    /// <summary>R21: a beneficial owner, or a party that acts on behalf.</summary>
    public bool UnderDueDiligence => BeneficialOwner is not null || ActsOnBehalf;

    /// <summary>Whether the standing holds nothing; a related party in a submission always holds something (R20).</summary>
    public bool IsEmpty => Positions.Count == 0 && BeneficialOwner is null && !ActsOnBehalf && Authority is null
                           && !HoldsLogin && Note is null;

    /// <summary>R16 to R20: the refusals of the values as sent, in the order positions, beneficial ownership, authority,
    /// login, note and the party as a whole; empty when they can be stored. No message holds a value that was sent.</summary>
    public static IReadOnlyList<DueDiligenceRefusal> RefusalsOf(
        HolderKind holderKind,
        PartyKind kind,
        IReadOnlyList<PartyPosition> positions,
        IReadOnlyList<BeneficialOwnershipBasis>? beneficialOwner,
        bool actsOnBehalf,
        string? authority,
        bool holdsLogin,
        string? note)
    {
        var refusals = new List<DueDiligenceRefusal>();
        var allowed = PartyPositions.Of(holderKind);
        if (positions.Count > allowed.Count || positions.Distinct().Count() != positions.Count
            || positions.Any(position => !allowed.Contains(position)))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Positions), PositionsMessage));
        }

        if (beneficialOwner is not null)
        {
            if (kind == PartyKind.Entity)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(BeneficialOwner), BeneficialOwnerPersonMessage));
            }
            else if (beneficialOwner.Count is < 1 or > 2 || beneficialOwner.Distinct().Count() != beneficialOwner.Count
                     || beneficialOwner.Any(basis => !Enum.IsDefined(basis)))
            {
                refusals.Add(new DueDiligenceRefusal(nameof(BeneficialOwner), BeneficialOwnerMessage));
            }
        }

        if (PersonParticulars.Normalise(authority) is { } text)
        {
            if (!actsOnBehalf)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(Authority), AuthorityWithoutActingMessage));
            }
            else if (text.Length > AuthorityMaxLength)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(Authority), AuthorityMessage));
            }
        }

        if (holdsLogin && (kind != PartyKind.Person || !actsOnBehalf))
        {
            refusals.Add(new DueDiligenceRefusal(nameof(HoldsLogin), HoldsLoginMessage));
        }

        if (PersonParticulars.Normalise(note) is { Length: > NoteMaxLength })
        {
            refusals.Add(new DueDiligenceRefusal(nameof(Note), NoteMessage));
        }

        if (positions.Count == 0 && beneficialOwner is null && !actsOnBehalf)
        {
            refusals.Add(new DueDiligenceRefusal("Parties", NothingMessage));
        }

        return refusals;
    }

    /// <summary>R16 to R20: the standing, the lists in their order and the texts trimmed; a refusal throws a
    /// <see cref="DomainException"/> with the message of the first.</summary>
    public static PartyStanding Create(
        HolderKind holderKind,
        PartyKind kind,
        IReadOnlyList<PartyPosition> positions,
        IReadOnlyList<BeneficialOwnershipBasis>? beneficialOwner,
        bool actsOnBehalf,
        string? authority,
        bool holdsLogin,
        string? note)
    {
        if (RefusalsOf(holderKind, kind, positions, beneficialOwner, actsOnBehalf, authority, holdsLogin, note)
                is [var refusal, ..])
        {
            throw new DomainException(refusal.Message);
        }

        return FromStored(positions, beneficialOwner, actsOnBehalf, PersonParticulars.Normalise(authority), holdsLogin,
            PersonParticulars.Normalise(note));
    }

    /// <summary>A standing as it was stored, checked when it was written.</summary>
    internal static PartyStanding FromStored(
        IEnumerable<PartyPosition> positions,
        IEnumerable<BeneficialOwnershipBasis>? beneficialOwner,
        bool actsOnBehalf,
        string? authority,
        bool holdsLogin,
        string? note) =>
        new()
        {
            Positions = positions.Order().ToList(),
            BeneficialOwner = beneficialOwner?.Order().ToList(),
            ActsOnBehalf = actsOnBehalf,
            Authority = authority,
            HoldsLogin = holdsLogin,
            Note = note
        };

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
