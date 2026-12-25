using FluentValidation.Results;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>The four fields of a row of pricing settings as a body has them (docs/features/fund-units.md R9). The decimals
/// are read as numbers, so that a fraction is refused at its field.</summary>
public interface IUnitPricingTermsInput
{
    IReadOnlyList<string>? PricingWeekdays { get; }

    decimal? PriceDecimals { get; }

    decimal? UnitDecimals { get; }

    decimal? PriceMoveLimitPercent { get; }
}

/// <summary>Fund-units R9: the shape of the four fields, and the terms they give.</summary>
internal static class UnitPricingTermsInput
{
    /// <summary>What is wrong with the fields that are there; a missing one is refused when
    /// <paramref name="wholeRow"/> is asked for.</summary>
    public static List<ValidationFailure> Failures(IUnitPricingTermsInput input, bool wholeRow)
    {
        var failures = new List<ValidationFailure>();

        void Check(string field, bool given, bool valid, string message)
        {
            if (given ? !valid : wholeRow)
            {
                failures.Add(new ValidationFailure(field, message));
            }
        }

        Check(nameof(input.PricingWeekdays), input.PricingWeekdays is not null, Weekdays(input.PricingWeekdays) is not null, PricingWeekdays.Message);
        Check(nameof(input.PriceDecimals), input.PriceDecimals is not null, IsDecimals(input.PriceDecimals), UnitPricingSettings.PriceDecimalsMessage);
        Check(nameof(input.UnitDecimals), input.UnitDecimals is not null, IsDecimals(input.UnitDecimals), UnitPricingSettings.UnitDecimalsMessage);
        Check(
            nameof(input.PriceMoveLimitPercent),
            input.PriceMoveLimitPercent is not null,
            input.PriceMoveLimitPercent is { } percent && UnitPricingSettings.IsMoveLimit(percent),
            UnitPricingSettings.PriceMoveLimitMessage);
        return failures;
    }

    /// <summary>The terms of fields that have no failure, a missing one with its starting value.</summary>
    public static UnitPricingTerms Terms(IUnitPricingTermsInput input)
    {
        var starting = UnitPricingTerms.Starting;
        return new UnitPricingTerms(
            Weekdays(input.PricingWeekdays) ?? starting.PricingWeekdays,
            (int)(input.PriceDecimals ?? starting.PriceDecimals),
            (int)(input.UnitDecimals ?? starting.UnitDecimals),
            input.PriceMoveLimitPercent ?? starting.PriceMoveLimitPercent);
    }

    private static bool IsDecimals(decimal? value) =>
        value is >= 0m and <= UnitPricingSettings.MaxDecimals && decimal.Truncate(value.Value) == value;

    /// <summary>1 to 7 different names of the days of the week; else none.</summary>
    private static PricingWeekdays? Weekdays(IReadOnlyList<string>? names)
    {
        if (names is null)
        {
            return null;
        }

        var days = names
            .Select(name => Enum.GetValues<DayOfWeek>().Where(day => string.Equals(day.ToString(), name, StringComparison.OrdinalIgnoreCase)).ToList())
            .ToList();
        return days.Count > 0 && days.All(match => match.Count == 1) && days.Select(match => match[0]).Distinct().Count() == days.Count
            ? PricingWeekdays.Of(days.Select(match => match[0]).ToList())
            : null;
    }
}
