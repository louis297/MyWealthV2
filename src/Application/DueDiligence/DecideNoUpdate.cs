using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>Due-diligence-review R25 to R27: <c>POST /users/customers/{customerId}/due-diligence/review/no-update</c>. A
/// class whose <see cref="ToString"/> names the Customer only, never the note (R44).</summary>
[Authorize(Policy = Policies.DueDiligenceApprove)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DecideNoUpdateCommand : IRequest<Guid>
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public IReadOnlyList<Guid>? Reasons { get; init; }

    public string? Note { get; init; }

    public override string ToString() => $"{nameof(DecideNoUpdateCommand)} {{ CustomerId = {CustomerId} }}";
}

public class DecideNoUpdateCommandValidator : AbstractValidator<DecideNoUpdateCommand>
{
    public DecideNoUpdateCommandValidator()
    {
        RuleFor(command => command.Reasons)
            .Must(reasons => reasons is { Count: > 0 and <= NoUpdateDecision.MaxReasons } && reasons.Distinct().Count() == reasons.Count)
            .WithMessage(NoUpdateDecision.ReasonsMessage);
        RuleFor(command => command.Note).Must(DueDiligenceActions.IsNote).WithMessage(DueDiligenceRecord.NoteMessage);
    }
}

public class DecideNoUpdateCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<DecideNoUpdateCommand, Guid>
{
    public async Task<Guid> Handle(DecideNoUpdateCommand request, CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var approved = await ReviewReader.ApprovedAsync(db, customer.Id, cancellationToken)
                       ?? throw DueDiligenceActions.StatusRefused(DueDiligenceReviewReason.NotApprovedMessage);

        // R25, R38: each a reason of this record that the caller may read; the record decides whether it is open.
        var ids = request.Reasons!;
        var kinds = ReviewReasonAccess.Readable(currentUser);
        var reasons = await db.DueDiligenceReviewReasons
            .Where(reason => ids.Contains(reason.PublicId) && reason.RecordId == approved.RecordId && kinds.Contains(reason.Kind))
            .ToListAsync(cancellationToken);
        if (reasons.Count != ids.Count)
        {
            throw Refused(NoUpdateDecision.ReasonsMessage);
        }

        // R27: whether the hit of each match is a match at this moment.
        var hitIds = reasons.Where(reason => reason.HitId is not null).Select(reason => reason.HitId!.Value).ToList();
        var standing = await db.ScreeningHits.AsNoTracking()
            .Where(hit => hitIds.Contains(hit.Id) && hit.Status == ScreeningHitStatus.Match)
            .Select(hit => hit.Id)
            .ToListAsync(cancellationToken);

        NoUpdateDecision decision;
        try
        {
            decision = NoUpdateDecision.Decide(
                approved.TenantId,
                approved.RecordId,
                approved.SubmissionId,
                DueDiligenceActions.Caller(currentUser),
                request.Note,
                timeProvider.GetUtcNow(),
                reasons.Select(reason => (reason, reason.HitId is { } hit && standing.Contains(hit))).ToList());
        }
        catch (DomainException exception) when (exception.Message != DueDiligenceRecord.NoteMessage)
        {
            throw Refused(exception.Message);
        }

        db.NoUpdateDecisions.Add(decision);
        await db.SaveChangesAsync(cancellationToken);
        return decision.PublicId;
    }

    private static ValidationException Refused(string message) =>
        new([new ValidationFailure(nameof(DecideNoUpdateCommand.Reasons), message)]);
}
