using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Instruments;

namespace MyWealthV2.Domain.DueDiligence;

/// <summary>
/// Due-diligence-screening R15, R20, R24: what an entry of a list says, as an answer or an own search gave it. A name and
/// a list name of 1 to 200 characters; a detail of at most 1,000; a date of birth, a country of <c>Countries</c> and a
/// score of 0 to 100, each optional. An own search gives no score.
/// </summary>
public sealed record ScreeningEntry(
    ScreeningHitKind Kind,
    string Name,
    DateOnly? DateOfBirth,
    string? Country,
    string ListName,
    string? Detail,
    int? Score)
{
    public const int NameMaxLength = 200;
    public const int ListNameMaxLength = 200;
    public const int DetailMaxLength = 1000;

    public const string Message =
        "An entry has a kind of PoliticallyExposedPerson or Sanctions, a name and a list name of 1 to 200 characters, a detail of at most 1,000, a country code or none, and a score from 0 to 100 or none.";

    /// <summary>True when the values may be stored as they are.</summary>
    public bool IsValid =>
        Enum.IsDefined(Kind)
        && Name.Length is >= 1 and <= NameMaxLength && Name == Name.Trim()
        && ListName.Length is >= 1 and <= ListNameMaxLength && ListName == ListName.Trim()
        && Detail is null or { Length: >= 1 and <= DetailMaxLength }
        && (Country is null || Countries.IsKnown(Country))
        && Score is null or (>= 0 and <= 100);

    /// <summary>The same content: everything but the score (R31).</summary>
    public bool SameContentAs(ScreeningEntry other) =>
        Kind == other.Kind
        && Name == other.Name
        && DateOfBirth == other.DateOfBirth
        && Country == other.Country
        && ListName == other.ListName
        && Detail == other.Detail;
}
