using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Domain.Entities;

/// <summary>
/// Due-diligence-records R4 to R8: what a firm holds to know who a Customer is and why the Customer is with the firm.
/// At most one per Customer, created by the first write, never deleted. It has submissions and parties; one party, the
/// Customer. Due-diligence-decision R4 to R21: each submission has a status, and the record keeps its own status, the
/// state of a change that waits beside an approval, and the time either last changed. No domain event (R45).
/// </summary>
public class DueDiligenceRecord : BaseAuditableEntity
{
    public const int NoteMaxLength = 1000;

    public const int ReasonMaxLength = 1000;

    public const string NoRecordMessage = "The customer has no due diligence record.";

    public const string SubmittedWriteMessage = "The record is submitted and cannot be changed. Return it to preparation first.";

    public const string StartMessage = "A new submission can be started only when the record is approved or declined.";

    public const string DiscardFirstMessage = "Only a submission started after a decision can be discarded.";

    public const string FourEyesMessage =
        "A due diligence record must be approved by someone other than the person who submitted it.";

    public const string SubmittedEvidenceMessage = "The record is submitted. Return it to preparation to change its evidence.";

    public const string NotReadyMessage = "The record has something missing or unverified and cannot be submitted.";

    public const string NoteMessage = "Note is required and must be at most 1000 characters.";

    public const string OptionalNoteMessage = "Note must be 1 to 1000 characters.";

    public const string RiskRatingReasonMessage = "RiskRatingReason is required and must be at most 1000 characters.";

    public const string LevelMessage = "Level must be Standard or Enhanced.";

    /// <summary>Due-diligence-entities R4.</summary>
    public const string HolderKindMessage = "HolderKind must be Individual, Company or Trust.";

    /// <summary>Due-diligence-entities R10: the parties a submission holds at most, the Customer party among them.</summary>
    public const int MaxParties = 30;

    /// <summary>Due-diligence-entities R10.</summary>
    public const string PartiesLimitMessage = "A record holds at most 30 parties.";

    /// <summary>Due-diligence-entities R40.</summary>
    public const string PartiesMessage = "Parties must hold the customer once, and each party as a person or an entity.";

    /// <summary>Due-diligence-entities R6.</summary>
    public const string KindFixedMessage =
        "HolderKind cannot change once the record has a decision, or its customer party has evidence or a screening. A different holder is a different customer.";

    public const string RequiresEnhancedMessage =
        "This risk rating needs the level Enhanced. Return the record so that it is prepared at that level.";

    /// <summary>Due-diligence-enhanced R5: the refusal of an approval at another level than the submission's.</summary>
    public static string LevelOfSubmissionMessage(DueDiligenceLevel prepared) =>
        $"Level must be {prepared}, the level the record was prepared at.";

    private readonly List<DueDiligenceSubmission> _submissions = [];
    private readonly List<DueDiligenceParty> _parties = [];

    private DueDiligenceRecord()
    {
    }

    public int TenantId { get; private set; }

    /// <summary>The Customer, a <see cref="User"/> of the role Customer.</summary>
    public int CustomerId { get; private set; }

    public HolderKind HolderKind { get; private set; }

    /// <summary>R5: <c>Approved</c> once a submission is approved, else the status of the current submission.</summary>
    public DueDiligenceSubmissionStatus Status { get; private set; }

    /// <summary>R5: what waits beside an approval, or null.</summary>
    public DueDiligenceSubmissionStatus? ChangeStatus { get; private set; }

    /// <summary>R5: when <see cref="Status"/> or <see cref="ChangeStatus"/> last changed.</summary>
    public DateTimeOffset StatusAt { get; private set; }

    public byte[] RowVersion { get; private set; } = null!;

    public IReadOnlyList<DueDiligenceSubmission> Submissions => _submissions;

    public IReadOnlyList<DueDiligenceParty> Parties => _parties;

