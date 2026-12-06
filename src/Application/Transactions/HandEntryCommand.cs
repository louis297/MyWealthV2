using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// What the endpoint of a create route sets on its command (transaction-create-routes R2, R8): the type from the route,
/// the idempotency key from the header, the method and the path. None of it is a member of the body.
/// </summary>
public sealed record HandEntryRoute(TransactionType Type, string? IdempotencyKey, string Method, string Path);

/// <summary>
/// The members every body of a create route has (R3). The route is kept out of the body: a public property, even one
/// the JSON reader ignores, is a member the reader accepts, so a body that sends <c>type</c> would not be refused.
/// </summary>
public abstract class HandEntryCommand : IRequest<IdempotentResult>
{
    private HandEntryRoute? route;

    public Guid? TenantId { get; init; }

    public Guid AccountId { get; init; }

    public DateTimeOffset? BookedAt { get; init; }

    public string? Memo { get; init; }

    public string? Reference { get; init; }

    /// <summary>The type of the command's route, for a command with one route; null when the route must say it.</summary>
    protected virtual TransactionType? FixedType => null;

    public void SetRoute(HandEntryRoute value) => route = value;

    /// <summary>The route the endpoint set, or for a caller with no request (the rich seed) the type's own route
    /// with no key.</summary>
    public HandEntryRoute GetRoute() =>
        route ?? new HandEntryRoute(
            FixedType ?? throw new InvalidOperationException("The route of a hand entry was not set."),
            null,
            "POST",
            HandEntryRules.PathOf(FixedType.Value));
}

/// <summary>Transaction-create-routes R2, R3, R4 step 3: the routes, and the request-shape rules every body shares.</summary>
public static class HandEntryRules
{
    public const string AmountAboveZeroMessage = "Amount must be greater than 0.";

    public const string QuantityAboveZeroMessage = "Quantity must be greater than 0.";

    /// <summary>R2: the route of a type, the kebab-case of its name under <c>/transactions</c>.</summary>
    public static string PathOf(TransactionType type) => "/transactions/" + string.Concat(
        type.ToString().Select((letter, index) =>
            char.IsUpper(letter) && index > 0 ? "-" + char.ToLowerInvariant(letter) : char.ToLowerInvariant(letter).ToString()));

    internal static HandEntryRequest RequestOf(HandEntryCommand command)
    {
        var route = command.GetRoute();
        return new HandEntryRequest(
            command.TenantId,
            command.AccountId,
            route.Type,
            command.BookedAt,
            route.IdempotencyKey,
            route.Method,
            route.Path,
            nameof(HandEntryCommand.AccountId));
    }

    public static void AddCommon<T>(AbstractValidator<T> validator, ICurrentUser currentUser, TimeProvider time)
        where T : HandEntryCommand
    {
        validator.RuleFor(command => command.AccountId).NotEmpty();
        validator.RuleFor(command => command.BookedAt).NotInTheFuture(time);
        validator.RuleFor(command => command.Memo)
            .Must(memo => memo is null || memo.Trim().Length is >= 1 and <= 200)
            .WithMessage("Memo must be 1 to 200 characters.");
        validator.RuleFor(command => command.Reference)
            .Must(reference => string.IsNullOrWhiteSpace(reference) || reference.Trim().Length <= 100)
            .WithMessage("Reference must be at most 100 characters.");
        validator.RuleFor(command => command.GetRoute().IdempotencyKey)
            .Must(key => Guid.TryParse(key, out _))
            .OverridePropertyName("IdempotencyKey")
            .WithMessage("Idempotency-Key is required and must be a UUID.");
        validator.When(_ => currentUser.Role == UserRole.SystemAdmin, () =>
        {
            validator.RuleFor(command => command.TenantId).NotEmpty().WithMessage("TenantId is required.");
        });
        validator.When(_ => currentUser.Role != UserRole.SystemAdmin, () =>
        {
            validator.RuleFor(command => command.TenantId)
                .Must(tenantId => tenantId is null)
                .WithMessage("TenantId cannot be set.");
        });
    }
}
