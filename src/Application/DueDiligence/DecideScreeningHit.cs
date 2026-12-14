using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Application.Users;
using ForbiddenAccessException = MyWealthV2.Application.Common.Exceptions.ForbiddenAccessException;
using NotFoundException = MyWealthV2.Application.Common.Exceptions.NotFoundException;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>
/// Due-diligence-screening R26 to R30: an action on a hit, <c>POST …/due-diligence/hits/{hitId}/{action}</c>. A class
/// whose <see cref="ToString"/> names the Customer and the hit only, never the note (R57).
/// </summary>
public abstract class ScreeningHitActionCommand : IRequest
{
    [JsonIgnore]
    public Guid CustomerId { get; set; }

    [JsonIgnore]
    public Guid HitId { get; set; }

    public string? Note { get; init; }

    /// <summary>R30: the row version of the hit that a read returned.</summary>
    public string? RowVersion { get; init; }

    public override string ToString() => $"{GetType().Name} {{ CustomerId = {CustomerId}, HitId = {HitId} }}";
}

/// <summary>R26: <c>…/match</c>.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class MatchScreeningHitCommand : ScreeningHitActionCommand;

/// <summary>R27: <c>…/dismiss</c>.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class DismissScreeningHitCommand : ScreeningHitActionCommand;

/// <summary>R28: <c>…/confirm</c>.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ConfirmScreeningHitCommand : ScreeningHitActionCommand;

/// <summary>R29: <c>…/reopen</c>.</summary>
[Authorize(Policy = Policies.DueDiligenceScreen)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class ReopenScreeningHitCommand : ScreeningHitActionCommand;

public class MatchScreeningHitCommandValidator : AbstractValidator<MatchScreeningHitCommand>
{
    public MatchScreeningHitCommandValidator() => ScreeningHitActions.RequireNote(this);
}

public class DismissScreeningHitCommandValidator : AbstractValidator<DismissScreeningHitCommand>
{
    public DismissScreeningHitCommandValidator() => ScreeningHitActions.RequireNote(this);
}

public class ConfirmScreeningHitCommandValidator : AbstractValidator<ConfirmScreeningHitCommand>
{
    public ConfirmScreeningHitCommandValidator()
    {
        RuleFor(command => command.Note)
            .Must(DueDiligenceActions.IsNote)
            .When(command => command.Note is not null)
            .WithMessage(DueDiligenceRecord.OptionalNoteMessage);
        RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }
}

public class ReopenScreeningHitCommandValidator : AbstractValidator<ReopenScreeningHitCommand>
{
    public ReopenScreeningHitCommandValidator() => ScreeningHitActions.RequireNote(this);
}

/// <summary>R30: what the four actions share: the hit in the caller's scope, its row version, the action and the
/// save.</summary>
internal static class ScreeningHitActions
{
    public static void RequireNote<T>(AbstractValidator<T> validator)
        where T : ScreeningHitActionCommand
    {
        validator.RuleFor(command => command.Note).Must(DueDiligenceActions.IsNote).WithMessage(DueDiligenceRecord.NoteMessage);
        validator.RuleFor(command => command.RowVersion).NotEmpty().WithMessage(DueDiligenceActions.RowVersionMessage);
    }

    /// <summary>R1: the hit <see cref="ScreeningHitActionCommand.HitId"/> of a party of the Customer's record, tracked,
    /// with its results and actions; else 404. R30: a stale row version is 409.</summary>
    public static async Task<(User Customer, ScreeningHit Hit)> LoadAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        ScreeningHitActionCommand request,
        CancellationToken cancellationToken)
    {
        var customer = await DueDiligenceReader.CustomerAsync(db, currentUser, request.CustomerId, cancellationToken);
        var records = db.DueDiligenceRecords.Where(record => record.CustomerId == customer.Id).Select(record => record.Id);
        var hit = await db.ScreeningHits
                      .Include(row => row.Results)
                      .Include(row => row.Actions)
                      .SingleOrDefaultAsync(row => row.PublicId == request.HitId && records.Contains(row.RecordId), cancellationToken)
                  ?? throw new NotFoundException("Screening hit", request.HitId);
        if (!string.Equals(Convert.ToBase64String(hit.RowVersion ?? []), request.RowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        return (customer, hit);
    }

    /// <summary>R30: the hit is saved; no action changes the row version of the record.</summary>
    public static async Task SaveAsync(IApplicationDbContext db, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConcurrencyException();
        }
    }

    /// <summary>The four actions without a rule of their own.</summary>
    public static async Task ActAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        TimeProvider time,
        ScreeningHitActionCommand request,
        Action<ScreeningHit, DueDiligenceActor, DateTimeOffset> action,
        CancellationToken cancellationToken)
    {
        var (_, hit) = await LoadAsync(db, currentUser, request, cancellationToken);
        var caller = DueDiligenceActions.Caller(currentUser);
        DueDiligenceActions.Act(() => action(hit, caller, time.GetUtcNow()));
        await SaveAsync(db, cancellationToken);
    }
}