    /// <summary>R7: the party of the role Customer, the Customer itself.</summary>
    public DueDiligenceParty CustomerParty => _parties.Single(party => party.Role == PartyRole.Customer);

    /// <summary>Due-diligence-entities R9, R41: the parties in <paramref name="submission"/>, the Customer party first
    /// and then the related parties in the order they were added to the record.</summary>
    public IReadOnlyList<DueDiligenceParty> PartiesIn(DueDiligenceSubmission submission) =>
        InOrder(_parties.Where(submission.Holds));

    /// <summary>Due-diligence-entities R9: the parties of the record that are not in the current submission.</summary>
    public IReadOnlyList<DueDiligenceParty> FormerParties => InOrder(_parties.Where(party => !CurrentSubmission.Holds(party)));

    /// <summary>The Customer party first, then the others in the order they were added: by stored id, and a new one
    /// after every stored one.</summary>
    private static List<DueDiligenceParty> InOrder(IEnumerable<DueDiligenceParty> parties) =>
        parties.OrderBy(party => party.Role).ThenBy(party => party.Id == 0 ? int.MaxValue : party.Id).ToList();

    /// <summary>R4: the submission with the highest number that is not discarded.</summary>
    public DueDiligenceSubmission CurrentSubmission =>
        _submissions.Where(submission => submission.Status != DueDiligenceSubmissionStatus.Discarded)
            .MaxBy(submission => submission.Number)!;

    /// <summary>Due-diligence-enhanced R4: the level the current submission is prepared at.</summary>
    public DueDiligenceLevel LevelOfCurrentSubmission => CurrentSubmission.PreparedLevel;

    /// <summary>R5: the approved submission with the highest number, or null.</summary>
    public DueDiligenceSubmission? ApprovedSubmission =>
        _submissions.Where(submission => submission.Status == DueDiligenceSubmissionStatus.Approved)
            .MaxBy(submission => submission.Number);

    /// <summary>R18 for a Customer with no record: all four items.</summary>
    public static IReadOnlyList<DueDiligenceItem> MissingWithoutRecord { get; } =
    [
        DueDiligenceItem.FamilyName,
        DueDiligenceItem.DateOfBirth,
        DueDiligenceItem.Address,
        DueDiligenceItem.Purpose
    ];

    /// <summary>R4, R6, R7: a record with submission 1, empty and in preparation, and the Customer party of the kind its
    /// kind of holder gives (due-diligence-entities R8).</summary>
    public static DueDiligenceRecord Open(
        int tenantId,
        int customerId,
        HolderKind holderKind,
        int updatedByUserId,
        DateTimeOffset updatedAt,
        Guid? customerPartyPublicId = null)
    {
        EnsureDefined(holderKind);
        var record = new DueDiligenceRecord
        {
            TenantId = tenantId,
            CustomerId = customerId,
            HolderKind = holderKind,
            Status = DueDiligenceSubmissionStatus.InPreparation,
            StatusAt = updatedAt
        };
        var party = DueDiligenceParty.Create(tenantId, CustomerKindOf(holderKind), PartyRole.Customer, customerPartyPublicId);
        var submission = DueDiligenceSubmission.Create(tenantId, 1, updatedByUserId, updatedAt);
        submission.AddParticularsOf(party);
        record._parties.Add(party);
        record._submissions.Add(submission);
        return record;
    }

    /// <summary>The word of a status in a message: "in preparation", "submitted", "approved", "declined", "discarded".</summary>
    public static string Word(DueDiligenceSubmissionStatus status) => status switch
    {
        DueDiligenceSubmissionStatus.InPreparation => "in preparation",
        _ => status.ToString().ToLowerInvariant()
    };

    /// <summary>R6: the refusal of a write of the content of the current submission, or null when it is in preparation.</summary>
    public string? WriteRefusal() => CurrentSubmission.Status switch
    {
        DueDiligenceSubmissionStatus.InPreparation => null,
        DueDiligenceSubmissionStatus.Submitted => SubmittedWriteMessage,
        var status => $"The record is {Word(status)}. Start a new submission to change it."
    };

