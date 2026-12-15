using System.Text.Json;
using System.Text.Json.Serialization;
using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Tenants;

/// <summary>Due-diligence-decision R23, R24: one entry of <c>riskRatings</c> on <c>POST /tenants</c> and
/// <c>PUT /tenants/{id}</c>.</summary>
public sealed class RiskRatingInput
{
    public string? Name { get; init; }

    public string? Band { get; init; }

    /// <summary>Due-diligence-enhanced R33: <c>true</c> or <c>false</c>, or left out for the value of the band. Read as
    /// a JSON value so that a value of another kind is refused at <c>errors.RiskRatings</c>.</summary>
    public JsonElement? RequiresEnhanced { get; init; }

    private readonly JsonElement? _reviewMonths;

    /// <summary>Due-diligence-review R31: <c>null</c> or 1 to 120, or left out for the value of the band. Read as a JSON
    /// value so that a value of another kind is refused at <c>errors.RiskRatings</c>.</summary>
    public JsonElement? ReviewMonths
    {
        get => _reviewMonths;
        init
        {
            _reviewMonths = value;
            ReviewMonthsGiven = true;
        }
    }

    /// <summary>Whether <c>reviewMonths</c> was in the body, also as <c>null</c>: a JSON null and a member left out
    /// both read as a null <see cref="ReviewMonths"/>.</summary>
    [JsonIgnore]
    public bool ReviewMonthsGiven { get; private init; }
}

/// <summary>Due-diligence-decision R44; due-diligence-enhanced R39: a risk rating on the tenant item.</summary>
public sealed record RiskRatingDto(string Name, string Band, bool RequiresEnhanced, int? ReviewMonths);

/// <summary>
/// Due-diligence-decision R23, R24: the shape of <c>riskRatings</c>: 1 to 10 ratings, each with a name of 1 to 50
/// characters once trimmed, used once without regard to case, and a band of Low, Medium or High.
/// </summary>
public static class RiskRatingsRule
{
    private static readonly string[] Bands = Enum.GetNames<RiskBand>();

    public static IRuleBuilderOptions<T, IReadOnlyList<RiskRatingInput>?> MustBeRiskRatings<T>(
        this IRuleBuilder<T, IReadOnlyList<RiskRatingInput>?> rule) =>
        rule.Must(IsValid).WithMessage(RiskRating.ListMessage);

    /// <summary>The ratings of a list that <see cref="MustBeRiskRatings{T}"/> took.</summary>
    public static IReadOnlyList<RiskRating> Parse(IReadOnlyList<RiskRatingInput> ratings) =>
        ratings.Select(rating =>
        {
            var parsed = new RiskRating(rating.Name!, Enum.Parse<RiskBand>(rating.Band!));
            if (rating.RequiresEnhanced is { } flag && flag.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                parsed = parsed with { RequiresEnhanced = flag.GetBoolean() };
            }

            // Due-diligence-review R31: left out gives the band's value; null gives none.
            return rating.ReviewMonthsGiven
                ? parsed with
                {
                    ReviewMonths = rating.ReviewMonths is { ValueKind: JsonValueKind.Number } months ? months.GetInt32() : null
                }
                : parsed;
        }).ToList();

    public static IReadOnlyList<RiskRatingDto> ToDto(IEnumerable<RiskRating> ratings) =>
        ratings.Select(rating =>
            new RiskRatingDto(rating.Name, rating.Band.ToString(), rating.RequiresEnhanced, rating.ReviewMonths)).ToList();

    private static bool IsValid(IReadOnlyList<RiskRatingInput>? ratings) =>
        ratings is not null
        && ratings.All(rating => rating?.Name is not null
                                 && rating.Band is not null
                                 && Bands.Contains(rating.Band, StringComparer.Ordinal)
                                 && IsFlag(rating.RequiresEnhanced)
                                 && IsMonths(rating.ReviewMonths))
        && RiskRating.Clean(Parse(ratings)) is not null;

    /// <summary>Due-diligence-review R31: left out, <c>null</c>, or a whole number; its range is the record's.</summary>
    private static bool IsMonths(JsonElement? months) =>
        months is not { } value || value.ValueKind == JsonValueKind.Null
        || (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _));

    /// <summary>R33: left out, <c>null</c>, <c>true</c> or <c>false</c>.</summary>
    private static bool IsFlag(JsonElement? flag) =>
        flag is not { } value || value.ValueKind is JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null;
}
