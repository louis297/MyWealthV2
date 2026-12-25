using MyWealthV2.Domain.Entities;

namespace MyWealthV2.Application.ManagedFunds;

/// <summary>The bounds of the texts of a fund (docs/features/managed-funds.md R4), shared by open and change.</summary>
internal static class ManagedFundValidation
{
    public static void FundName<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(value => value?.Trim().Length is >= 1 and <= ManagedFund.NameMaxLength)
            .WithMessage($"Name must be 1 to {ManagedFund.NameMaxLength} characters.");

    /// <summary>An empty text is stored as null, so only a text that is too long is refused.</summary>
    public static void OptionalFundText<T>(this IRuleBuilder<T, string?> rule, string label, int maxLength) =>
        rule.Must(value => (value?.Trim().Length ?? 0) <= maxLength)
            .WithMessage($"{label} must be 1 to {maxLength} characters.");
}