    /// <summary>R8: the refusal of a change of the evidence, or null. Only a submitted record refuses one.</summary>
    public string? EvidenceRefusal() =>
        CurrentSubmission.Status == DueDiligenceSubmissionStatus.Submitted ? SubmittedEvidenceMessage : null;

    /// <summary>R22, R6: replaces the content of the current submission, which must be in preparation, for a record
    /// whose one party is a person. Due-diligence-enhanced R6, R12: with an enhanced part it is prepared at the level
    /// Enhanced; without one, at Standard.</summary>
    public void Prepare(
        HolderKind holderKind,
        PersonParticulars customerParticulars,
        DueDiligenceRelationship relationship,
        int updatedByUserId,
        DateTimeOffset updatedAt,
        EnhancedDueDiligence? enhanced = null) =>
        Prepare(
            holderKind,
            [new DueDiligencePartyEntry(null, PartyRole.Customer, customerParticulars, null)],
            relationship,
            updatedByUserId,
            updatedAt,
            enhanced);

    /// <summary>Due-diligence-entities R4, R6, R8, R14, R40: replaces the content of the current submission with the
    /// parties of a write. <paramref name="withEvidence"/> holds the PublicIds of the parties that have a document,
    /// removed or not, a verification or a screening.</summary>
    public void Prepare(
        HolderKind holderKind,
        IReadOnlyList<DueDiligencePartyEntry> parties,
        DueDiligenceRelationship relationship,
        int updatedByUserId,
        DateTimeOffset updatedAt,
        EnhancedDueDiligence? enhanced = null,
        IReadOnlyCollection<Guid>? withEvidence = null)
    {
        EnsureDefined(holderKind);
        if (WriteRefusal() is { } refusal)
        {
            throw new DueDiligenceStatusException(refusal);
        }

        if (parties.Count > MaxParties)
        {
            throw new DomainException(PartiesLimitMessage);
        }

        if (parties.Count(party => party.Role == PartyRole.Customer) != 1
            || parties.Any(party => !Enum.IsDefined(party.Role) || (party.Person is null) == (party.Entity is null))
            || parties.Where(party => party.Id is not null).GroupBy(party => party.Id).Any(group => group.Count() > 1))
        {
            throw new DomainException(PartiesMessage);
        }

        var customer = parties.Single(party => party.Role == PartyRole.Customer);
        var customerParty = CustomerParty;
        if (customer.Id is { } id && id != customerParty.PublicId)
        {
            throw new DomainException(PartiesMessage);
        }

        var kind = CustomerKindOf(holderKind);
        if ((kind == PartyKind.Person) != (customer.Person is not null) || customer.Standing is { IsEmpty: false })
        {
            throw new DomainException(PartiesMessage);
        }

        // R14: the classes and the objects of a trust belong to the Customer party of a trust.
        foreach (var entry in parties)
        {
            if (entry.Entity is not { } entity || (holderKind == HolderKind.Trust && entry.Role == PartyRole.Customer))
            {
                continue;
            }

            if (entity.BeneficiaryClasses is not null)
            {
                throw new DomainException(EntityParticulars.BeneficiaryClassesMessage);
            }

            if (entity.CharitableObjects is not null)
            {
                throw new DomainException(EntityParticulars.CharitableObjectsMessage);
            }
        }

        // R8 to R10, R16 to R20: each related party is one of this record, of the kind its object gives, and something
        // to the Customer of this kind of holder.
        var related = new List<(DueDiligenceParty? Party, DueDiligencePartyEntry Entry)>();
        foreach (var entry in parties.Where(party => party.Role == PartyRole.Related))
        {
            var partyKind = entry.Person is not null ? PartyKind.Person : PartyKind.Entity;
            DueDiligenceParty? existing = null;
            if (entry.Id is { } relatedId)
            {
                existing = _parties.SingleOrDefault(party =>
                    party.PublicId == relatedId && party.Role == PartyRole.Related && party.Kind == partyKind);
                if (existing is null)
                {
                    throw new DomainException(PartiesMessage);
                }
            }

            var standing = entry.Standing ?? throw new DomainException(PartyStanding.NothingMessage);
            if (PartyStanding.RefusalsOf(holderKind, partyKind, standing.Positions, standing.BeneficialOwner,
                    standing.ActsOnBehalf, standing.Authority, standing.HoldsLogin, standing.Note) is [var standingRefusal, ..])
            {
                throw new DomainException(standingRefusal.Message);
            }

            related.Add((existing, entry));
        }

        if (related.Count(pair => pair.Entry.Standing!.HoldsLogin) > 1)
        {
            throw new DomainException(PartyStanding.HoldsLoginMessage);
        }

        // R25, R27: what the enhanced part may say for this kind of holder.
        if (enhanced?.RefusalsFor(holderKind) is [var enhancedRefusal, ..])
        {
            throw new DomainException(enhancedRefusal.Message);
        }

        if (KindChangeRefusal(holderKind, withEvidence?.Contains(customerParty.PublicId) == true) is { } kindRefusal)
        {
            throw new DomainException(kindRefusal);
        }

        var submission = CurrentSubmission;
        if (customerParty.Kind != kind)
        {
            customerParty.ChangeKind(kind);
            submission.ChangeKindOf(customerParty);
        }

        HolderKind = holderKind;
        submission.Replace(customerParty, customer.Person, customer.Entity, relationship, enhanced, updatedByUserId, updatedAt);

        // R9: the related parties of the body are in the submission; every other one leaves it.
        var kept = new List<DueDiligenceParty>();
        foreach (var (existing, entry) in related)
        {
            var party = existing;
            if (party is null)
            {
                party = DueDiligenceParty.Create(
                    TenantId, entry.Person is not null ? PartyKind.Person : PartyKind.Entity, PartyRole.Related, null);
                _parties.Add(party);
            }

            submission.Put(party, entry.Person, entry.Entity, entry.Standing!);
            kept.Add(party);
        }

        foreach (var party in _parties.Where(party => party.Role == PartyRole.Related && !kept.Contains(party)).ToList())
        {
            if (!submission.HasRowOf(party))
            {
                continue;
            }

            // R9: a party with evidence stays as a former party; one that was only typed is deleted when no other
            // submission holds it.
            var hasEvidence = withEvidence?.Contains(party.PublicId) == true;
            submission.TakeOut(party, keepRow: hasEvidence);
            if (!hasEvidence && !_submissions.Any(other => other.HasRowOf(party)))
            {
                _parties.Remove(party);
            }
        }
    }

