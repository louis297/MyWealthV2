using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-evidence R1 to R4, R22 to R26; due-diligence-enhanced R23, R24, R26:
/// <c>POST …/due-diligence/parties/{partyId}/verifications</c>. The body carries no name, no date of birth, no address
/// and no source: the platform copies them from the record. A class whose
/// <see cref="ToString"/> names the Customer and the party only (R38).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RecordIdentityVerificationCommand : IRequest<Guid>
{
    private readonly string? _rowVersion;

    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid PartyId { get; set; }

    public List<string?>? Verifies { get; init; }

    public string? Method { get; init; }

    public List<Guid>? Documents { get; init; }

    /// <summary>Due-diligence-identity-checks R23: the identity checks the verification rests on.</summary>
    public List<Guid>? IdentityChecks { get; init; }

    /// <summary>Due-diligence-identity-checks R27: the link of an electronic verification, or null.</summary>
    public VerificationLinkBody? Link { get; init; }

    /// <summary>R25: a day as <c>yyyy-MM-dd</c>.</summary>
    public string? VerifiedOn { get; init; }

    public string? Source { get; init; }

    public string? SourceReference { get; init; }

    public string? Note { get; init; }

    /// <summary>Due-diligence-reliance R13: the inward arrangement a verification by reliance names.</summary>
    public Guid? RelianceArrangement { get; init; }

    /// <summary>R23: the row version of the record, as the staff read of KY1 returned it.</summary>
    public string? RowVersion
    {
        get => _rowVersion;
        init
        {
            _rowVersion = value;
            RowVersionSent = true;
        }
    }

    [JsonIgnore]
    public bool RowVersionSent { get; private init; }

    public override string ToString() =>
        $"{nameof(RecordIdentityVerificationCommand)} {{ CustomerId = {CustomerId}, PartyId = {PartyId} }}";
}

/// <summary>Due-diligence-identity-checks R27: <c>link</c> as it is sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class VerificationLinkBody
{
    public string? Mechanism { get; init; }

    public string? Note { get; init; }

    /// <summary>A day as <c>yyyy-MM-dd</c>, or null while the link is open.</summary>
    public string? CompletedOn { get; init; }

    public override string ToString() => nameof(VerificationLinkBody);
}

public class RecordIdentityVerificationCommandValidator : AbstractValidator<RecordIdentityVerificationCommand>
{
    public const string RowVersionMessage = "RowVersion is required.";

    public RecordIdentityVerificationCommandValidator(TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R38).
        RuleFor(command => command).Custom((command, context) =>
        {
            var refusals = new List<DueDiligenceRefusal>();
            var verifiesAreNames = VerificationBodies.TryParseVerifies(command.Verifies, out var verifies);
            if (!verifiesAreNames)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(command.Verifies), IdentityVerification.VerifiesMessage));
            }

            var documents = command.Documents ?? [];
            if (documents.Distinct().Count() != documents.Count)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(command.Documents), IdentityVerification.DocumentsMessage));
            }

            // Due-diligence-identity-checks R23: no check named twice.
            var identityChecks = command.IdentityChecks ?? [];
            if (identityChecks.Distinct().Count() != identityChecks.Count)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(command.IdentityChecks), IdentityVerification.IdentityChecksMessage));
            }

            var verifiedOnIsDay = DueDiligenceBodies.TryParseDay(command.VerifiedOn, out var verifiedOn);
            if (!verifiedOnIsDay)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(command.VerifiedOn), IdentityVerification.VerifiedOnMessage));
            }

            if (!EvidenceBodies.TryParseEnum<VerificationMethod>(command.Method, out var method))
            {
                refusals.Add(new DueDiligenceRefusal(nameof(command.Method), IdentityVerification.MethodMessage));
            }
            else
            {
                refusals.AddRange(IdentityVerification.ShapeRefusalsOf(
                    verifiesAreNames ? verifies : [VerifiedParticular.Name],
                    method,
                    documents.Count,
                    command.Source,
                    command.SourceReference,
                    command.Note,
                    verifiedOnIsDay ? verifiedOn : EvidenceReader.Today(time),
                    EvidenceReader.Today(time),
                    identityChecks.Count,
                    namesArrangement: command.RelianceArrangement is not null));
            }

            // Due-diligence-identity-checks R27: the link, at its field.
            if (command.Link is not null)
            {
                if (!VerificationBodies.TryParseLink(command.Link, out var link))
                {
                    refusals.Add(new DueDiligenceRefusal(nameof(command.Link), VerificationLink.ShapeMessage));
                }
                else if (EvidenceBodies.TryParseEnum<VerificationMethod>(command.Method, out var linkMethod))
                {
                    refusals.AddRange(VerificationLink.RefusalsOf(linkMethod, link, EvidenceReader.Today(time)));
                }
            }

            if (!command.RowVersionSent || command.RowVersion is null)
            {
                refusals.Add(new DueDiligenceRefusal(nameof(command.RowVersion), RowVersionMessage));
            }

            foreach (var refusal in refusals.DistinctBy(refusal => refusal.Field))
            {
                context.AddFailure(refusal.Field, refusal.Message);
            }
        });
    }
}

