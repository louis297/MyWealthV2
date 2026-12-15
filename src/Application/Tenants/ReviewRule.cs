using System.Text.Json;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Tenants;

/// <summary>Due-diligence-review R30, R42; tenants R27: <c>review</c> on the tenant item.</summary>
public sealed record TenantReviewDto(IReadOnlyList<string> Changes, int? EnhancedReviewMonths);

/// <summary>
/// Due-diligence-review R30: <c>review</c> on <c>POST /tenants</c> and <c>PUT /tenants/{id}</c>, read as a JSON value so
/// that every wrong shape is refused at <c>errors.Review</c>: an object with exactly <c>changes</c> (a list of
/// <c>TaxResidencyChanged</c> and <c>BankAccountName</c> without a repeat) and <c>enhancedReviewMonths</c> (null or 1 to
/// 120). The members are read without regard to case, as every field of those writes; the names of the changes are not.
/// </summary>
public static class ReviewRule
{
    private static readonly string[] Members = ["changes", "enhancedReviewMonths"];

    /// <summary>True when <paramref name="review"/> is left out, null, or of the shape of R30.</summary>
    public static bool IsShape(JsonElement? review) =>
        review is not { } value || value.ValueKind == JsonValueKind.Null || Read(value) is not null;

    /// <summary>The settings <paramref name="review"/> gives, or null when it is left out or null. Call it after
    /// <see cref="IsShape"/>.</summary>
    public static ReviewSettings? Parse(JsonElement? review) =>
        review is { ValueKind: not JsonValueKind.Null } value && Read(value) is { } settings ? settings : null;

    public static TenantReviewDto ToDto(ReviewSettings settings) =>
        new(settings.Changes.Select(change => change.ToString()).ToList(), settings.EnhancedReviewMonths);

    private static ReviewSettings? Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = value.EnumerateObject().ToList();
        if (properties.Count != Members.Length
            || Members.Any(member => properties.Count(property =>
                string.Equals(property.Name, member, StringComparison.OrdinalIgnoreCase)) != 1))
        {
            return null;
        }

        var changes = Member(properties, "changes");
        var months = Member(properties, "enhancedReviewMonths");
        if (changes.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var kinds = new List<ReviewReasonKind>();
        foreach (var change in changes.EnumerateArray())
        {
            var kind = ReviewSettings.ChangeKinds.FirstOrDefault(
                candidate => change.ValueKind == JsonValueKind.String && change.GetString() == candidate.ToString(),
                (ReviewReasonKind)(-1));
            if (kind == (ReviewReasonKind)(-1) || kinds.Contains(kind))
            {
                return null;
            }

            kinds.Add(kind);
        }

        int? enhancedMonths = null;
        if (months.ValueKind != JsonValueKind.Null)
        {
            if (months.ValueKind != JsonValueKind.Number || !months.TryGetInt32(out var parsed) || !ReviewSettings.IsMonths(parsed))
            {
                return null;
            }

            enhancedMonths = parsed;
        }

        return ReviewSettings.Create(kinds, enhancedMonths);
    }

    private static JsonElement Member(IEnumerable<JsonProperty> properties, string name) =>
        properties.Single(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
}