    /// <summary>Due-diligence-entities R6: why the kind cannot become <paramref name="holderKind"/>, or null. It changes
    /// only while the record has no submission that is approved or declined and its Customer party has no evidence and
    /// no screening.</summary>
    public string? KindChangeRefusal(HolderKind holderKind, bool customerHasEvidence) =>
        holderKind != HolderKind
        && (customerHasEvidence
            || _submissions.Any(submission =>
                submission.Status is DueDiligenceSubmissionStatus.Approved or DueDiligenceSubmissionStatus.Declined))
            ? KindFixedMessage
            : null;

    /// <summary>R7: adds a party. A record has exactly one party of the role Customer, so in this slice it always refuses.</summary>
    public void AddParty(PartyKind kind, PartyRole role)
    {
        if (role == PartyRole.Customer)
        {
            throw new DomainException("A due diligence record has exactly one Customer party.");
        }

        throw new DomainException("A due diligence record has no party of that role.");
    }

    /// <summary>R18; due-diligence-enhanced R16; due-diligence-entities R23: what the current submission still lacks,
    /// in the order of R23.</summary>
    public IReadOnlyList<DueDiligenceItem> Missing()
    {
        var submission = CurrentSubmission;
        var customer = CustomerParty;
        var missing = new List<DueDiligenceItem>(8);
        if (customer.Kind == PartyKind.Person)
        {
            var person = submission.ParticularsOf(customer);
            if (person.FamilyName is null)
            {
                missing.Add(DueDiligenceItem.FamilyName);
            }

            if (person.DateOfBirth is null)
            {
                missing.Add(DueDiligenceItem.DateOfBirth);
            }

            if (person.Address is null)
            {
                missing.Add(DueDiligenceItem.Address);
            }
        }
        else
        {
            var entity = submission.EntityOf(customer) ?? EntityParticulars.Empty;
            if (entity.LegalName is null)
            {
                missing.Add(DueDiligenceItem.LegalName);
            }

            if (entity.LegalForm is null)
            {
                missing.Add(DueDiligenceItem.LegalForm);
            }

            if (entity.Country is null)
            {
                missing.Add(DueDiligenceItem.Country);
            }

            if (HolderKind == HolderKind.Company && entity.RegistrationNumber is null)
            {
                missing.Add(DueDiligenceItem.RegistrationNumber);
            }

            if (entity.Address is null)
            {
                missing.Add(DueDiligenceItem.Address);
            }

            if (entity.Structure is null)
            {
                missing.Add(DueDiligenceItem.Structure);
            }
        }

        if (submission.Purpose is null)
        {
            missing.Add(DueDiligenceItem.Purpose);
        }

        // Due-diligence-enhanced R16: at the enhanced level, each examined source that is not stated.
        if (submission.Enhanced is { } enhanced)
        {
            if (enhanced.ExaminesSource(ExaminedSource.SourceOfWealth) && submission.SourceOfWealth is null)
            {
                missing.Add(DueDiligenceItem.SourceOfWealth);
            }

            if (enhanced.ExaminesSource(ExaminedSource.SourceOfFunds) && submission.SourceOfFunds is null)
            {
                missing.Add(DueDiligenceItem.SourceOfFunds);
            }
        }

        // Due-diligence-entities R23: what the law asks a company or a trust to name.
        var related = PartiesIn(submission).Where(party => party.Role == PartyRole.Related).ToList();
        var standings = related.Select(party => submission.StandingOf(party)!).ToList();
        if (HolderKind == HolderKind.Trust && !standings.Any(standing => standing.Positions.Contains(PartyPosition.Trustee)))
        {
            missing.Add(DueDiligenceItem.Trustee);
        }

        if (HolderKind != HolderKind.Individual)
        {
            if (!standings.Any(standing => standing.BeneficialOwner is not null))
            {
                missing.Add(DueDiligenceItem.BeneficialOwner);
            }

            if (HolderKind == HolderKind.Trust
                && !standings.Any(standing => standing.Positions.Contains(PartyPosition.Beneficiary))
                && submission.EntityOf(customer)?.BeneficiaryClasses is null)
            {
                missing.Add(DueDiligenceItem.Beneficiaries);
            }

            if (!standings.Any(standing => standing.HoldsLogin))
            {
                missing.Add(DueDiligenceItem.LoginHolder);
            }

            // R26: a trust, and a company with a nominee, are prepared at the enhanced level with their circumstance.
            var circumstances = submission.Enhanced?.Circumstances ?? [];
            var nominee = standings.Any(standing =>
                standing.Positions.Contains(PartyPosition.NomineeDirector)
                || standing.Positions.Contains(PartyPosition.NomineeShareholder));
            if ((HolderKind == HolderKind.Trust && !circumstances.Contains(EnhancedCircumstance.PersonalAssetVehicle))
                || (HolderKind == HolderKind.Company && nominee && !circumstances.Contains(EnhancedCircumstance.NomineeArrangement)))
            {
                missing.Add(DueDiligenceItem.Circumstance);
            }
        }

        if (related.Any(party => MissingOf(party).Count > 0))
        {
            missing.Add(DueDiligenceItem.RelatedParty);
        }

        return missing;
    }

