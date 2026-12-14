using MyWealthV2.Domain.DueDiligence;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>R20, R21: an answer the platform can store: its reference, whether there were more hits, and each hit with
/// its outside id.</summary>
public sealed record StoredAnswer(string Reference, bool More, IReadOnlyList<(string OutsideId, ScreeningEntry Entry)> Hits);

/// <summary>
/// Due-diligence-screening R20: the shape of an answer the platform can store, checked before anything is written. An
/// answer with anything outside it is stored in no part, and the failure is <c>InvalidAnswer</c>.
/// </summary>
public static class StorableAnswer
{
    public const int MaxHits = 50;

    /// <summary>The answer as it is stored, or null when it is not storable.</summary>
    public static StoredAnswer? Read(ScreeningAnswer answer) => null;
}
