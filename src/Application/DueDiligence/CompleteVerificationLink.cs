using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-identity-checks R1, R28: <c>POST …/due-diligence/verifications/{verificationId}/link/complete</c>. A
/// class whose <see cref="ToString"/> names the Customer and the verification only, never the note (R46).
/// </summary>
[Authorize(Policy = Policies.CustomersManage + "," + Policies.CustomersManageOwn)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class CompleteVerificationLinkCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid VerificationId { get; set; }

    /// <summary>A day as <c>yyyy-MM-dd</c>.</summary>
    public string? CompletedOn { get; init; }

    public string? Note { get; init; }

    /// <summary>R29: the PublicId of the deposit that made a link by first payment, or null.</summary>
    public Guid? Receipt { get; init; }

    public override string ToString() =>
        $"{nameof(CompleteVerificationLinkCommand)} {{ CustomerId = {CustomerId}, VerificationId = {VerificationId} }}";
}

public class CompleteVerificationLinkCommandValidator : AbstractValidator<CompleteVerificationLinkCommand>
{
    public CompleteVerificationLinkCommandValidator(TimeProvider time)
    {
        // Every message names the field and the rule, never the value sent (R46).
        RuleFor(command => command.CompletedOn)
            .Must(day => DueDiligenceBodies.TryParseDay(day, out var completedOn)
                         && completedOn is { } on
                         && EvidenceDays.IsTypedDay(on, EvidenceReader.Today(time)))
            .WithName("Link")
            .OverridePropertyName("Link")
            .WithMessage(VerificationLink.CompletedOnMessage);
        RuleFor(command => command.Note)
            .Must(note => note is null || PersonParticulars.Normalise(note) is { Length: <= VerificationLink.NoteMaxLength })
            .WithMessage(VerificationLink.NoteMessage);
    }
}

public class CompleteVerificationLinkCommandHandler(
    IApplicationDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider)
    : IRequestHandler<CompleteVerificationLinkCommand>
{
    public async Task Handle(CompleteVerificationLinkCommand request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var partyIds = EvidenceReader.PartyIdsOf(db, customer.Id);
        var verification = await db.IdentityVerifications
                               .SingleOrDefaultAsync(
                                   row => row.PublicId == request.VerificationId && partyIds.Contains(row.PartyId),
                                   cancellationToken)
                           ?? throw new NotFoundException("Verification", request.VerificationId);

        // R28: a completion adds a fact and changes no cover, so it is made in any status of the record.
        var at = timeProvider.GetUtcNow();
        var completedOn = EvidenceBodies.Day(request.CompletedOn)!.Value;
        if (verification.CompletionRefusalsOf(completedOn, request.Note, false, DateOnly.FromDateTime(at.UtcDateTime)) is
            { Count: > 0 } refusals)
        {
            throw new ValidationException(refusals.Select(refusal => new ValidationFailure(refusal.Field, refusal.Message)));
        }

        verification.CompleteLink(completedOn, request.Note, null, DueDiligenceActions.Caller(currentUser), at);
        await db.SaveChangesAsync(cancellationToken);
    }
}