    /// <summary>Due-diligence-entities R21: whether <paramref name="party"/> is under due diligence in the current
    /// submission.</summary>
    public bool UnderDueDiligence(DueDiligenceParty party) => CurrentSubmission.IsUnderDueDiligence(party);

    /// <summary>Due-diligence-review R12, due-diligence-entities R35: the names a nominated bank account's name must
    /// hold one of, for <paramref name="submission"/>.</summary>
    public IReadOnlyList<string> AccountNamesOf(DueDiligenceSubmission submission)
    {
        var customer = CustomerParty;
        if (HolderKind == HolderKind.Individual)
        {
            return submission.ParticularsOf(customer).FamilyName is { } familyName ? [familyName] : [];
        }

        var names = new List<string>();
        if (submission.EntityOf(customer)?.LegalName is { } legalName)
        {
            names.Add(legalName);
        }

        // The bank account of a trust is often in its trustees' names.
        if (HolderKind == HolderKind.Trust)
        {
            names.AddRange(PartiesIn(submission)
                .Where(party => party.Kind == PartyKind.Person
                                && submission.StandingOf(party)?.Positions.Contains(PartyPosition.Trustee) == true)
                .Select(party => submission.ParticularsOf(party).FamilyName)
                .OfType<string>()
                .Distinct(StringComparer.Ordinal));
        }

        return names;
    }

