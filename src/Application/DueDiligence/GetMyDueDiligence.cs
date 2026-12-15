using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-records R24: <c>GET /users/me/due-diligence</c>, the caller's own particulars and what is
/// missing when the caller is a Customer; any other role → 404. Due-diligence-enhanced R37: it reads the same at either
/// level, with no level, no source, no indicator and no supporting document. Due-diligence-entities R44: the entity, the
/// names and positions of the related parties, and in full only the particulars of the party that holds the login.</summary>
[Authorize(Policy = Policies.UsersMe)]
public record GetMyDueDiligenceQuery : IRequest<MyDueDiligenceDto>;

public class GetMyDueDiligenceQueryHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyDueDiligenceQuery, MyDueDiligenceDto>
{
    /// <summary>Due-diligence-decision R43: every status but <c>Approved</c>, a Customer with no record included.</summary>
    public const string InProgress = "InProgress";

    /// <summary>Due-diligence-enhanced R37, due-diligence-entities R44: what the record's <c>missing</c> leaves out for
    /// the Customer: the sources and the circumstance.</summary>
    private static readonly DueDiligenceItem[] Hidden =
        [DueDiligenceItem.SourceOfWealth, DueDiligenceItem.SourceOfFunds, DueDiligenceItem.Circumstance];

    /// <summary>Due-diligence-entities R44: the most each party's <c>unverified</c> lists, at either level.</summary>
    private static readonly string[] Unverified =
    [
        nameof(VerifiedParticular.Name), nameof(VerifiedParticular.DateOfBirth), nameof(VerifiedParticular.Structure),
        nameof(VerifiedParticular.Authority)
    ];

    public async Task<MyDueDiligenceDto> Handle(GetMyDueDiligenceQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.Role != UserRole.Customer || currentUser.Person is not { } person)
        {
            throw new NotFoundException("Due diligence record", currentUser.PublicId ?? Guid.Empty);
        }

        var record = await DueDiligenceReader.RecordAsync(db, person.Id, tracked: false, cancellationToken);
        if (record is null)
        {
            return new MyDueDiligenceDto(
                InProgress, null, [], DueDiligenceReader.Names(DueDiligenceRecord.MissingWithoutRecord), null);
        }

        var submission = record.CurrentSubmission;
        var partyIds = record.Parties.Select(party => party.Id).ToList();
        var verifications = await EvidenceReader.VerificationsAsync(db, partyIds, cancellationToken);
        var documents = (await db.IdentityDocuments.AsNoTracking()
                .Where(row => partyIds.Contains(row.PartyId) && row.RemovedAt == null)
                .OrderBy(row => row.RecordedAt).ThenBy(row => row.Id)
                .Select(row => new { row.PartyId, row.Type, row.RecordedAt })
                .ToListAsync(cancellationToken))
            .Where(row => IdentityDocument.GroupOf(row.Type) is DocumentGroup.Identity or DocumentGroup.Entity)
            .ToList();
        return new MyDueDiligenceDto(
            record.Status == DueDiligenceSubmissionStatus.Approved ? nameof(DueDiligenceSubmissionStatus.Approved) : InProgress,
            record.HolderKind.ToString(),
            record.PartiesIn(submission)
                .Select(party => PartyOf(
                    record,
                    party,
                    EvidenceReader.Unverified(party, submission, verifications).Where(Unverified.Contains).ToList(),
                    documents
                        .Where(document => document.PartyId == party.Id)
                        .Select(document => new MyIdentityDocumentDto(document.Type.ToString(), document.RecordedAt))
                        .ToList()))
                .ToList(),
            DueDiligenceReader.Names(record.Missing().Where(item => !Hidden.Contains(item)).ToList()),
            submission.UpdatedAt);
    }

    /// <summary>Due-diligence-entities R44: a party as the Customer reads it. The Customer party in full, but an entity's
    /// structure; a related party with what it is to the Customer and its names, and in full only when it holds the
    /// login.</summary>
    private static MyDueDiligencePartyDto PartyOf(
        DueDiligenceRecord record,
        DueDiligenceParty party,
        IReadOnlyList<string> unverified,
        IReadOnlyList<MyIdentityDocumentDto> documents)
    {
        var submission = record.CurrentSubmission;
        var person = party.Kind == PartyKind.Person ? submission.ParticularsOf(party) : null;
        var entity = party.Kind == PartyKind.Entity ? submission.EntityOf(party) ?? EntityParticulars.Empty : null;
        if (submission.StandingOf(party) is not { } standing)
        {
            return new MyDueDiligencePartyDto(
                party.Kind.ToString(),
                party.Role.ToString(),
                person is null ? null : DueDiligenceReader.Person(person),
                entity is null ? null : CustomerEntity(entity, record.HolderKind),
                unverified,
                documents);
        }

        return new MyDueDiligenceRelatedPartyDto(
            party.Kind.ToString(),
            party.Role.ToString(),
            person is null ? null
            : standing.HoldsLogin ? DueDiligenceReader.Person(person)
            : new MyPersonNameDto(person.FirstName, person.MiddleNames, person.FamilyName),
            entity is null ? null : new MyEntityNameDto(entity.LegalName),
            unverified,
            documents,
            standing.Positions.Select(position => position.ToString()).ToList(),
            standing.BeneficialOwner?.Select(basis => basis.ToString()).ToList(),
            standing.ActsOnBehalf,
            standing.HoldsLogin,
            DueDiligenceReader.Names(record.MissingOf(party)));
    }

    private static MyEntityDto CustomerEntity(EntityParticulars entity, HolderKind holderKind)
    {
        var address = DueDiligenceReader.Address(entity.Address);
        var countryName = entity.Country is { } country
            ? Domain.Instruments.Countries.All.FirstOrDefault(row => row.Code == country)?.Name ?? country
            : null;
        return holderKind == HolderKind.Trust
            ? new MyTrustEntityDto(
                entity.LegalName, entity.LegalForm, entity.Country, countryName, entity.RegistrationNumber, entity.FormedOn,
                address, entity.BeneficiaryClasses, entity.CharitableObjects)
            : new MyEntityDto(
                entity.LegalName, entity.LegalForm, entity.Country, countryName, entity.RegistrationNumber, entity.FormedOn,
                address);
    }
}
