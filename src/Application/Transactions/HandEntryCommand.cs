using MyWealthV2.Application.Common.Interfaces;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Transactions;

/// <summary>
/// The members every body of a create route of transaction-create-routes R2 has (R3), and what the endpoint sets: the
/// type from the route, the idempotency key from the header, the method and the path.
/// </summary>
public interface IHandEntryCommand
{
    Guid? TenantId { get; }

    Guid AccountId { get; }

    DateTimeOffset? BookedAt { get; }

    string? Memo { get; }

    string? Reference { get; }

    TransactionType Type { get; set; }

    string? IdempotencyKey { get; set; }

    string? RequestMethod { get; set; }

    string? RequestPath { get; set; }
}

/// <summary>Transaction-create-routes R2, R3, R4 step 3: the routes, and the request-shape rules every body shares.</summary>
public static class HandEntryRules
{
    public const string AmountAboveZeroMessage = "Amount must be greater than 0.";

    /// <summary>R2: the route of a type, the kebab-case of its name under <c>/transactions</c>.</summary>
    public static string PathOf(TransactionType type) => "/transactions/" + string.Concat(
        type.ToString().Select((letter, index) =>
            char.IsUpper(letter) && index > 0 ? "-" + char.ToLowerInvariant(letter) : char.ToLowerInvariant(letter).ToString()));

    internal static HandEntryRequest RequestOf(IHandEntryCommand command) => new(
        command.TenantId,
        command.AccountId,
        command.Type,
        command.BookedAt,
        command.IdempotencyKey,
        command.RequestMethod ?? "POST",
        command.RequestPath ?? PathOf(command.Type),
        nameof(IHandEntryCommand.AccountId));

    public static void AddCommon<T>(AbstractValidator<T> validator, ICurrentUser currentUser, TimeProvider time)
        where T : IHandEntryCommand
    {
        validator.RuleFor(command => command.AccountId).NotEmpty();
        validator.RuleFor(command => command.BookedAt).NotInTheFuture(time);
        validator.RuleFor(command => command.Memo)
            .Must(memo => memo is null || memo.Trim().Length is >= 1 and <= 200)
            .WithMessage("Memo must be 1 to 200 characters.");
        validator.RuleFor(command => command.Reference)
            .Must(reference => string.IsNullOrWhiteSpace(reference) || reference.Trim().Length <= 100)
            .WithMessage("Reference must be at most 100 characters.");
        validator.RuleFor(command => command.IdempotencyKey)
            .Must(key => Guid.TryParse(key, out _))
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