    /// <summary>Due-diligence-entities R24: what the related party <paramref name="party"/> lacks in the current
    /// submission.</summary>
    public IReadOnlyList<DueDiligenceItem> MissingOf(DueDiligenceParty party)
    {
        var submission = CurrentSubmission;
        if (submission.StandingOf(party) is not { } standing)
        {
            return [];
        }

        var missing = new List<DueDiligenceItem>(4);
        var underDueDiligence = standing.UnderDueDiligence;
        Address? address;
        if (party.Kind == PartyKind.Person)
        {
            var person = submission.ParticularsOf(party);
            if (person.FamilyName is null)
            {
                missing.Add(DueDiligenceItem.FamilyName);
            }

            if (person.DateOfBirth is null && (underDueDiligence || standing.Positions.Contains(PartyPosition.Beneficiary)))
            {
                missing.Add(DueDiligenceItem.DateOfBirth);
            }

            address = person.Address;
        }
        else
        {
            var entity = submission.EntityOf(party) ?? EntityParticulars.Empty;
            if (entity.LegalName is null)
            {
                missing.Add(DueDiligenceItem.LegalName);
            }

            address = entity.Address;
        }

        if (underDueDiligence && address is null)
        {
            missing.Add(DueDiligenceItem.Address);
        }

        if (standing.ActsOnBehalf && standing.Authority is null)
        {
            missing.Add(DueDiligenceItem.Authority);
        }

        return missing;
    }

    /// <summary>Due-diligence-enhanced R17: what the level of the current submission asks to be verified on
    /// <paramref name="party"/>.</summary>
    public IReadOnlyList<VerifiedParticular> AsksFor(DueDiligenceParty party) => CurrentSubmission.AsksFor(party);

    /// <summary>R7: nothing missing and, as the handler worked it out, nothing unverified.</summary>
    public bool IsReady(bool anythingUnverified) => !anythingUnverified && Missing().Count == 0;

    /// <summary>R9: submits the current submission, which rests on <paramref name="restsOn"/>; due-diligence-review R23:
    /// and answers the review reasons <paramref name="answers"/>, those open at this moment.</summary>
    public void Submit(
        DueDiligenceActor by,
        DateTimeOffset at,
        bool anythingUnverified,
        IEnumerable<int> restsOn,
        IEnumerable<int>? answers = null)
    {
        var submission = Expect(DueDiligenceSubmissionStatus.InPreparation, "submitted");
        if (!IsReady(anythingUnverified))
        {
            throw new DomainException(NotReadyMessage);
        }

        submission.Submit(by, at, restsOn, answers ?? []);
        Refresh(at);
    }