public class MatchScreeningHitCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<MatchScreeningHitCommand>
{
    /// <summary>R36: the reason of the restriction a match on a sanctions list sets.</summary>
    public const string RestrictionReason = "A screening hit on a sanctions list was marked as a match.";

    public async Task Handle(MatchScreeningHitCommand request, CancellationToken cancellationToken)
    {
        var (customer, hit) = await ScreeningHitActions.LoadAsync(db, currentUser, request, cancellationToken);

        // R1: after the hit was found in the caller's scope, from the caller and the kind of the hit.
        if (SanctionsMatchPermission.Refuses(hit.Kind, policy => currentUser.Role is { } role && RolePermissions.Has(role, policy)))
        {
            throw new ForbiddenAccessException();
        }

        var caller = DueDiligenceActions.Caller(currentUser);
        var at = time.GetUtcNow();
        DueDiligenceActions.Act(() => hit.Match(caller, at, request.Note));
        if (hit.Kind != ScreeningHitKind.Sanctions || await CustomerRestrictions.IsRestrictedAsync(db, customer.Id, cancellationToken))
        {
            await ScreeningHitActions.SaveAsync(db, cancellationToken);
            return;
        }

        // R36: in the same transaction, a restriction set by the person who marked the match; the hit keeps it.
        var restriction = CustomerRestriction.Set(customer.TenantId!.Value, customer.Id, RestrictionReason, caller.UserId, caller.Name, at);
        await db.ExecuteInTransactionAsync(async token =>
        {
            db.CustomerRestrictions.Add(restriction);
            await ScreeningHitActions.SaveAsync(db, token);
            hit.RecordRestriction(restriction.Id);
            await ScreeningHitActions.SaveAsync(db, token);
        }, cancellationToken);
    }
}

public class DismissScreeningHitCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<DismissScreeningHitCommand>
{
    public Task Handle(DismissScreeningHitCommand request, CancellationToken cancellationToken) =>
        ScreeningHitActions.ActAsync(db, currentUser, time, request, (hit, by, at) => hit.Dismiss(by, at, request.Note), cancellationToken);
}

public class ConfirmScreeningHitCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ConfirmScreeningHitCommand>
{
    public Task Handle(ConfirmScreeningHitCommand request, CancellationToken cancellationToken) =>
        ScreeningHitActions.ActAsync(db, currentUser, time, request, (hit, by, at) => hit.Confirm(by, at, request.Note), cancellationToken);
}

public class ReopenScreeningHitCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ReopenScreeningHitCommand>
{
    public Task Handle(ReopenScreeningHitCommand request, CancellationToken cancellationToken) =>
        ScreeningHitActions.ActAsync(db, currentUser, time, request, (hit, by, at) => hit.Reopen(by, at, request.Note), cancellationToken);
}
