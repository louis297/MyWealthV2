using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-identity-checks R1, R10 to R13: <c>POST …/due-diligence/parties/{partyId}/identity-checks</c>, one
/// check of the party by the Tenant's identity check provider. A class whose <see cref="ToString"/> names the Customer
/// and the party only, never the consent (R46).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn + "," + Policies.DueDiligenceManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class AskIdentityCheckCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid PartyId { get; set; }

    /// <summary>R11: the id of one identity document of the party, or null.</summary>
    public Guid? Document { get; init; }

    /// <summary>R12.</summary>
    public IdentityCheckConsentBody? Consent { get; init; }

    /// <summary>R10: the row version of the record that the staff read returned.</summary>
    public string? RowVersion { get; init; }

    public override string ToString() =>
        $"{nameof(AskIdentityCheckCommand)} {{ CustomerId = {CustomerId}, PartyId = {PartyId} }}";
}

/// <summary>R12: <c>consent</c> as it is sent.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class IdentityCheckConsentBody
{
    /// <summary>A day as <c>yyyy-MM-dd</c>.</summary>
    public string? GivenOn { get; init; }

    public string? How { get; init; }

    public override string ToString() => nameof(IdentityCheckConsentBody);
}

public class AskIdentityCheckCommandValidator : AbstractValidator<AskIdentityCheckCommand>
{
    public AskIdentityCheckCommandValidator(TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R46).
        RuleFor(command => command.Consent)
            .Must(consent => IsConsent(consent, EvidenceReader.Today(time)))
            .WithMessage(IdentityCheckConsent.Message);
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }

    private static bool IsConsent(IdentityCheckConsentBody? consent, DateOnly today) =>
        consent is not null
        && DueDiligenceBodies.TryParseDay(consent.GivenOn, out var givenOn)
        && givenOn is { } day
        && EvidenceDays.IsTypedDay(day, today)
        && PersonParticulars.Normalise(consent.How) is { Length: <= IdentityCheckConsent.HowMaxLength };
}

public class AskIdentityCheckCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IIdentityCheckConnections connections)
    : IRequestHandler<AskIdentityCheckCommand, Guid>
{
    public const string EntityMessage = "Only a person has an identity check.";

    public const string NoProviderMessage = "The firm has no identity check provider.";

    public const string WaitingMessage = "An identity check of this party with these details is already waiting for its answer.";

    public const string TwentyMessage = "A party holds at most 20 identity checks.";

    public const string DocumentMessage = "Document must be an identity document of this party that holds a number.";

    public async Task<Guid> Handle(AskIdentityCheckCommand request, CancellationToken cancellationToken)
    {
        var (customer, record, party) = await EvidenceReader.PartyAsync(
            db, currentUser, request.CustomerId, request.PartyId, cancellationToken);

        // R10: the check is of the particulars the person read.
        if (!string.Equals(Convert.ToBase64String(record.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        // R13: a person in the current submission with a name and a date of birth.
        var submission = record.CurrentSubmission;
        if (party.Kind != PartyKind.Person)
        {
            throw Refused("Party", EntityMessage);
        }

        if (!submission.Holds(party))
        {
            throw Refused("Party", RecordIdentityVerificationCommandHandler.NotInSubmissionMessage);
        }

        var particulars = submission.ParticularsOf(party);
        if (ScreenedParticulars.Of(particulars) is null)
        {
            throw Refused("Party", DueDiligenceIdentityCheck.NoParticularsMessage);
        }

        var connection = await db.Tenants.AsNoTracking()
            .Where(tenant => tenant.Id == customer.TenantId)
            .Select(tenant => tenant.IdentityCheckConnection)
            .SingleAsync(cancellationToken);
        var provider = connections.Find(connection) ?? throw Refused("IdentityCheck", NoProviderMessage);

        // R11: one identity document of the party that is not removed and holds a number.
        int? documentId = null;
        if (request.Document is { } documentPublicId)
        {
            var document = await db.IdentityDocuments.AsNoTracking()
                .SingleOrDefaultAsync(row => row.PublicId == documentPublicId && row.PartyId == party.Id, cancellationToken);
            if (document is not { IsRemoved: false, Group: DocumentGroup.Identity, Number: not null })
            {
                throw Refused("Document", DocumentMessage);
            }

            documentId = document.Id;
        }

        // R13: not while one of the same details waits, and at most 20 that are not cancelled.
        var held = await db.DueDiligenceIdentityChecks.AsNoTracking()
            .Where(check => check.PartyId == party.Id && check.Status != IdentityCheckStatus.Cancelled)
            .ToListAsync(cancellationToken);
        if (held.Any(check => check.WaitsFor(particulars, documentId)))
        {
            throw Refused("IdentityCheck", WaitingMessage);
        }

        if (held.Count >= DueDiligenceIdentityCheck.MaxPerParty)
        {
            throw Refused("IdentityCheck", TwentyMessage);
        }

        var at = timeProvider.GetUtcNow();
        var consent = IdentityCheckConsent.Create(
            EvidenceBodies.Day(request.Consent!.GivenOn), request.Consent.How, DateOnly.FromDateTime(at.UtcDateTime));
        var identityCheck = DueDiligenceIdentityCheck.Ask(
            record.TenantId,
            record.Id,
            party.Id,
            submission.Id,
            particulars,
            documentId,
            consent,
            provider.Name,
            provider.Country,
            DueDiligenceActions.Caller(currentUser),
            at);
        db.DueDiligenceIdentityChecks.Add(identityCheck);
        await db.SaveChangesAsync(cancellationToken);
        return identityCheck.PublicId;
    }

    private static ValidationException Refused(string field, string message) => new([new ValidationFailure(field, message)]);
}
