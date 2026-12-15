using System.Globalization;
using System.Text;

namespace MyWealthV2.Domain.DueDiligence;

/// <summary>Due-diligence-review R12: whether the name of a nominated bank account holds the Customer's family name. A
/// comparison of two texts; it does not say whose account it is.</summary>
public static class AccountNameComparison
{
    /// <summary>True when the family name, reduced, is a part of the account name, reduced. A family name that reduces
    /// to nothing holds nowhere.</summary>
    public static bool Holds(string? accountName, string? familyName)
    {
        var family = Reduce(familyName);
        return family.Length > 0 && Reduce(accountName).Contains(family, StringComparison.Ordinal);
    }

    /// <summary>Due-diligence-entities R35: true when one of <paramref name="names"/> holds.</summary>
    public static bool HoldsAny(string? accountName, IEnumerable<string?> names) =>
        names.Any(name => Holds(accountName, name));

    /// <summary>The letters and digits of <paramref name="text"/>, lower case, with diacritics removed.</summary>
    public static string Reduce(string? text)
    {
        if (text is null)
        {
            return string.Empty;
        }

        var reduced = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark && char.IsLetterOrDigit(character))
            {
                reduced.Append(char.ToLowerInvariant(character));
            }
        }

        return reduced.ToString();
    }
}
