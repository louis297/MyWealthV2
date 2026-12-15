using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ForbiddenAccessException = MyWealthV2.Application.Common.Exceptions.ForbiddenAccessException;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-decision R15, R17 to R20; due-diligence-enhanced R1, R5, R27 to R29:
/// <c>POST /users/customers/{customerId}/due-diligence/approve</c>. A class
/// whose <see cref="ToString"/> names the Customer only, never the rating, its reason or the note (R46).
/// </summary>
[Authorize(Policy = Policies.DueDiligenceApprove)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ApproveDueDiligenceCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Level { get; init; }

    public string? RiskRating { get; init; }

    public string? RiskRatingReason { get; init; }

    public string? Note { get; init; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(ApproveDueDiligenceCommand)} {{ CustomerId = {CustomerId} }}";
}

/// <summary>
/// Due-diligence-decision R16, R17, R20: <c>POST /users/customers/{customerId}/due-diligence/decline</c>. A class whose
/// <see cref="ToString"/> names the Customer only, never the note (R46).
/// </summary>
[Authorize(Policy = Policies.DueDiligenceApprove)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DeclineDueDiligenceCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    public string? Note { get; init; }

    public string? RowVersion { get; init; }

    public override string ToString() => $"{nameof(DeclineDueDiligenceCommand)} {{ CustomerId = {CustomerId} }}";
}

public class ApproveDueDiligenceCommandValidator : AbstractValidator<ApproveDueDiligenceCommand>
{
    public const string RiskRatingMessage = "RiskRating must be a risk rating of the firm.";

    public ApproveDueDiligenceCommandValidator()
    {
        // R18; due-diligence-enhanced R5: Standard or Enhanced; Simplified is reserved.
        RuleFor(command => command.Level)
            .Must(level => level is nameof(DueDiligenceLevel.Standard) or nameof(DueDiligenceLevel.Enhanced))
            .WithMessage(DueDiligenceRecord.LevelMessage);
        RuleFor(command => command.RiskRating)
            .Must(rating => !string.IsNullOrWhiteSpace(rating))
            .WithMessage(RiskRatingMessage);
        RuleFor(command => command.RiskRatingReason)
            .Must(reason => DueDiligenceRecord.Text(reason, DueDiligenceRecord.ReasonMaxLength) is not null)
            .WithMessage(DueDiligenceRecord.RiskRatingReasonMessage);
        RuleFor(command => command.Note)
            .Must(DueDiligenceActions.IsNote)
            .When(command => command.Note is not null)
            .WithMessage(DueDiligenceRecord.OptionalNoteMessage);
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }
}

public class DeclineDueDiligenceCommandValidator : AbstractValidator<DeclineDueDiligenceCommand>
{
    public DeclineDueDiligenceCommandValidator()
    {
        RuleFor(command => command.Note).Must(DueDiligenceActions.IsNote).WithMessage(DueDiligenceRecord.NoteMessage);
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }
}

