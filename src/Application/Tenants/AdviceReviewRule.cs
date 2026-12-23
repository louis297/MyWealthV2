using System.Text.Json;
using MyWealthV2.Domain.AdviceReviews;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;

namespace MyWealthV2.Application.Tenants;

/// <summary>Advice-review R34, R42; tenants R37: <c>adviceReview</c> on the tenant item.</summary>
public sealed record TenantAdviceReviewDto(int? ReviewMonths, int? RiskProfileMonths, IReadOnlyList<string> Kinds);

/// <summary>
/// Advice-review R34: <c>adviceReview</c> on <c>POST /tenants</c> and <c>PUT /tenants/{id}</c>, read as a JSON value so that
/// every wrong shape is refused at <c>errors.AdviceReview</c>: an object with exactly <c>reviewMonths</c> and
/// <c>riskProfileMonths</c>, each null or a whole number within its limits, and <c>kinds</c>, a list of the names a firm may
/// give. The members are read without regard to case, as every field of those writes; the names of the kinds are not.
/// </summary>
public static class AdviceReviewRule
{
    private static readonly string[] Members = ["reviewMonths", "riskProfileMonths", "kinds"];

    /// <summary>True when <paramref name="adviceReview"/> is left out, null, or of the shape of R34.</summary>
    public static bool IsShape(JsonElement? adviceReview) =>
        adviceReview is not { } value || value.ValueKind == JsonValueKind.Null || Read(value) is not null;

    /// <summary>The settings <paramref name="adviceReview"/> gives, or null when it is left out or null. Call it after
    /// <see cref="IsShape"/>.</summary>
    public static AdviceReviewSettings? Parse(JsonElement? adviceReview) =>
        adviceReview is { ValueKind: not JsonValueKind.Null } value ? Read(value) : null;

    public static TenantAdviceReviewDto ToDto(AdviceReviewSettings settings) =>
        new(settings.ReviewMonths, settings.RiskProfileMonths, settings.Kinds.Select(kind => kind.ToString()).ToList());

    private static AdviceReviewSettings? Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var properties = value.EnumerateObject().ToList();
        if (properties.Count != Members.Length
            || Members.Any(name => properties.Count(property =>
                string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) != 1))
        {
            return null;
        }

        var names = Member("kinds");
        if (!TryMonths(Member("reviewMonths"), out var reviewMonths)
            || !TryMonths(Member("riskProfileMonths"), out var riskProfileMonths)
            || names.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var kinds = new List<AdviceReviewReasonKind>();
        foreach (var name in names.EnumerateArray())
        {
            var kind = AdviceReviewSettings.NamedKinds
                .Where(candidate => name.ValueKind == JsonValueKind.String && name.GetString() == candidate.ToString())
                .Select(candidate => (AdviceReviewReasonKind?)candidate)
                .SingleOrDefault();
            if (kind is not { } named)
            {
                return null;
            }

            kinds.Add(named);
        }

        try
        {
            return AdviceReviewSettings.Create(reviewMonths, riskProfileMonths, kinds);
        }
        catch (DomainException)
        {
            return null;
        }

        JsonElement Member(string name) =>
            properties.Single(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
    }

    private static bool TryMonths(JsonElement value, out int? months)
    {
        months = null;
        if (value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number))
        {
            return false;
        }

        months = number;
        return true;
    }
}
