using System.Globalization;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>R20, R21: an answer the platform can store: its reference, whether there were more hits, and each hit with
/// its outside id.</summary>
public sealed record StoredAnswer(string Reference, bool More, IReadOnlyList<(string OutsideId, ScreeningEntry Entry)> Hits);

/// <summary>
/// Due-diligence-screening R20: the shape of an answer the platform can store, checked before anything is written. An
/// answer with anything outside it is stored in no part, and the failure is <c>InvalidAnswer</c>. Names and list names
/// are trimmed and cut to 200 characters, a detail to 1,000; nothing else is changed.
/// </summary>
public static class StorableAnswer
{
    public const int MaxHits = 50;

    /// <summary>The answer as it is stored, or null when it is not storable.</summary>
    public static StoredAnswer? Read(ScreeningAnswer answer)
    {
        if (answer.Reference is not { Length: >= 1 and <= DueDiligenceScreening.ReferenceMaxLength } reference
            || answer.Hits.Count > MaxHits
            || answer.Hits.Select(hit => hit.Id).Distinct(StringComparer.Ordinal).Count() != answer.Hits.Count)
        {
            return null;
        }

        var hits = new List<(string OutsideId, ScreeningEntry Entry)>(answer.Hits.Count);
        foreach (var hit in answer.Hits)
        {
            if (hit.Id is not { Length: >= 1 and <= ScreeningHit.OutsideIdMaxLength } id
                || Kind(hit.Kind) is not { } kind
                || Cut(hit.Name, ScreeningEntry.NameMaxLength) is not { } name
                || Cut(hit.ListName, ScreeningEntry.ListNameMaxLength) is not { } listName
                || (hit.Country is not null && !Domain.Instruments.Countries.IsKnown(hit.Country))
                || hit.Score is < 0 or > 100)
            {
                return null;
            }

            DateOnly? dateOfBirth = null;
            if (hit.DateOfBirth is not null)
            {
                if (!DateOnly.TryParseExact(hit.DateOfBirth, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
                {
                    return null;
                }

                dateOfBirth = day;
            }

            hits.Add((id, new ScreeningEntry(
                kind, name, dateOfBirth, hit.Country, listName, Cut(hit.Detail, ScreeningEntry.DetailMaxLength), hit.Score)));
        }

        return new StoredAnswer(reference, answer.More, hits);
    }

    private static ScreeningHitKind? Kind(string? kind) =>
        Enum.GetValues<ScreeningHitKind>().Where(value => value.ToString() == kind).Select(value => (ScreeningHitKind?)value)
            .SingleOrDefault();

    /// <summary>Trimmed and cut to <paramref name="maxLength"/>; null when nothing is left.</summary>
    private static string? Cut(string? text, int maxLength)
    {
        var trimmed = text?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }
}
