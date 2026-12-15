using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-records R6, R13: one whole set of what the firm holds for a record, the particulars of each party and
/// the relationship, numbered from 1. Due-diligence-decision R4, R9 to R12, R20: it has a status; only one in
/// preparation is written, and a decided one keeps its content, who submitted and decided it with their names as they
/// were, the rating and the Adviser of that day, and the verifications it rests on.
/// </summary>
public class DueDiligenceSubmission : BaseAuditableEntity
{
    private readonly List<DueDiligenceSubmissionParty> _parties = [];
    private readonly List<DueDiligencePersonParticulars> _particulars = [];
    private readonly List<DueDiligenceEntityParticulars> _entityParticulars = [];
    private readonly List<DueDiligenceSubmissionVerification> _restsOn = [];
    private readonly List<DueDiligenceSubmissionReviewReason> _answers = [];

    private DueDiligenceSubmission()
    {
    }

    public int TenantId { get; private set; }

    public int RecordId { get; private set; }

    public int Number { get; private set; }

    public DueDiligenceSubmissionStatus Status { get; private set; }

    public string? Purpose { get; private set; }

    public string? SourceOfFunds { get; private set; }

    public decimal? ExpectedDepositsAmount { get; private set; }

    public string? ExpectedDepositsCurrency { get; private set; }

    public string? ExpectedActivity { get; private set; }

    /// <summary>Due-diligence-enhanced R10.</summary>
    public string? SourceOfWealth { get; private set; }

    /// <summary>Due-diligence-enhanced R8: the reason of the enhanced part; set exactly when there is one.</summary>
    public string? EnhancedReason { get; private set; }

    public bool CircumstanceHighRiskCountry { get; private set; }

    public bool CircumstancePoliticallyExposedPerson { get; private set; }

    public bool CircumstanceUnusualTransactions { get; private set; }

    public bool CircumstanceAssessedRisk { get; private set; }

    /// <summary>Due-diligence-entities R25.</summary>
    public bool CircumstancePersonalAssetVehicle { get; private set; }

    /// <summary>Due-diligence-entities R25.</summary>
    public bool CircumstanceNomineeArrangement { get; private set; }

    /// <summary>Due-diligence-entities R27: why the firm is satisfied without verifying the address and the source, or
    /// null.</summary>
    public string? RiskMitigated { get; private set; }

    public bool ExaminesSourceOfWealth { get; private set; }

    public bool ExaminesSourceOfFunds { get; private set; }

    /// <summary>Due-diligence-enhanced R6: the enhanced part, or null.</summary>
    public EnhancedDueDiligence? Enhanced => EnhancedReason is { } reason
        ? EnhancedDueDiligence.Create(
            new (bool Set, EnhancedCircumstance Circumstance)[]
                {
                    (CircumstanceHighRiskCountry, EnhancedCircumstance.HighRiskCountry),
                    (CircumstancePoliticallyExposedPerson, EnhancedCircumstance.PoliticallyExposedPerson),
                    (CircumstanceUnusualTransactions, EnhancedCircumstance.UnusualTransactions),
                    (CircumstanceAssessedRisk, EnhancedCircumstance.AssessedRisk),
                    (CircumstancePersonalAssetVehicle, EnhancedCircumstance.PersonalAssetVehicle),
                    (CircumstanceNomineeArrangement, EnhancedCircumstance.NomineeArrangement)
                }
                .Where(entry => entry.Set).Select(entry => entry.Circumstance).ToList(),
            reason,
            new (bool Set, ExaminedSource Source)[]
                {
                    (ExaminesSourceOfWealth, ExaminedSource.SourceOfWealth),
                    (ExaminesSourceOfFunds, ExaminedSource.SourceOfFunds)
                }
                .Where(entry => entry.Set).Select(entry => entry.Source).ToList(),
            RiskMitigated)
        : null;

