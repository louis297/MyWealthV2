namespace MyWealthV2.Domain.Tax;

/// <summary>An IRD number (docs/features/fund-tax-statements.md R4, R5, R8): nine digits, with a leading zero for a number of
/// eight.</summary>
public sealed record IrdNumber
{
    private IrdNumber(string digits) => Digits = digits;

    /// <summary>The nine digits.</summary>
    public string Digits { get; }

    /// <summary>R5: the number typed as <paramref name="text"/>, or <c>null</c> when it is none.</summary>
    public static IrdNumber? TryParse(string? text) => default;

    /// <summary>R8: whether <paramref name="digits"/>, eight or nine of them, pass the check of Inland Revenue.</summary>
    public static bool IsValid(string? digits) => default;

    /// <summary>R6: the number as every read gives it.</summary>
    public string Masked() => string.Empty;
}