public class ApproveDueDiligenceCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<ApproveDueDiligenceCommand>
{
    public async Task Handle(ApproveDueDiligenceCommand request, CancellationToken cancellationToken)
    {
        // Due-diligence-enhanced R1: from the caller and the body, before the Customer is loaded.
        if (ApproveEnhancedPermission.Refuses(
                request.Level, policy => currentUser.Role is { } role && RolePermissions.Has(role, policy)))
        {
            throw new ForbiddenAccessException();
        }

        var (customer, record) = await DueDiligenceActions.LoadAsync(
            db, currentUser, request.CustomerId, request.RowVersion, cancellationToken);

        // R19, R25: only approve reads the Tenant's list; the rating is kept as the list has it.
        var tenant = await db.Tenants.AsNoTracking().Include(row => row.RiskRatingRows)
            .SingleAsync(row => row.Id == customer.TenantId, cancellationToken);
        var rating = tenant.RiskRatingNamed(request.RiskRating)
                     ?? throw new ValidationException(
                         [new ValidationFailure(nameof(request.RiskRating), ApproveDueDiligenceCommandValidator.RiskRatingMessage)]);

        // Due-diligence-enhanced R5, R28: the level of the submission, and a rating the list marks only at the level
        // Enhanced; both before the status and the four-eyes rule. The message names no rating.
        var level = Enum.Parse<DueDiligenceLevel>(request.Level!);
        var prepared = record.LevelOfCurrentSubmission;
        if (level != prepared)
        {
            throw LevelRefused(DueDiligenceRecord.LevelOfSubmissionMessage(prepared));
        }

        if (rating.RequiresEnhanced && level == DueDiligenceLevel.Standard)
        {
            throw LevelRefused(DueDiligenceRecord.RequiresEnhancedMessage);
        }

        // Due-diligence-screening R35, R40: a match as a politically exposed person needs the level Enhanced with that
        // circumstance; after the rating's flag and before the status.
        var screening = await ScreeningReader.LoadAsync(db, record, cancellationToken);
        if (screening.Matches.Contains(ScreeningHitKind.PoliticallyExposedPerson)
            && (level != DueDiligenceLevel.Enhanced
                || record.CurrentSubmission.Enhanced?.Circumstances.Contains(EnhancedCircumstance.PoliticallyExposedPerson) != true))
        {
            throw LevelRefused(PoliticallyExposedPersonMatchMessage);
        }

        var caller = DueDiligenceActions.Caller(currentUser);
        var adviser = await DueDiligenceActions.AdviserAsync(db, customer, cancellationToken);
        var shown = await DueDiligenceIndicators.LoadAsync(db, customer.Id, record, cancellationToken);

        // Due-diligence-screening R33, R34, R40: worked out here, refused by the record after the status and the
        // four-eyes rule.
        var held = screening.HasHitToDecide || (tenant.ScreeningApprovalWaits && !screening.Covered);
        var at = timeProvider.GetUtcNow();
        IReadOnlyList<int> answered = [];
        DueDiligenceActions.Act(() => answered = record.Approve(
            caller,
            at,
            level,
            rating,
            request.RiskRatingReason,
            request.Note,
            adviser,
            shown,
            ScreeningDecision.Of(screening, held)));

        // Due-diligence-review R24: in the transaction of the approval, each reason the submission answers that is
        // still open is closed by it.
        var approved = record.CurrentSubmission;
        var reasons = await db.DueDiligenceReviewReasons
            .Where(reason => answered.Contains(reason.Id) && reason.Status == ReviewReasonStatus.Open)
            .ToListAsync(cancellationToken);
        foreach (var reason in reasons)
        {
            reason.CloseByApproval(approved.Id, caller, at);
        }

        await DueDiligenceActions.SaveAsync(db, record, cancellationToken);
    }

    public const string PoliticallyExposedPersonMatchMessage =
        "A match as a politically exposed person needs the level Enhanced with the circumstance PoliticallyExposedPerson. Return the record so that it is prepared so.";

    private static ValidationException LevelRefused(string message) =>
        new([new ValidationFailure(nameof(ApproveDueDiligenceCommand.Level), message)]);
}

public class DeclineDueDiligenceCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<DeclineDueDiligenceCommand>
{
    public async Task Handle(DeclineDueDiligenceCommand request, CancellationToken cancellationToken)
    {
        var (customer, record) = await DueDiligenceActions.LoadAsync(
            db, currentUser, request.CustomerId, request.RowVersion, cancellationToken);
        var caller = DueDiligenceActions.Caller(currentUser);
        var adviser = await DueDiligenceActions.AdviserAsync(db, customer, cancellationToken);
        var shown = await DueDiligenceIndicators.LoadAsync(db, customer.Id, record, cancellationToken);
        var screening = await ScreeningReader.LoadAsync(db, record, cancellationToken);
        DueDiligenceActions.Act(() => record.Decline(
            caller, timeProvider.GetUtcNow(), request.Note, adviser, shown, ScreeningDecision.Of(screening, held: false)));
        await DueDiligenceActions.SaveAsync(db, record, cancellationToken);
    }
}

/// <summary>Due-diligence-screening R39: what a decision keeps of the screening.</summary>
internal static class ScreeningDecision
{
    public static ApprovalScreening Of(RecordScreening screening, bool held) => new(
        screening.Screened,
        held,
        screening.Matches.Contains(ScreeningHitKind.PoliticallyExposedPerson),
        screening.Matches.Contains(ScreeningHitKind.Sanctions));
}