    /// <summary>Due-diligence-enhanced R17, due-diligence-entities R30: what this submission's level asks to be
    /// verified on <paramref name="party"/>, in the order of <see cref="VerifiedParticular"/>. Every level asks a person
    /// under due diligence for the name and the date of birth, an entity that is the Customer for the name and the
    /// structure, an entity that acts on behalf for the name, and a party that acts on behalf for its authority; the
    /// enhanced level also asks each of them for the address and the Customer party for each examined source, unless the
    /// firm stated R27. A related party that is not under due diligence, and a party not in the submission, are asked for
    /// nothing.</summary>
    public IReadOnlyList<VerifiedParticular> AsksFor(DueDiligenceParty party)
    {
        if (!Holds(party))
        {
            return [];
        }

        var customer = party.Role == PartyRole.Customer;
        var standing = StandingOf(party) ?? PartyStanding.Empty;
        if (!customer && !standing.UnderDueDiligence)
        {
            return [];
        }

        var asks = new List<VerifiedParticular>(6) { VerifiedParticular.Name };
        if (party.Kind == PartyKind.Person)
        {
            asks.Add(VerifiedParticular.DateOfBirth);
        }

        // Due-diligence-entities R27: with the statement, the enhanced level asks for no address and no source.
        if (Enhanced is { RiskMitigated: null } enhanced)
        {
            asks.Add(VerifiedParticular.Address);
            if (customer)
            {
                if (enhanced.ExaminesSource(ExaminedSource.SourceOfWealth))
                {
                    asks.Add(VerifiedParticular.SourceOfWealth);
                }

                if (enhanced.ExaminesSource(ExaminedSource.SourceOfFunds))
                {
                    asks.Add(VerifiedParticular.SourceOfFunds);
                }
            }
        }

        if (customer && party.Kind == PartyKind.Entity)
        {
            asks.Add(VerifiedParticular.Structure);
        }

        if (standing.ActsOnBehalf)
        {
            asks.Add(VerifiedParticular.Authority);
        }

        return asks;
    }

    /// <summary>Due-diligence-entities R29: what <paramref name="party"/> holds in this submission that a verification
    /// may verify.</summary>
    public PartyParticulars PartyParticularsOf(DueDiligenceParty party) =>
        new(
            party.Kind == PartyKind.Person ? ParticularsOf(party) : null,
            party.Kind == PartyKind.Entity ? EntityOf(party) ?? DueDiligence.EntityParticulars.Empty : null,
            StandingOf(party)?.Authority);

    /// <summary>Due-diligence-enhanced R4: <c>Enhanced</c> when it has an enhanced part, else <c>Standard</c>.</summary>
    public DueDiligenceLevel PreparedLevel =>
        EnhancedReason is null ? DueDiligenceLevel.Standard : DueDiligenceLevel.Enhanced;

