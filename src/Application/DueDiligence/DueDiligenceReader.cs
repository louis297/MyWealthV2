using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Users;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-records R1, R20, R21: the Customer in the caller's scope, its record, and the item.</summary>
internal static class DueDiligenceReader
{
    /// <summary>Due-diligence-decision R5: the status of a Customer with no record.</summary>
    public const string NoneStatus = "None";

    /// <summary>Due-diligence-decision R40: whether the caller reads the rating, its reason and the note of an
    /// approval.</summary>
    public static bool ReadsRating(ICurrentUser currentUser) =>
        currentUser.Holds(Policies.DueDiligenceApprove);

    /// <summary>The Customer for a TenantAdmin (the tenant) or the assigned Adviser; else 404. The same load as the
    /// tax profile routes.</summary>
    public static Task<User> CustomerAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid customerId,
        CancellationToken cancellationToken) =>
        CustomerScope.CustomerAsync(db, currentUser, customerId, cancellationToken);

    /// <summary>The record of <paramref name="customerId"/> with its parties, submissions and particulars, or
    /// <c>null</c>.</summary>
    public static Task<DueDiligenceRecord?> RecordAsync(
        IApplicationDbContext db,
        int customerId,
        bool tracked,
        CancellationToken cancellationToken)
    {
        var records = tracked ? db.DueDiligenceRecords : db.DueDiligenceRecords.AsNoTrackingWithIdentityResolution();
        return records
            .Include(record => record.Parties)
            .Include(record => record.Submissions).ThenInclude(submission => submission.Parties)
            .Include(record => record.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(record => record.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .Include(record => record.Submissions).ThenInclude(submission => submission.RestsOn)
            .Include(record => record.Submissions).ThenInclude(submission => submission.Answers)
            .SingleOrDefaultAsync(record => record.CustomerId == customerId, cancellationToken);
    }

    /// <summary>R20, R21 for one Customer.</summary>
    public static async Task<DueDiligenceDto> ItemAsync(
        IApplicationDbContext db,
        int customerId,
        bool readsRating,
        bool readsScreening,
        bool readsAlerts,
        CancellationToken cancellationToken)
    {
        var record = await RecordAsync(db, customerId, tracked: false, cancellationToken);
        var indicators = DueDiligenceIndicators.Names(
            await DueDiligenceIndicators.LoadAsync(db, customerId, record, cancellationToken), readsRating, readsScreening);
        var screening = await ScreeningAsync(db, customerId, record, readsScreening, cancellationToken);
        if (record is null)
        {
            return new DueDiligenceDto(
                null,
                [],
                new DueDiligenceRelationshipDto(null, null, null, null, null),
                Names(DueDiligenceRecord.MissingWithoutRecord),
                NoneStatus,
                null,
                null,
                false,
                null,
                null,
                null,
                null,
                null)
            {
                Level = nameof(DueDiligenceLevel.Standard),
                Indicators = indicators,
                Screening = screening
            };
        }

        var submission = record.CurrentSubmission;
        var updatedBy = await db.Users.AsNoTracking().IgnoreQueryFilters()
            .Where(user => user.Id == submission.UpdatedByUserId)
            .Select(user => new DueDiligenceUpdatedByDto(user.PublicId, user.Name))
            .SingleOrDefaultAsync(cancellationToken);
        var relationship = submission.Relationship;
        var verifications = await EvidenceReader.VerificationsAsync(
            db, record.Parties.Select(party => party.Id).ToList(), cancellationToken);
        var parties = record.PartiesIn(submission)
            .Select(party => PartyOf(record, party, EvidenceReader.Unverified(party, submission, verifications)) with
            {
                LinkOpen = EvidenceReader.LinkOpen(party, submission, verifications),
                ReliedOn = EvidenceReader.ReliedOn(party, submission, verifications),
                RelianceRecordsAwaited = EvidenceReader.RelianceRecordsAwaited(party, submission, verifications)
            })
            .ToList();
        var approved = record.ApprovedSubmission;
        var view = await SubmissionView.CreateAsync(db, record.Submissions, readsRating, readsScreening, cancellationToken);
        var withdrawn = verifications.Where(row => !row.IsInForce).Select(row => row.Id).ToHashSet();
        return new DueDiligenceDto(
            record.HolderKind.ToString(),
            parties,
            Relationship(relationship),
            Names(record.Missing()),
            record.Status.ToString(),
            record.ChangeStatus?.ToString(),
            record.StatusAt,
            record.IsReady(parties.Any(party => party.Unverified.Count > 0)),
            view.Current(submission),
            approved is null
                ? null
                : new DueDiligenceApprovedDto(
                    approved.Number,
                    view.Decision(approved)!,
                    approved.RestsOn.Any(row => withdrawn.Contains(row.VerificationId))),
            updatedBy,
            submission.UpdatedAt,
            Convert.ToBase64String(record.RowVersion ?? []))
        {
            Level = submission.PreparedLevel.ToString(),
            Enhanced = Enhanced(submission.Enhanced),
            Indicators = indicators,
            Screening = screening,
            Review = await ReviewReader.StateAsync(db, record, readsScreening, readsRating, readsAlerts, cancellationToken)
        };
    }

    /// <summary>Due-diligence-screening R41: the state of the screening of the record, and what the answer says for a
    /// caller who reads it.</summary>
    private static async Task<DueDiligenceScreeningDto> ScreeningAsync(
        IApplicationDbContext db,
        int customerId,
        DueDiligenceRecord? record,
        bool readsScreening,
        CancellationToken cancellationToken)
    {
        var approvalWaits = await db.Users.AsNoTracking()
            .Where(user => user.Id == customerId)
            .Join(db.Tenants.AsNoTracking(), user => user.TenantId, tenant => tenant.Id, (_, tenant) => tenant.ScreeningApprovalWaits)
            .SingleAsync(cancellationToken);
        var screening = await ScreeningReader.LoadAsync(db, record, cancellationToken);
        var state = screening.State.ToString();
        return readsScreening
            ? new DueDiligenceScreeningDetailDto(
                state, approvalWaits, screening.Screened, screening.HitsToDecide,
                screening.Matches.Select(kind => kind.ToString()).ToList())
            : new DueDiligenceScreeningDto(state, approvalWaits);
    }

    /// <summary>Due-diligence-enhanced R6, R34, R35: the enhanced part as a read returns it.</summary>
    public static DueDiligenceEnhancedDto? Enhanced(EnhancedDueDiligence? enhanced) =>
        enhanced is null
            ? null
            : new DueDiligenceEnhancedDto(
                enhanced.Circumstances.Select(circumstance => circumstance.ToString()).ToList(),
                enhanced.Reason,
                enhanced.Examines.Select(source => source.ToString()).ToList(),
                enhanced.RiskMitigated);

    public static DueDiligencePersonDto Person(PersonParticulars person) => new(
        person.FirstName,
        person.MiddleNames,
        person.FamilyName,
        person.DateOfBirth,
        person.Address is { } address
            ? new DueDiligenceAddressDto(address.Lines, address.Country, CountryName(address.Country))
            : null);

    /// <summary>Due-diligence-entities R41: a party of the current submission as the staff read gives it.</summary>
    public static DueDiligencePartyDto PartyOf(DueDiligenceRecord record, DueDiligenceParty party, IReadOnlyList<string> unverified)
    {
        var submission = record.CurrentSubmission;
        var person = PersonOf(party, submission);
        var entity = EntityOf(party, submission, record.HolderKind);
        var underDueDiligence = record.UnderDueDiligence(party);
        if (submission.StandingOf(party) is not { } standing)
        {
            return new DueDiligencePartyDto(party.PublicId, party.Kind.ToString(), party.Role.ToString(), person, entity, unverified)
            {
                UnderDueDiligence = underDueDiligence
            };
        }

        return new DueDiligenceRelatedPartyDto(
            party.PublicId,
            party.Kind.ToString(),
            party.Role.ToString(),
            person,
            entity,
            unverified,
            standing.Positions.Select(position => position.ToString()).ToList(),
            standing.BeneficialOwner?.Select(basis => basis.ToString()).ToList(),
            standing.ActsOnBehalf,
            standing.Authority,
            standing.HoldsLogin,
            standing.Note,
            Names(record.MissingOf(party)))
        {
            UnderDueDiligence = underDueDiligence
        };
    }

    /// <summary>Due-diligence-entities R42: a party as <paramref name="submission"/> holds it, without what the current
    /// submission lacks or leaves unverified.</summary>
    public static DueDiligenceSubmissionPartyDto SubmissionPartyOf(
        DueDiligenceParty party, DueDiligenceSubmission submission, HolderKind holderKind)
    {
        var person = PersonOf(party, submission);
        var entity = EntityOf(party, submission, holderKind);
        return submission.StandingOf(party) is { } standing
            ? new DueDiligenceSubmissionRelatedPartyDto(
                party.PublicId,
                party.Kind.ToString(),
                party.Role.ToString(),
                person,
                entity,
                standing.Positions.Select(position => position.ToString()).ToList(),
                standing.BeneficialOwner?.Select(basis => basis.ToString()).ToList(),
                standing.ActsOnBehalf,
                standing.Authority,
                standing.HoldsLogin,
                standing.Note)
            : new DueDiligenceSubmissionPartyDto(party.PublicId, party.Kind.ToString(), party.Role.ToString(), person, entity);
    }

    /// <summary>Due-diligence-entities R41: the person of <paramref name="party"/>, or null for an entity.</summary>
    public static DueDiligencePersonDto? PersonOf(DueDiligenceParty party, DueDiligenceSubmission submission) =>
        party.Kind == PartyKind.Person ? Person(submission.ParticularsOf(party)) : null;

    /// <summary>Due-diligence-entities R41: the entity of <paramref name="party"/>, or null for a person. The Customer
    /// party of a trust carries its classes and objects.</summary>
    public static DueDiligenceEntityDto? EntityOf(DueDiligenceParty party, DueDiligenceSubmission submission, HolderKind holderKind)
    {
        if (party.Kind != PartyKind.Entity)
        {
            return null;
        }

        var entity = submission.EntityOf(party) ?? EntityParticulars.Empty;
        var address = Address(entity.Address);
        var countryName = entity.Country is { } country ? CountryName(country) : null;
        return party.Role == PartyRole.Customer && holderKind == HolderKind.Trust
            ? new DueDiligenceTrustEntityDto(
                entity.LegalName, entity.LegalForm, entity.Country, countryName, entity.RegistrationNumber, entity.FormedOn,
                address, entity.Structure, entity.BeneficiaryClasses, entity.CharitableObjects)
            : new DueDiligenceEntityDto(
                entity.LegalName, entity.LegalForm, entity.Country, countryName, entity.RegistrationNumber, entity.FormedOn,
                address, entity.Structure);
    }

    public static DueDiligenceAddressDto? Address(Address? address) =>
        address is null ? null : new DueDiligenceAddressDto(address.Lines, address.Country, CountryName(address.Country));

    /// <summary>Fund-units R44: the address in the current submission of the record of each Customer that has one: where the
    /// person lives, or the address of the entity.</summary>
    public static async Task<IReadOnlyDictionary<int, DueDiligenceAddressDto>> AddressesAsync(
        IApplicationDbContext db, int tenantId, IReadOnlyCollection<int> customerIds, CancellationToken cancellationToken)
    {
        var records = await db.DueDiligenceRecords.IgnoreQueryFilters().AsNoTrackingWithIdentityResolution()
            .Include(record => record.Parties)
            .Include(record => record.Submissions).ThenInclude(submission => submission.Particulars)
            .Include(record => record.Submissions).ThenInclude(submission => submission.EntityParticulars)
            .Where(record => record.TenantId == tenantId && customerIds.Contains(record.CustomerId))
            .ToListAsync(cancellationToken);
        var addresses = new Dictionary<int, DueDiligenceAddressDto>();
        foreach (var record in records)
        {
            var particulars = record.CurrentSubmission.PartyParticularsOf(record.CustomerParty);
            if (Address(particulars.Person?.Address ?? particulars.Entity?.Address) is { } address)
            {
                addresses[record.CustomerId] = address;
            }
        }

        return addresses;
    }

    public static DueDiligenceRelationshipDto Relationship(DueDiligenceRelationship relationship) => new(
        relationship.Purpose,
        relationship.SourceOfFunds,
        relationship.ExpectedDeposits is { } deposits ? new DueDiligenceAmountDto(deposits.Amount, deposits.Currency) : null,
        relationship.ExpectedActivity,
        relationship.SourceOfWealth);

    public static IReadOnlyList<string> Names(IReadOnlyList<DueDiligenceItem> items) =>
        items.Select(item => item.ToString()).ToList();

    private static string CountryName(string code) =>
        Domain.Instruments.Countries.All.FirstOrDefault(country => country.Code == code)?.Name ?? code;
}