    /// <summary>R10: takes the current submission back into preparation with a note.</summary>
    public void Return(DueDiligenceActor by, DateTimeOffset at, string? note)
    {
        var submission = Expect(DueDiligenceSubmissionStatus.Submitted, "returned");
        submission.Return(by, at, Text(note, NoteMaxLength) ?? throw new DomainException(NoteMessage));
        Refresh(at);
    }

    /// <summary>R15, R17 to R20: approves the current submission. Due-diligence-enhanced R5, R29: at the level it was
    /// prepared at, keeping the indicators <paramref name="shown"/> to the person who decided (none when null).
    /// Due-diligence-review R24: returns the ids of the review reasons the submission answers, which the approval
    /// closes when they are still open.</summary>
    public IReadOnlyList<int> Approve(
        DueDiligenceActor by,
        DateTimeOffset at,
        DueDiligenceLevel level,
        RiskRating rating,
        string? reason,
        string? note,
        DueDiligenceActor adviser,
        IReadOnlyCollection<DueDiligenceIndicator>? shown = null,
        ApprovalScreening? screening = null)
    {
        var submission = Expect(DueDiligenceSubmissionStatus.Submitted, "approved");
        EnsureFourEyes(submission, by);
        if (!Enum.IsDefined(level))
        {
            throw new DomainException(LevelMessage);
        }

        // Due-diligence-enhanced R5: the level the submission was prepared at, and no other.
        if (level != submission.PreparedLevel)
        {
            throw new DomainException(LevelOfSubmissionMessage(submission.PreparedLevel));
        }

        if (rating is null || !Enum.IsDefined(rating.Band) || string.IsNullOrWhiteSpace(rating.Name))
        {
            throw new DomainException("RiskRating must be a risk rating of the firm.");
        }

        var cleanReason = Text(reason, ReasonMaxLength) ?? throw new DomainException(RiskRatingReasonMessage);
        var cleanNote = note is null ? null : Text(note, NoteMaxLength) ?? throw new DomainException(OptionalNoteMessage);

        // Due-diligence-screening R33, R34, R40: the screening is the last thing an approval is refused for. A caller
        // from before that slice gives no screening, holds nothing and keeps none.
        if (screening is { Held: true })
        {
            throw new ScreeningHoldException();
        }

        submission.Approve(by, at, level, rating, cleanReason, cleanNote, adviser, shown, screening);
        Refresh(at);
        return submission.Answers.Select(row => row.ReasonId).ToList();
    }

    /// <summary>R16, R17, R20: declines the current submission with a note; due-diligence-enhanced R29: keeping the
    /// indicators <paramref name="shown"/>.</summary>
    public void Decline(
        DueDiligenceActor by,
        DateTimeOffset at,
        string? note,
        DueDiligenceActor adviser,
        IReadOnlyCollection<DueDiligenceIndicator>? shown = null,
        ApprovalScreening? screening = null)
    {
        var submission = Expect(DueDiligenceSubmissionStatus.Submitted, "declined");
        EnsureFourEyes(submission, by);

        // Due-diligence-screening R34: a decline is never held; it keeps what the screening was.
        submission.Decline(
            by, at, Text(note, NoteMaxLength) ?? throw new DomainException(NoteMessage), adviser, shown, screening);
        Refresh(at);
    }

    /// <summary>R11, R14: a new submission in preparation, a copy of the current one, with the next number.</summary>
    public DueDiligenceSubmission StartSubmission(DueDiligenceActor by, DateTimeOffset at)
    {
        var current = CurrentSubmission;
        if (current.Status is not (DueDiligenceSubmissionStatus.Approved or DueDiligenceSubmissionStatus.Declined))
        {
            throw new DueDiligenceStatusException(StartMessage);
        }

        var next = DueDiligenceSubmission.Create(TenantId, _submissions.Max(submission => submission.Number) + 1, by.UserId, at);
        next.CopyFrom(current, PartiesIn(current));
        _submissions.Add(next);
        Refresh(at);
        return next;
    }

