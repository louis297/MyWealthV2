namespace MyWealthV2.Domain.ManagedFunds;

/// <summary>The texts that a person writes of a limit breach, trimmed (docs/features/fund-limits.md R17, R18).</summary>
public static class FundLimitText
{
    public static bool Is(string? text, int maxLength) => text?.Trim().Length is { } length && length >= 1 && length <= maxLength;

    /// <summary><c>null</c>, or a text.</summary>
    public static bool IsOptional(string? text, int maxLength) => text is null || Is(text, maxLength);

    public static string Message(string field, int maxLength) => $"{field} must be 1 to {maxLength} characters.";
}
