using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.DueDiligence;

/// <summary>R20, R21: an answer the platform can store: its reference and its results in their order.</summary>
public sealed record StoredIdentityAnswer(string Reference, IReadOnlyList<IdentityCheckFinding> Results);

/// <summary>
/// Due-diligence-identity-checks R20: the shape of an answer the platform can store, checked before anything is
/// written. An answer with anything outside it is stored in no part, and the failure is <c>InvalidAnswer</c>. A source
/// is trimmed and cut to 200 characters, a detail to 500; nothing else is changed.
/// </summary>
public static class StorableIdentityAnswer
{
    /// <summary>The answer as it is stored, or null when it is not storable. <paramref name="withDocument"/>: the check
    /// sent a document.</summary>
    public static StoredIdentityAnswer? Read(IdentityCheckAnswer answer, bool withDocument)
    {
        if (answer.Reference is not { Length: >= 1 and <= DueDiligenceIdentityCheck.ReferenceMaxLength } reference
            || answer.Results.Count > DueDiligenceIdentityCheck.MaxResults)
        {
            return null;
        }

        var results = new List<IdentityCheckFinding>(answer.Results.Count);
        foreach (var result in answer.Results)
        {
            if (Cut(result.Source, DueDiligenceIdentityCheck.NameMaxLength) is not { } source
                || Outcome(result.Name) is not { } name
                || Outcome(result.DateOfBirth) is not { } dateOfBirth
                || Outcome(result.Document) is not { } document)
            {
                return null;
            }

            results.Add(new IdentityCheckFinding(
                source, name, dateOfBirth, document, Cut(result.Detail, IdentityCheckResult.DetailMaxLength)));
        }

        return DueDiligenceIdentityCheck.IsStorable(results, withDocument) ? new StoredIdentityAnswer(reference, results) : null;
    }

    private static IdentityCheckOutcome? Outcome(string? outcome) =>
        Enum.GetValues<IdentityCheckOutcome>().Where(value => value.ToString() == outcome)
            .Select(value => (IdentityCheckOutcome?)value)
            .SingleOrDefault();

    /// <summary>Trimmed and cut to <paramref name="maxLength"/>; null when nothing is left.</summary>
    private static string? Cut(string? text, int maxLength)
    {
        var trimmed = text?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed.Length > maxLength ? trimmed[..maxLength] : trimmed;
    }
}
