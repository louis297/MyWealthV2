using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MyWealthV2.Domain.AdviceReviews;

/// <summary>A target line of a portfolio: the Instrument by its PublicId, and its weight.</summary>
public readonly record struct ComparedLine(Guid InstrumentId, decimal Weight);

/// <summary>
/// Advice-review R16, R17: a portfolio as an advice record keeps it beside the portfolio of today. Each is a comparison of two
/// sets: it does not say that a portfolio suits or does not suit anyone (R54).
/// </summary>
public static class PortfolioComparison
{
    /// <summary>R16: whether the names of the suited profiles are other names, without regard to case and order.</summary>
    public static bool NamesDiffer(IEnumerable<string> kept, IEnumerable<string> today) =>
        !kept.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(today);

    /// <summary>R17: whether the target lines hold other Instruments or another weight for one of them, whatever their order.</summary>
    public static bool LinesDiffer(IEnumerable<ComparedLine> kept, IEnumerable<ComparedLine> today) =>
        !kept.ToHashSet().SetEquals(today);

    /// <summary>R16: the part of a fact key for a set of names: the same for the same set, whatever its order and case. It is a
    /// hash, so that a long list fits the key.</summary>
    public static string KeyOf(IEnumerable<string> names) =>
        Hash(names.Select(name => name.ToUpperInvariant()));

    /// <summary>R17: the part of a fact key for a set of lines: the same for the same set, whatever its order and however a
    /// weight is written.</summary>
    public static string KeyOf(IEnumerable<ComparedLine> lines) =>
        Hash(lines.Select(line => $"{line.InstrumentId:N}={line.Weight.ToString("0.############################", CultureInfo.InvariantCulture)}"));

    private static string Hash(IEnumerable<string> parts) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Join('\n', parts.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)))));
}
