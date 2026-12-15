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
/// Due-diligence-screening R1, R10, R12: <c>POST …/due-diligence/parties/{partyId}/screenings/request</c>, a new
/// screening of the party by the Tenant's provider. A class whose <see cref="ToString"/> names the Customer and the
/// party only (R57).
/// </summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class RequestPartyScreeningCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid PartyId { get; set; }

    /// <summary>R12: the row version of the record that the staff read returned.</summary>
    public string? RowVersion { get; init; }

    public override string ToString() =>
        $"{nameof(RequestPartyScreeningCommand)} {{ CustomerId = {CustomerId}, PartyId = {PartyId} }}";
}

public class RequestPartyScreeningCommandValidator : AbstractValidator<RequestPartyScreeningCommand>
{
    public RequestPartyScreeningCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }
}

public class RequestPartyScreeningCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IScreeningConnections connections)
    : IRequestHandler<RequestPartyScreeningCommand, Guid>
{
    public const string NoProviderMessage = "The firm has no screening provider.";

    public const string WaitingMessage = "A screening of this party is already waiting for its answer.";

    public async Task<Guid> Handle(RequestPartyScreeningCommand request, CancellationToken cancellationToken)
    {
        var (customer, record, party) = await EvidenceReader.PartyAsync(
            db, currentUser, request.CustomerId, request.PartyId, cancellationToken);
        if (!string.Equals(Convert.ToBase64String(record.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        var connection = await db.Tenants.AsNoTracking()
            .Where(tenant => tenant.Id == customer.TenantId)
            .Select(tenant => tenant.ScreeningConnection)
            .SingleAsync(cancellationToken);
        if (connection is null || !connections.IsConfigured(connection))
        {
            throw Refused("Screening", NoProviderMessage);
        }

        var submission = record.CurrentSubmission;

        // Due-diligence-entities R32: a party in the current submission; a former one is not screened.
        if (!submission.Holds(party))
        {
            throw Refused("Party", RecordIdentityVerificationCommandHandler.NotInSubmissionMessage);
        }

        var particulars = submission.ParticularsOf(party);
        if (party.Kind != PartyKind.Person || ScreenedParticulars.Of(particulars) is null)
        {
            throw Refused("Party", DueDiligenceScreening.NoParticularsMessage);
        }

        // R12: a new answer is asked for even when one covers the party, but not while one of the same name waits.
        if (await db.DueDiligenceScreenings.AsNoTracking()
                .Where(screening => screening.PartyId == party.Id && screening.Status == ScreeningStatus.Pending)
                .ToListAsync(cancellationToken) is var waiting
            && waiting.Any(screening => screening.WaitsFor(particulars)))
        {
            throw Refused("Screening", WaitingMessage);
        }

        var screening = DueDiligenceScreening.Request(
            record.TenantId,
            record.Id,
            party.Id,
            submission.Id,
            particulars,
            ScreeningTrigger.Request,
            connection,
            DueDiligenceActions.Caller(currentUser),
            timeProvider.GetUtcNow());
        db.DueDiligenceScreenings.Add(screening);
        await db.SaveChangesAsync(cancellationToken);
        return screening.PublicId;
    }

    private static ValidationException Refused(string field, string message) => new([new ValidationFailure(field, message)]);
}