    /// <summary>R12: gives up a submission in preparation that follows a decided one, and clears its content.
    /// Due-diligence-entities R9, R34: its related parties leave it; one that has no evidence and is in no other
    /// submission is deleted. <paramref name="withEvidence"/> holds the PublicIds of the parties that have a document, a
    /// verification or a screening.</summary>
    public void Discard(DueDiligenceActor by, DateTimeOffset at, IReadOnlyCollection<Guid>? withEvidence = null)
    {
        var submission = Expect(DueDiligenceSubmissionStatus.InPreparation, "discarded");
        var decidedBefore = _submissions.Any(other =>
            other.Number < submission.Number
            && other.Status is DueDiligenceSubmissionStatus.Approved or DueDiligenceSubmissionStatus.Declined);
        if (!decidedBefore)
        {
            throw new DueDiligenceStatusException(DiscardFirstMessage);
        }

        submission.Discard(by, at, _parties);
        foreach (var party in _parties.Where(party => party.Role == PartyRole.Related && submission.HasRowOf(party)).ToList())
        {
            var hasEvidence = withEvidence?.Contains(party.PublicId) == true;
            submission.TakeOut(party, keepRow: hasEvidence);
            if (!hasEvidence && !_submissions.Any(other => other.HasRowOf(party)))
            {
                _parties.Remove(party);
            }
        }

        Refresh(at);
    }

    /// <summary>Due-diligence-review R29: a record was last reviewed at the later of its approval and its latest no-update
    /// decision.</summary>
    public static DateTimeOffset LastReviewedAt(DateTimeOffset approvedAt, DateTimeOffset? latestNoUpdateAt) =>
        latestNoUpdateAt is { } decided && decided > approvedAt ? decided : approvedAt;

    /// <summary>The text trimmed when it is 1 to <paramref name="maxLength"/> characters, else null.</summary>
    public static string? Text(string? text, int maxLength) =>
        text?.Trim() is { Length: > 0 } trimmed && trimmed.Length <= maxLength ? trimmed : null;

    private DueDiligenceSubmission Expect(DueDiligenceSubmissionStatus from, string action)
    {
        var submission = CurrentSubmission;
        if (submission.Status != from)
        {
            throw new DueDiligenceStatusException($"The record is {Word(submission.Status)} and cannot be {action}.");
        }

        return submission;
    }

    private static void EnsureFourEyes(DueDiligenceSubmission submission, DueDiligenceActor by)
    {
        if (submission.SubmittedByUserId == by.UserId)
        {
            throw new DueDiligenceStatusException(FourEyesMessage);
        }
    }

    /// <summary>R5: works the status and the change out from the submissions, and moves the time when either changed.</summary>
    private void Refresh(DateTimeOffset at)
    {
        var approved = ApprovedSubmission;
        var current = CurrentSubmission;
        var status = approved is null ? current.Status : DueDiligenceSubmissionStatus.Approved;
        DueDiligenceSubmissionStatus? change =
            approved is null || ReferenceEquals(current, approved) ? null : current.Status;
        if (status != Status || change != ChangeStatus)
        {
            Status = status;
            ChangeStatus = change;
            StatusAt = at;
        }
    }

    private static void EnsureDefined(HolderKind holderKind)
    {
        if (!Enum.IsDefined(holderKind))
        {
            throw new DomainException(HolderKindMessage);
        }
    }

    /// <summary>Due-diligence-entities R8: a person is the Customer party of an individual, an entity that of a company
    /// and of a trust.</summary>
    public static PartyKind CustomerKindOf(HolderKind holderKind) =>
        holderKind == HolderKind.Individual ? PartyKind.Person : PartyKind.Entity;
}
