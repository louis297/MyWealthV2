using System.Globalization;
using FluentValidation.Results;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.ManagedFunds.Units;

/// <summary>The fields of a row of pricing settings as a body has them: the four of docs/features/fund-units.md R9, the three
/// of docs/features/fund-dealing.md R4 and the two of docs/features/fund-pricing-errors.md R4. The decimals are read as numbers, so that a fraction is refused at its field.</summary>
public interface IUnitPricingTermsInput
{
    IReadOnlyList<string>? PricingWeekdays { get; }

    decimal? PriceDecimals { get; }

    decimal? UnitDecimals { get; }

    decimal? PriceMoveLimitPercent { get; }

    /// <summary>A time of day in UTC as <c>HH:mm</c>.</summary>
    string? CutOffTime { get; }

    decimal? MinimumApplicationAmount { get; }

    decimal? MinimumHoldingUnits { get; }

    /// <summary>Fund-pricing-errors R4: optional in every body.</summary>
    decimal? PricingErrorThresholdPercent { get; }

    /// <summary>Fund-pricing-errors R4: optional in every body.</summary>
    decimal? MinimumCompensationAmount { get; }
}

/// <summary>Fund-units R9, fund-dealing R4, fund-pricing-errors R4: the shape of the fields, and the terms they give.</summary>
internal static class UnitPricingTermsInput
{
    /// <summary>Fund-dealing R4. The decimals of the base currency are checked where the fund is known
    /// (<see cref="UnitPricingSettingsRules.EnsureAmountFits"/>).</summary>
    private const string MinimumApplicationAmountMessage = "MinimumApplicationAmount must be 0 or more.";

    /// <summary>Fund-pricing-errors R4; see <see cref="MinimumApplicationAmountMessage"/>.</summary>
    private const string MinimumCompensationAmountMessage = "MinimumCompensationAmount must be 0 or more.";

    private const string TimeFormat = "HH:mm";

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
        Check(nameof(input.CutOffTime), input.CutOffTime is not null, Time(input.CutOffTime) is not null, UnitPricingSettings.CutOffTimeMessage);
        Check(
            nameof(input.MinimumApplicationAmount), input.MinimumApplicationAmount is not null, input.MinimumApplicationAmount >= 0m,
            MinimumApplicationAmountMessage);

        // The least holding has the decimals of the row's own units; a wrong number of them is refused at its own field.
        var unitDecimals = input.UnitDecimals is null ? UnitPricingSettings.StartingUnitDecimals
            : IsDecimals(input.UnitDecimals) ? (int)input.UnitDecimals.Value
            : UnitPricingSettings.MaxDecimals;
        Check(
            nameof(input.MinimumHoldingUnits),
            input.MinimumHoldingUnits is not null,
            input.MinimumHoldingUnits is { } units && UnitPricingSettings.IsMinimumHolding(units, unitDecimals),
            UnitPricingSettings.MinimumHoldingUnitsMessage(unitDecimals));

        // Fund-pricing-errors R4: a row that leaves them out is whole, so a page that does not know them still writes one.
        if (input.PricingErrorThresholdPercent is { } threshold && !UnitPricingSettings.IsPricingErrorThreshold(threshold))
        {
            failures.Add(new ValidationFailure(nameof(input.PricingErrorThresholdPercent), UnitPricingSettings.PricingErrorThresholdMessage));
        }

        if (input.MinimumCompensationAmount < 0m)
        {
            failures.Add(new ValidationFailure(nameof(input.MinimumCompensationAmount), MinimumCompensationAmountMessage));
        }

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
            input.PriceMoveLimitPercent ?? starting.PriceMoveLimitPercent)
        {
            CutOffTime = Time(input.CutOffTime) ?? starting.CutOffTime,
            MinimumApplicationAmount = input.MinimumApplicationAmount ?? starting.MinimumApplicationAmount,
            MinimumHoldingUnits = input.MinimumHoldingUnits ?? starting.MinimumHoldingUnits,
            PricingErrorThresholdPercent = input.PricingErrorThresholdPercent ?? starting.PricingErrorThresholdPercent,
            MinimumCompensationAmount = input.MinimumCompensationAmount ?? starting.MinimumCompensationAmount
        };
    }

    /// <summary>A cut-off as a body and an item have it.</summary>
    public static string Text(TimeOnly time) => time.ToString(TimeFormat, CultureInfo.InvariantCulture);

    private static TimeOnly? Time(string? text) =>
        TimeOnly.TryParseExact(text, TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time : null;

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