    public int UpdatedByUserId { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public int? SubmittedByUserId { get; private set; }

    public string? SubmittedByName { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    public int? ReturnedByUserId { get; private set; }

    public string? ReturnedByName { get; private set; }

    public DateTimeOffset? ReturnedAt { get; private set; }

    public string? ReturnNote { get; private set; }

    public int? DecidedByUserId { get; private set; }

    public string? DecidedByName { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    public string? DecisionNote { get; private set; }

    public DueDiligenceLevel? Level { get; private set; }

    public string? RiskRatingName { get; private set; }

    public RiskBand? RiskRatingBand { get; private set; }

    public string? RiskRatingReason { get; private set; }

    /// <summary>Due-diligence-enhanced R29: whether the decision showed <c>AddressOverseas</c>; null for a submission
    /// not decided and for a decision from before the slice. The three are set together.</summary>
    public bool? ShownAddressOverseas { get; private set; }

    public bool? ShownTaxResidencyOverseas { get; private set; }

    public bool? ShownHighRiskRating { get; private set; }

    /// <summary>Due-diligence-screening R39: whether the record was screened at the decision; null for a decision from
    /// before that slice.</summary>
    public bool? ShownScreened { get; private set; }

    /// <summary>Due-diligence-screening R39: a match as a politically exposed person at the decision.</summary>
    public bool? ShownPoliticallyExposedPersonMatch { get; private set; }

    /// <summary>Due-diligence-screening R39: a match on a sanctions list at the decision.</summary>
    public bool? ShownSanctionsMatch { get; private set; }

    /// <summary>Due-diligence-enhanced R29: the indicators the decision kept, in their order, or null.</summary>
    public IReadOnlyList<DueDiligenceIndicator>? ShownIndicators =>
        ShownAddressOverseas is { } address && ShownTaxResidencyOverseas is { } residency && ShownHighRiskRating is { } rating
            ? new (bool Shown, DueDiligenceIndicator Indicator)[]
                {
                    (address, DueDiligenceIndicator.AddressOverseas),
                    (residency, DueDiligenceIndicator.TaxResidencyOverseas),
                    (rating, DueDiligenceIndicator.HighRiskRating),
                    (ShownPoliticallyExposedPersonMatch == true, DueDiligenceIndicator.PoliticallyExposedPersonMatch),
                    (ShownSanctionsMatch == true, DueDiligenceIndicator.SanctionsMatch)
                }
                .Where(entry => entry.Shown).Select(entry => entry.Indicator).ToList()
            : null;

    /// <summary>R20: the Adviser of the Customer at the decision.</summary>
    public int? AdviserUserId { get; private set; }

    public string? AdviserName { get; private set; }

    public int? DiscardedByUserId { get; private set; }

    public DateTimeOffset? DiscardedAt { get; private set; }

    /// <summary>Due-diligence-entities R9: one row per party in the submission, with what it is to the Customer.</summary>
    public IReadOnlyList<DueDiligenceSubmissionParty> Parties => _parties;

    /// <summary>One set of particulars per party of the kind <c>Person</c>.</summary>
    public IReadOnlyList<DueDiligencePersonParticulars> Particulars => _particulars;

    /// <summary>Due-diligence-entities R13: one set of particulars per party of the kind <c>Entity</c>.</summary>
    public IReadOnlyList<DueDiligenceEntityParticulars> EntityParticulars => _entityParticulars;

    /// <summary>R9: the verifications it rests on, kept when it was submitted.</summary>
    public IReadOnlyList<DueDiligenceSubmissionVerification> RestsOn => _restsOn;

    /// <summary>Due-diligence-review R23: the review reasons it answers, kept when it was submitted.</summary>
    public IReadOnlyList<DueDiligenceSubmissionReviewReason> Answers => _answers;

    /// <summary>The relationship as the value of §4.4.</summary>
    public DueDiligenceRelationship Relationship => DueDiligenceRelationship.Create(
        Purpose,
        SourceOfFunds,
        ExpectedDepositsAmount is { } amount && ExpectedDepositsCurrency is { } currency ? Money.Create(amount, currency) : null,
        ExpectedActivity,
        SourceOfWealth);

    /// <summary>R20: the rating an approval gave, as the list had it, or null.</summary>
    public RiskRating? RiskRating =>
        RiskRatingName is { } name && RiskRatingBand is { } band ? new RiskRating(name, band) : null;

    /// <summary>Due-diligence-entities R13: the particulars of the entity <paramref name="party"/> in this submission, or
    /// null when it is not an entity in it.</summary>
    public EntityParticulars? EntityOf(DueDiligenceParty party) =>
        _entityParticulars.FirstOrDefault(row => IsOf(row.Party, row.PartyId, party))?.Entity;

    /// <summary>The address of <paramref name="party"/> in this submission, a person's or an entity's, or null.</summary>
    public Address? AddressOf(DueDiligenceParty party) =>
        party.Kind == PartyKind.Person ? ParticularsOf(party).Address : EntityOf(party)?.Address;

    /// <summary>Due-diligence-entities R16 to R20: what the related party <paramref name="party"/> is to the Customer in
    /// this submission, or null when it is not a related party in it.</summary>
    public PartyStanding? StandingOf(DueDiligenceParty party) =>
        party.Role == PartyRole.Related && PartyRowOf(party) is { } row && !row.Standing.IsEmpty ? row.Standing : null;

    /// <summary>Due-diligence-entities R9: whether <paramref name="party"/> is in this submission: the Customer party
    /// always, a related party while its row holds what it is to the Customer.</summary>
    public bool Holds(DueDiligenceParty party) =>
        PartyRowOf(party) is { } row && (party.Role == PartyRole.Customer || !row.Standing.IsEmpty);

    /// <summary>Due-diligence-entities R21: whether <paramref name="party"/> is under due diligence in this submission:
    /// the Customer party, a beneficial owner, or a party that acts on behalf.</summary>
    public bool IsUnderDueDiligence(DueDiligenceParty party) =>
        Holds(party) && (party.Role == PartyRole.Customer || StandingOf(party) is { UnderDueDiligence: true });

    /// <summary>The particulars of the person <paramref name="party"/> in this submission; nothing provided when the
    /// party is not a person in it.</summary>
    public PersonParticulars ParticularsOf(DueDiligenceParty party) =>
        _particulars.FirstOrDefault(row => IsOf(row.Party, row.PartyId, party))?.Person ?? PersonParticulars.Empty;

    private DueDiligenceSubmissionParty? PartyRowOf(DueDiligenceParty party) =>
        _parties.FirstOrDefault(row => IsOf(row.Party, row.PartyId, party));

    /// <summary>The row of <paramref name="party"/>: the same instance, or the same stored id once both are saved.</summary>
    private DueDiligencePersonParticulars RowOf(DueDiligenceParty party) =>
        _particulars.Single(row => IsOf(row.Party, row.PartyId, party));

    private DueDiligenceEntityParticulars EntityRowOf(DueDiligenceParty party) =>
        _entityParticulars.Single(row => IsOf(row.Party, row.PartyId, party));

    private static bool IsOf(DueDiligenceParty rowParty, int rowPartyId, DueDiligenceParty party) =>
        ReferenceEquals(rowParty, party) || (party.Id != 0 && rowPartyId == party.Id);

    internal static DueDiligenceSubmission Create(int tenantId, int number, int updatedByUserId, DateTimeOffset updatedAt) =>
        new()
        {
            TenantId = tenantId,
            Number = number,
            Status = DueDiligenceSubmissionStatus.InPreparation,
            UpdatedByUserId = updatedByUserId,
            UpdatedAt = updatedAt
        };

    internal void AddParticularsOf(DueDiligenceParty party)
    {
        _parties.Add(DueDiligenceSubmissionParty.Create(TenantId, party));
        AddParticularsRowOf(party);
    }

    /// <summary>Due-diligence-entities R6: <paramref name="party"/> took another kind; its particulars start empty in the
    /// row of that kind.</summary>
    internal void ChangeKindOf(DueDiligenceParty party)
    {
        _particulars.RemoveAll(row => IsOf(row.Party, row.PartyId, party));
        _entityParticulars.RemoveAll(row => IsOf(row.Party, row.PartyId, party));
        AddParticularsRowOf(party);
    }

    /// <summary>Sets the particulars of <paramref name="party"/>: <paramref name="person"/> for a person,
    /// <paramref name="entity"/> for an entity.</summary>
    internal void SetParticulars(DueDiligenceParty party, PersonParticulars? person, EntityParticulars? entity)
    {
        if (party.Kind == PartyKind.Person)
        {
            RowOf(party).Set(person ?? PersonParticulars.Empty);
        }
        else
        {
            EntityRowOf(party).Set(entity ?? DueDiligence.EntityParticulars.Empty);
        }
    }

    /// <summary>Due-diligence-entities R9, R16 to R20: puts <paramref name="party"/> in the submission with its
    /// particulars and what it is to the Customer.</summary>
    internal void Put(DueDiligenceParty party, PersonParticulars? person, EntityParticulars? entity, PartyStanding standing)
    {
        if (PartyRowOf(party) is not { } row)
        {
            row = DueDiligenceSubmissionParty.Create(TenantId, party);
            _parties.Add(row);
        }

        if (!_particulars.Any(other => IsOf(other.Party, other.PartyId, party))
            && !_entityParticulars.Any(other => IsOf(other.Party, other.PartyId, party)))
        {
            AddParticularsRowOf(party);
        }

        row.Set(standing);
        SetParticulars(party, person, entity);
    }

    /// <summary>Due-diligence-entities R9: <paramref name="party"/> leaves the submission. Its particulars go; its row
    /// stays, with nothing set, when <paramref name="keepRow"/> says that a verification may name it.</summary>
    internal void TakeOut(DueDiligenceParty party, bool keepRow)
    {
        _particulars.RemoveAll(row => IsOf(row.Party, row.PartyId, party));
        _entityParticulars.RemoveAll(row => IsOf(row.Party, row.PartyId, party));
        if (keepRow)
        {
            PartyRowOf(party)?.Set(PartyStanding.Empty);
        }
        else
        {
            _parties.RemoveAll(row => IsOf(row.Party, row.PartyId, party));
        }
    }

    /// <summary>Whether the submission has a row of <paramref name="party"/>, in it or left with nothing set.</summary>
    internal bool HasRowOf(DueDiligenceParty party) => PartyRowOf(party) is not null;

    private void AddParticularsRowOf(DueDiligenceParty party)
    {
        if (party.Kind == PartyKind.Person)
        {
            _particulars.Add(DueDiligencePersonParticulars.Create(TenantId, party));
        }
        else
        {
            _entityParticulars.Add(DueDiligenceEntityParticulars.Create(TenantId, party));
        }
    }

    /// <summary>R22: replaces the particulars of <paramref name="party"/>, the relationship and (due-diligence-enhanced
    /// R6, R12) the enhanced part.</summary>
    internal void Replace(
        DueDiligenceParty party,
        PersonParticulars? person,
        EntityParticulars? entity,
        DueDiligenceRelationship relationship,
        EnhancedDueDiligence? enhanced,
        int updatedByUserId,
        DateTimeOffset updatedAt)
    {
        SetParticulars(party, person, entity);
        SetRelationship(relationship);
        SetEnhanced(enhanced);
        UpdatedByUserId = updatedByUserId;
        UpdatedAt = updatedAt;
    }

    /// <summary>R11, due-diligence-entities R34: the content of <paramref name="source"/>, each party in it with its
    /// particulars and what it is to the Customer, the enhanced part included (due-diligence-enhanced R6).</summary>
    internal void CopyFrom(DueDiligenceSubmission source, IEnumerable<DueDiligenceParty> parties)
    {
        foreach (var party in parties)
        {
            Put(
                party,
                party.Kind == PartyKind.Person ? source.ParticularsOf(party) : null,
                party.Kind == PartyKind.Entity ? source.EntityOf(party) : null,
                source.PartyRowOf(party)?.Standing ?? PartyStanding.Empty);
        }

        SetRelationship(source.Relationship);
        SetEnhanced(source.Enhanced);
    }

    internal void Submit(DueDiligenceActor by, DateTimeOffset at, IEnumerable<int> restsOn, IEnumerable<int> answers)
    {
        Status = DueDiligenceSubmissionStatus.Submitted;
        SubmittedByUserId = by.UserId;
        SubmittedByName = by.Name;
        SubmittedAt = at;
        _restsOn.Clear();
        _restsOn.AddRange(restsOn.Distinct().Select(id => DueDiligenceSubmissionVerification.Create(TenantId, id)));
        _answers.Clear();
        _answers.AddRange(answers.Distinct().Select(id => DueDiligenceSubmissionReviewReason.Create(TenantId, id)));
    }

    internal void Return(DueDiligenceActor by, DateTimeOffset at, string note)
    {
        Status = DueDiligenceSubmissionStatus.InPreparation;
        ReturnedByUserId = by.UserId;
        ReturnedByName = by.Name;
        ReturnedAt = at;
        ReturnNote = note;
        SubmittedByUserId = null;
        SubmittedByName = null;
        SubmittedAt = null;
        _restsOn.Clear();
        _answers.Clear();
    }

    internal void Approve(
        DueDiligenceActor by,
        DateTimeOffset at,
        DueDiligenceLevel level,
        RiskRating rating,
        string reason,
        string? note,
        DueDiligenceActor adviser,
        IReadOnlyCollection<DueDiligenceIndicator>? shown,
        ApprovalScreening? screening)
    {
        Decide(DueDiligenceSubmissionStatus.Approved, by, at, note, adviser, shown, screening);
        Level = level;
        RiskRatingName = rating.Name;
        RiskRatingBand = rating.Band;
        RiskRatingReason = reason;
    }

    internal void Decline(
        DueDiligenceActor by,
        DateTimeOffset at,
        string note,
        DueDiligenceActor adviser,
        IReadOnlyCollection<DueDiligenceIndicator>? shown,
        ApprovalScreening? screening) =>
        Decide(DueDiligenceSubmissionStatus.Declined, by, at, note, adviser, shown, screening);

    /// <summary>R12: discarded with who and when; what it held is cleared.</summary>
    internal void Discard(DueDiligenceActor by, DateTimeOffset at, IEnumerable<DueDiligenceParty> parties)
    {
        Status = DueDiligenceSubmissionStatus.Discarded;
        DiscardedByUserId = by.UserId;
        DiscardedAt = at;
        foreach (var party in parties.Where(Holds).ToList())
        {
            SetParticulars(party, null, null);
        }

        SetRelationship(DueDiligenceRelationship.Empty);
        SetEnhanced(null);
    }

    private void Decide(
        DueDiligenceSubmissionStatus outcome,
        DueDiligenceActor by,
        DateTimeOffset at,
        string? note,
        DueDiligenceActor adviser,
        IReadOnlyCollection<DueDiligenceIndicator>? shown,
        ApprovalScreening? screening)
    {
        Status = outcome;
        ShownScreened = screening?.Screened;
        ShownPoliticallyExposedPersonMatch = screening?.PoliticallyExposedPersonMatch;
        ShownSanctionsMatch = screening?.SanctionsMatch;
        ShownAddressOverseas = shown?.Contains(DueDiligenceIndicator.AddressOverseas);
        ShownTaxResidencyOverseas = shown?.Contains(DueDiligenceIndicator.TaxResidencyOverseas);
        ShownHighRiskRating = shown?.Contains(DueDiligenceIndicator.HighRiskRating);
        DecidedByUserId = by.UserId;
        DecidedByName = by.Name;
        DecidedAt = at;
        DecisionNote = note;
        AdviserUserId = adviser.UserId;
        AdviserName = adviser.Name;
    }

    private void SetRelationship(DueDiligenceRelationship relationship)
    {
        Purpose = relationship.Purpose;
        SourceOfFunds = relationship.SourceOfFunds;
        ExpectedDepositsAmount = relationship.ExpectedDeposits?.Amount;
        ExpectedDepositsCurrency = relationship.ExpectedDeposits?.Currency;
        ExpectedActivity = relationship.ExpectedActivity;
        SourceOfWealth = relationship.SourceOfWealth;
    }

    private void SetEnhanced(EnhancedDueDiligence? enhanced)
    {
        EnhancedReason = enhanced?.Reason;
        var circumstances = enhanced?.Circumstances ?? [];
        CircumstanceHighRiskCountry = circumstances.Contains(EnhancedCircumstance.HighRiskCountry);
        CircumstancePoliticallyExposedPerson = circumstances.Contains(EnhancedCircumstance.PoliticallyExposedPerson);
        CircumstanceUnusualTransactions = circumstances.Contains(EnhancedCircumstance.UnusualTransactions);
        CircumstanceAssessedRisk = circumstances.Contains(EnhancedCircumstance.AssessedRisk);
        CircumstancePersonalAssetVehicle = circumstances.Contains(EnhancedCircumstance.PersonalAssetVehicle);
        CircumstanceNomineeArrangement = circumstances.Contains(EnhancedCircumstance.NomineeArrangement);
        RiskMitigated = enhanced?.RiskMitigated;
        ExaminesSourceOfWealth = enhanced?.ExaminesSource(ExaminedSource.SourceOfWealth) ?? false;
        ExaminesSourceOfFunds = enhanced?.ExaminesSource(ExaminedSource.SourceOfFunds) ?? false;
    }
}
