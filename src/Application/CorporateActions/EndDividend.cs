using System.Text.Json.Serialization;
using MyWealthV2.Application.Common.Exceptions;
using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.CorporateActions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Application.CorporateActions;

/// <summary>Dividends R67: a TenantAdmin proposes to end a dividend that will not be paid as it is recorded.</summary>
[Authorize(Policy = Policies.CorporateActionsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ProposeDividendEndCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }

    public string? Reason { get; init; }
}

/// <summary>Dividends R67: a TenantAdmin takes an open proposal back.</summary>
[Authorize(Policy = Policies.CorporateActionsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class WithdrawDividendEndCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

/// <summary>Dividends R68: a second TenantAdmin ends the dividend.</summary>
[Authorize(Policy = Policies.CorporateActionsManage)]
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class ApproveDividendEndCommand : IRequest
{
    [JsonIgnore]
    public Guid Id { get; set; }

    public string? RowVersion { get; init; }
}

public class ProposeDividendEndCommandValidator : AbstractValidator<ProposeDividendEndCommand>
{
    public ProposeDividendEndCommandValidator()
    {
        RuleFor(command => command.RowVersion).NotEmpty();
        RuleFor(command => command.Reason)
            .Must(reason => reason?.Trim().Length is >= 1 and <= CorporateAction.NoteMaxLength)
            .WithMessage("Reason must be 1 to 200 characters.");
    }
}

public class WithdrawDividendEndCommandValidator : AbstractValidator<WithdrawDividendEndCommand>
{
    public WithdrawDividendEndCommandValidator() => RuleFor(command => command.RowVersion).NotEmpty();
}

public class ApproveDividendEndCommandValidator : AbstractValidator<ApproveDividendEndCommand>
{
    public ApproveDividendEndCommandValidator() => RuleFor(command => command.RowVersion).NotEmpty();
}

public class ProposeDividendEndCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ProposeDividendEndCommand>
{
    public Task Handle(ProposeDividendEndCommand request, CancellationToken cancellationToken) =>
        DividendEnd.MoveAsync(
            db, currentUser, request.Id, request.RowVersion,
            (action, entitlements, actor) => action.ProposeEnd(entitlements, actor, request.Reason!, time.GetUtcNow()), cancellationToken);
}

public class WithdrawDividendEndCommandHandler(IApplicationDbContext db, ICurrentUser currentUser)
    : IRequestHandler<WithdrawDividendEndCommand>
{
    public Task Handle(WithdrawDividendEndCommand request, CancellationToken cancellationToken) =>
        DividendEnd.MoveAsync(db, currentUser, request.Id, request.RowVersion, (action, _, _) => action.WithdrawEnd(), cancellationToken);
}

public class ApproveDividendEndCommandHandler(IApplicationDbContext db, ICurrentUser currentUser, TimeProvider time)
    : IRequestHandler<ApproveDividendEndCommand>
{
    public Task Handle(ApproveDividendEndCommand request, CancellationToken cancellationToken) =>
        DividendEnd.MoveAsync(
            db, currentUser, request.Id, request.RowVersion,
            (action, entitlements, actor) => action.End(entitlements, actor, time.GetUtcNow()), cancellationToken);
}

/// <summary>Dividends R67 to R69: one move of the end of a dividend, in one save with its entitlements.</summary>
internal static class DividendEnd
{
    /// <summary>The person acts on the dividend as they read it, so a stale <c>rowVersion</c> is 409 before any refusal. A receipt or a
    /// posting that is stored at the same time changes the dividend or the entitlement, and is 409 as well.</summary>
    public static async Task MoveAsync(
        IApplicationDbContext db,
        ICurrentUser currentUser,
        Guid id,
        string? rowVersion,
        Action<CorporateAction, IReadOnlyCollection<DividendPool>, int> move,
        CancellationToken cancellationToken)
    {
        var action = await CorporateActionReader.FindAsync(db, currentUser, id, cancellationToken);
        if (!string.Equals(Convert.ToBase64String(action.RowVersion ?? []), rowVersion, StringComparison.Ordinal))
        {
            throw new ConcurrencyException();
        }

        var actor = currentUser.Person?.Id ?? throw new ForbiddenAccessException();
        var entitlements = await PoolEntitlements.OfEveryPoolAsync(db, action, cancellationToken);
        try
        {
            move(action, entitlements, actor);
        }
        catch (CorporateActionStatusException exception)
        {
            throw CorporateActionReader.Error(nameof(CorporateAction.Status), exception.Message);
        }

        await CorporateActionReader.SaveAsync(db, cancellationToken);
    }
}
