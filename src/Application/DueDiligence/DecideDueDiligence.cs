using System.Text.Json.Serialization;
using FluentValidation.Results;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using ValidationException = MyWealthV2.Application.Common.Exceptions.ValidationException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-decision R15, R17 to R20: <c>POST /users/customers/{customerId}/due-diligence/approve</c>. A class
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
        // R18: Standard is the only level a write accepts; Enhanced and Simplified are reserved.
        RuleFor(command => command.Level)
            .Must(level => level == nameof(DueDiligenceLevel.Standard))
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
        var (customer, record) = await DueDiligenceActions.LoadAsync(
            db, currentUser, request.CustomerId, request.RowVersion, cancellationToken);

        // R19, R25: only approve reads the Tenant's list; the rating is kept as the list has it.
        var tenant = await db.Tenants.AsNoTracking().Include(row => row.RiskRatingRows)
            .SingleAsync(row => row.Id == customer.TenantId, cancellationToken);
        var rating = tenant.RiskRatingNamed(request.RiskRating)
                     ?? throw new ValidationException(
                         [new ValidationFailure(nameof(request.RiskRating), ApproveDueDiligenceCommandValidator.RiskRatingMessage)]);

        var caller = DueDiligenceActions.Caller(currentUser);
        var adviser = await DueDiligenceActions.AdviserAsync(db, customer, cancellationToken);
        DueDiligenceActions.Act(() => record.Approve(
            caller,
            timeProvider.GetUtcNow(),
            DueDiligenceLevel.Standard,
            rating,
            request.RiskRatingReason,
            request.Note,
            adviser));
        await DueDiligenceActions.SaveAsync(db, record, cancellationToken);
    }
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
        DueDiligenceActions.Act(() => record.Decline(caller, timeProvider.GetUtcNow(), request.Note, adviser));
        await DueDiligenceActions.SaveAsync(db, record, cancellationToken);
    }
}
