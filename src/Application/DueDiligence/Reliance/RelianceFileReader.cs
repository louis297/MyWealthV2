using Microsoft.Extensions.DependencyInjection;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Models;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.DueDiligence.Reliance;

/// <summary>
/// Due-diligence-reliance R25, R26: the content of a reliance file. It asks the reader of the record, of the submissions
/// and of the evidence, as the routes give them to the caller, and takes from them only what
/// <see cref="RelianceFileContent"/> holds.
/// </summary>
public sealed class RelianceFileReader(IServiceProvider services, IApplicationDbContext db)
{
    /// <summary>Large enough that a paged route gives every row in one page.</summary>
    private const int AllRows = 100_000;

    /// <summary>The record of <paramref name="customerId"/>, which the caller may read, as the staff read gives it.</summary>
    public Task<DueDiligenceDto> RecordAsync(Guid customerId, CancellationToken cancellationToken) =>
        Ask<GetCustomerDueDiligenceQuery, DueDiligenceDto>(new(customerId), cancellationToken);

    /// <summary>R25: the content of the approved submission of <paramref name="record"/>, an approved record of
    /// <paramref name="customerId"/>.</summary>
    public async Task<RelianceFileContent> ReadAsync(Guid customerId, DueDiligenceDto record, CancellationToken cancellationToken)
    {
        var tenantId = await db.Users.AsNoTracking()
            .Where(user => user.PublicId == customerId)
            .Select(user => user.TenantId)
            .SingleAsync(cancellationToken);
        var tenant = await db.Tenants.AsNoTracking().SingleAsync(row => row.Id == tenantId, cancellationToken);
        var lines = await Ask<GetDueDiligenceSubmissionsQuery, PagedList<DueDiligenceSubmissionDto>>(
            new(customerId, 1, AllRows), cancellationToken);
        var firstApprovedAt = lines.Items
            .Where(line => line.Decision is { Outcome: "Approved" })
            .Min(line => line.Decision!.At);
        var approved = await Ask<GetDueDiligenceSubmissionQuery, DueDiligenceSubmissionItemDto>(
            new(customerId, record.Approved!.Number), cancellationToken);
        var evidence = await Ask<GetCustomerEvidenceQuery, CustomerEvidenceDto>(new(customerId), cancellationToken);
        return Project(
            tenant.Name, tenant.FirmDetails, customerId, record.HolderKind!,
            DateOnly.FromDateTime(firstApprovedAt.UtcDateTime), approved, evidence);
    }

    /// <summary>R25: the content of the approved submission <paramref name="approved"/>, the evidence it rests on and the
    /// documents those verifications rest on, and nothing else.</summary>
    public static RelianceFileContent Project(
        string tenantName,
        FirmDetails firmDetails,
        Guid customerId,
        string holderKind,
        DateOnly firstApprovedOn,
        DueDiligenceSubmissionItemDto approved,
        CustomerEvidenceDto evidence)
    {
        // R25 section 2: every party of the approved submission, the Customer party first, as that submission holds it.
        var parties = approved.Parties
            .OrderBy(party => party.Role == "Customer" ? 0 : 1)
            .Select(party => new RelianceFileParty(
                party.Id,
                NameOf(party.Person, party.Entity),
                party.Kind,
                party.Role,
                party.Person,
                party.Entity,
                party is DueDiligenceSubmissionRelatedPartyDto related
                    ? new RelianceFileStanding(related.Positions, related.BeneficialOwner, related.ActsOnBehalf, related.Authority)
                    : null))
            .ToList();
        var names = parties.ToDictionary(party => party.Id, party => party.Name);

        // R25: at the enhanced level, each source the enhanced part says the firm examines, as the submission states it.
        var sources = (approved.Enhanced?.Examines ?? [])
            .Select(source => new RelianceFileSource(
                source,
                source == "SourceOfWealth" ? approved.Relationship.SourceOfWealth : approved.Relationship.SourceOfFunds))
            .ToList();

        // R25 section 3: each verification the approved submission rests on, the oldest first.
        var restsOn = approved.RestsOn.ToHashSet();
        var verifications = evidence.Parties
            .SelectMany(party => party.Verifications.Select(verification => (party, verification)))
            .Where(row => restsOn.Contains(row.verification.Id))
            .OrderBy(row => row.verification.RecordedAt).ThenBy(row => row.verification.Id)
            .ToList();
        var checks = evidence.Parties.SelectMany(party => party.IdentityChecks).ToDictionary(check => check.Id);
        var documents = evidence.Parties.SelectMany(party => party.Documents).ToDictionary(document => document.Id);
        var printed = verifications
            .SelectMany(row => row.verification.Documents)
            .Where(documents.ContainsKey)
            .Distinct()
            .Select(id => documents[id])
            .ToList();
        var copy = 0;
        return new RelianceFileContent(
            tenantName,
            firmDetails,
            customerId,
            holderKind,
            parties.First().Name,
            DateOnly.FromDateTime(approved.Decision!.At.UtcDateTime),
            approved.Decision.Level ?? approved.Level ?? "Standard",
            firstApprovedOn,
            parties,
            sources,
            verifications
                .Select(row => new RelianceFileVerification(
                    row.verification.Id,
                    names.GetValueOrDefault(row.party.Id, row.party.Role),
                    row.verification.Method,
                    row.verification.Verifies,
                    row.verification.Verified,
                    row.verification.VerifiedOn,
                    row.verification.Source,
                    row.verification.SourceReference,
                    row.verification.Documents.Where(documents.ContainsKey).ToList(),
                    row.verification.IdentityChecks
                        .Where(checks.ContainsKey)
                        .Select(id => new RelianceFileIdentityCheck(checks[id].AnsweredAt, checks[id].Reference, checks[id].Results))
                        .ToList(),
                    row.verification.Link is { } link
                        ? new RelianceFileLink(link.Mechanism, link.Completed?.On)
                        : null,
                    row.verification.Withdrawn is { } withdrawn ? DateOnly.FromDateTime(withdrawn.At.UtcDateTime) : null,
                    row.verification.Reliance is { } reliance
                        ? new RelianceFileReliance(
                            reliance.Arrangement.FirmName,
                            reliance.Arrangement.Basis,
                            reliance.Records?.State ?? "NotRequested",
                            reliance.Records?.RequestedOn,
                            reliance.Records?.ReceivedOn)
                        : null))
                .ToList(),
            printed
                .Select(document => new RelianceFileDocument(
                    document.Id,
                    document.Type,
                    document.Group,
                    document.Description,
                    document.IssuingCountryName ?? document.IssuingCountry,
                    document.Number,
                    document.IssueDate,
                    document.ExpiryDate,
                    document.Expired == true,
                    document.Certification,
                    document.Copies
                        .Select(row => new RelianceFileCopy(++copy, row.Id, document.Type, row.ContentType, row.SizeBytes, row.Sha256))
                        .ToList()))
                .ToList());
    }

    private static string NameOf(DueDiligencePersonDto? person, DueDiligenceEntityDto? entity)
    {
        if (person is not null)
        {
            var name = string.Join(' ', new[] { person.FirstName, person.MiddleNames, person.FamilyName }
                .Where(part => !string.IsNullOrWhiteSpace(part)));
            return name.Length == 0 ? "Not provided" : name;
        }

        return entity?.LegalName ?? "Not provided";
    }

    private Task<TResult> Ask<TRequest, TResult>(TRequest request, CancellationToken cancellationToken)
        where TRequest : IRequest<TResult> =>
        services.GetRequiredService<IRequestHandler<TRequest, TResult>>().Handle(request, cancellationToken);
}
