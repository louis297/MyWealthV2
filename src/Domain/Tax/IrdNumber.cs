using System.Globalization;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Domain.Tax;

/// <summary>An IRD number (docs/features/fund-tax-statements.md R4, R5, R8): nine digits that pass the check of Inland Revenue,
/// with a leading zero for a number of eight.</summary>
public sealed record IrdNumber
{
    /// <summary>R4: the digits of a stored number.</summary>
    public const int Length = 9;

    private const int Lowest = 10_000_000;
    private const int Highest = 200_000_000;

    private static readonly int[] Weights = [3, 2, 7, 6, 5, 4, 3, 2];
    private static readonly int[] SecondWeights = [7, 4, 3, 2, 5, 2, 7, 6];

    private IrdNumber(string digits) => Digits = digits;

    /// <summary>The nine digits.</summary>
    public string Digits { get; }

    /// <summary>R5: the number typed as <paramref name="text"/>, or <c>null</c> when it is none. Spaces and hyphens are taken
    /// out.</summary>
    public static IrdNumber? TryParse(string? text)
    {
        var digits = text?.Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal);
        return IsValid(digits) ? new IrdNumber(digits!.PadLeft(Length, '0')) : null;
    }

    /// <summary>R8: whether <paramref name="digits"/> are eight or nine digits that pass the check Inland Revenue publishes: the
    /// range, then the last digit, worked out from the eight before it with one set of weights and, when that gives 10, with a
    /// second.</summary>
    public static bool IsValid(string? digits)
    {
        if (digits is not { Length: Length or Length - 1 } || !digits.All(char.IsAsciiDigit)
            || int.Parse(digits, CultureInfo.InvariantCulture) is < Lowest or > Highest)
        {
            return false;
        }

        var padded = digits.PadLeft(Length, '0');
        var check = CheckDigit(padded, Weights);
        if (check == 10)
        {
            check = CheckDigit(padded, SecondWeights);
        }

        return check == padded[^1] - '0';
    }

    /// <summary>R6: the last four digits behind four stars, as every read gives the number of a Customer.</summary>
    public string Masked() => AccountNumberMask.Mask(Digits)!;

    /// <summary>The nine digits.</summary>
    public override string ToString() => Digits;

    private static int CheckDigit(string padded, int[] weights)
    {
        var remainder = weights.Select((weight, index) => weight * (padded[index] - '0')).Sum() % 11;
        return remainder == 0 ? 0 : 11 - remainder;
    }
}