/// <summary>Reads the body of a verification.</summary>
internal static class VerificationBodies
{
    /// <summary>Due-diligence-identity-checks R27: <c>link</c> as a statement; an unknown mechanism or a day that is
    /// not one → false.</summary>
    public static bool TryParseLink(VerificationLinkBody? body, out LinkStatement? link)
    {
        link = null;
        if (body is null)
        {
            return true;
        }

        if (!EvidenceBodies.TryParseEnum<LinkMechanism>(body.Mechanism, out var mechanism)
            || !DueDiligenceBodies.TryParseDay(body.CompletedOn, out var completedOn))
        {
            return false;
        }

        link = new LinkStatement(mechanism, body.Note, completedOn);
        return true;
    }

    /// <summary>R23: the names of <c>verifies</c>; an unknown name or <c>null</c> → false.</summary>
    public static bool TryParseVerifies(List<string?>? names, out IReadOnlyList<VerifiedParticular> verifies)
    {
        var parsed = new List<VerifiedParticular>();
        verifies = parsed;
        if (names is null)
        {
            return false;
        }

        foreach (var name in names)
        {
            if (!EvidenceBodies.TryParseEnum<VerifiedParticular>(name, out var particular))
            {
                return false;
            }

            parsed.Add(particular);
        }

        return true;
    }
}

public class RecordIdentityVerificationCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<RecordIdentityVerificationCommand, Guid>
{
    /// <summary>Due-diligence-entities R43.</summary>
    public const string NotInSubmissionMessage = "The party is not in the current submission.";

    private const string Party = "Party";

    public async Task<Guid> Handle(RecordIdentityVerificationCommand request, CancellationToken cancellationToken)
    {
        var (customer, record, party) = await EvidenceReader.PartyAsync(
            db, currentUser, request.CustomerId, request.PartyId, cancellationToken);

        // R23: the particulars the person had in front of them.
        if (!string.Equals(Convert.ToBase64String(record.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        // Due-diligence-decision R8: the evidence of a submitted record does not move.
        if (record.EvidenceRefusal() is { } refusal)
        {
            throw DueDiligenceActions.StatusRefused(refusal);
        }

        // Due-diligence-entities R43: no verification is recorded on a former party.
        if (!record.CurrentSubmission.Holds(party))
        {
            throw new Common.Exceptions.ValidationException(
                [new ValidationFailure(nameof(Party), NotInSubmissionMessage)]);
        }

        VerificationBodies.TryParseVerifies(request.Verifies, out var verifies);
        EvidenceBodies.TryParseEnum<VerificationMethod>(request.Method, out var method);
        var ids = request.Documents ?? [];
        var found = await db.IdentityDocuments
            .Where(document => ids.Contains(document.PublicId))
            .ToDictionaryAsync(document => document.PublicId, cancellationToken);
        var documents = ids.Select(id => found.GetValueOrDefault(id)).ToList();
        var checkIds = request.IdentityChecks ?? [];
        var foundChecks = await db.DueDiligenceIdentityChecks
            .Where(check => checkIds.Contains(check.PublicId))
            .ToDictionaryAsync(check => check.PublicId, cancellationToken);
        var identityChecks = checkIds.Select(id => foundChecks.GetValueOrDefault(id)).ToList();
        var submission = record.CurrentSubmission;
        var particulars = submission.PartyParticularsOf(party);
        var relationship = EvidenceReader.RelationshipOf(party, submission);

        // Due-diligence-reliance R13: the arrangement under the tenant filter; one of another Tenant is not found.
        var arrangement = request.RelianceArrangement is { } arrangementId
            ? await db.RelianceArrangements.AsNoTracking()
                .SingleOrDefaultAsync(row => row.PublicId == arrangementId, cancellationToken)
            : null;
        if (IdentityVerification.EvidenceRefusalsOf(party.Id, particulars, verifies, method, documents, relationship, identityChecks)
                .Concat(IdentityVerification.RelianceRefusalsOf(method, arrangement))
                .ToList()
            is { Count: > 0 } refusals)
        {
            throw new Common.Exceptions.ValidationException(
                refusals.Select(refusal => new ValidationFailure(refusal.Field, refusal.Message)));
        }

        var caller = currentUser.Person!;
        var verification = IdentityVerification.Record(
            customer.TenantId!.Value,
            party.Id,
            submission.Id,
            particulars,
            verifies,
            method,
            documents!,
            EvidenceBodies.Day(request.VerifiedOn)!.Value,
            request.Source,
            request.SourceReference,
            request.Note,
            caller.Id,
            caller.Name,
            timeProvider.GetUtcNow(),
            relationship: relationship,
            identityChecks: identityChecks!,
            link: VerificationBodies.TryParseLink(request.Link, out var link) ? link : null,
            arrangement: arrangement);
        db.IdentityVerifications.Add(verification);
        await db.SaveChangesAsync(cancellationToken);
        return verification.PublicId;
    }
}
