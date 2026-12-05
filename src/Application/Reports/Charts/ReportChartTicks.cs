using System.Globalization;

namespace MyWealthV2.Application.Reports.Charts;

/// <summary>A value of a chart, and whether its day is incomplete.</summary>
public sealed record AxisPoint(decimal Value, bool Incomplete = false);

/// <summary>The ticks of the value axis and the step between them. A step of 0 is the one tick of a chart of zeros.</summary>
public sealed record ValueAxis(decimal Step, IReadOnlyList<decimal> Ticks);

/// <summary>Where the label of a tick of the time axis sits against the tick.</summary>
public enum TickAnchor
{
    Start,
    Middle,
    End
}

/// <summary>A tick of the time axis: its day, its place, its label and where the label sits against the tick.</summary>
public sealed record TimeTick(DateOnly Date, double X, string Label, TickAnchor Anchor);

/// <summary>
/// The rules of adviser-portal-chart-look "Ticks" for a chart of a report (performance-report R30): the value axis, the
/// labels of money and of a return, and the time axis. The C# form of <c>src/AdviserPortal/src/shared/chart/ticks.ts</c>.
/// The width of a character and the least gap between two labels are arguments, because the chart look writes its rules
/// in pixels for the portal; called with 7 and 8 they give its worked cases.
/// </summary>
public static class ReportChartTicks
{
    private static readonly string[] MonthNames = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

    private static readonly (decimal Size, string Suffix)[] Units = [(1_000_000m, "M"), (1_000m, "K"), (1m, "")];

    /// <summary>
    /// "The value axis", rules 1 to 4: from the lowest to the highest value, of the complete days when there are two or
    /// more, with 0 when the chart includes it, widened to a fiftieth of the value and then to whole steps.
    /// </summary>
    public static ValueAxis ValueAxis(IReadOnlyList<AxisPoint> points, bool includesZero)
    {
        ArgumentNullException.ThrowIfNull(points);
        var complete = points.Where(point => !point.Incomplete).ToList();
        var counted = (complete.Count >= 2 ? complete : points).Select(point => point.Value).ToList();
        var low = counted.Count == 0 ? 0m : counted.Min();
        var high = counted.Count == 0 ? 0m : counted.Max();
        if (includesZero)
        {
            low = Math.Min(low, 0m);
            high = Math.Max(high, 0m);
        }

        if (low == 0m && high == 0m)
        {
            return new ValueAxis(0m, [0m]);
        }

        var largest = Math.Max(Math.Abs(low), Math.Abs(high));
        if (high - low < largest / 50m)
        {
            var middle = (low + high) / 2m;
            low = middle - largest / 100m;
            high = middle + largest / 100m;
        }

        var step = NiceStep((high - low) / 4m);
        return Spanning(low, high, step);
    }

    /// <summary>The ticks at each whole step from <paramref name="low"/> rounded down to <paramref name="high"/> rounded up.</summary>
    public static ValueAxis Spanning(decimal low, decimal high, decimal step)
    {
        var first = (long)Math.Floor(low / step);
        var last = (long)Math.Ceiling(high / step);
        var ticks = new List<decimal>();
        for (var index = first; index <= last; index++)
        {
            ticks.Add(Normal(index * step));
        }

        return new ValueAxis(step, ticks);
    }

    /// <summary>
    /// The labels of a chart of money: in millions from 1,000,000, in thousands from 10,000, else grouped; each with the
    /// decimals the step needs, and in the next smaller unit when the step needs more than two.
    /// </summary>
    public static IReadOnlyList<string> MoneyLabels(ValueAxis axis)
    {
        ArgumentNullException.ThrowIfNull(axis);
        if (axis.Step == 0m)
        {
            return axis.Ticks.Select(_ => "0").ToList();
        }

        var largest = axis.Ticks.Max(Math.Abs);
        var unit = largest >= 1_000_000m ? 0 : largest >= 10_000m ? 1 : 2;
        while (unit < 2 && DecimalsOf(axis.Step / Units[unit].Size) > 2)
        {
            unit++;
        }

        var (size, suffix) = Units[unit];
        var decimals = DecimalsOf(axis.Step / size);
        return axis.Ticks.Select(tick => Grouped(tick / size, decimals) + suffix).ToList();
    }

    /// <summary>The labels of a return: the decimals the step needs, "%", and "+" above 0.</summary>
    public static IReadOnlyList<string> PercentLabels(ValueAxis axis)
    {
        ArgumentNullException.ThrowIfNull(axis);
        var decimals = DecimalsOf(axis.Step);
        return axis.Ticks.Select(tick => (tick > 0m ? "+" : "") + Grouped(tick, decimals) + "%").ToList();
    }

    /// <summary>
    /// "The time axis": the ticks of the span, then rules 1 to 3. A label is centred on its tick; the first tick drawn,
    /// and a tick on 1 January, carry the year. A label is reckoned at <paramref name="charWidth"/> a character, and two
    /// labels next to each other are at least <paramref name="leastGap"/> apart.
    /// </summary>
    public static IReadOnlyList<TimeTick> TimeTicks(
        DateOnly first, DateOnly last, Func<DateOnly, double> x, double svgWidth, double charWidth, double leastGap)
    {
        ArgumentNullException.ThrowIfNull(x);
        var span = last.DayNumber - first.DayNumber;
        TimeTick Tick(DateOnly day, bool withYear, TickAnchor anchor = TickAnchor.Middle) => new(day, x(day), DayLabel(day, withYear), anchor);
        if (span == 0)
        {
            return [Tick(first, true)];
        }

        List<TimeTick> Label(List<DateOnly> days) => days.Select((day, index) => Tick(day, index == 0 || IsFirstOfYear(day))).ToList();
        double Half(TimeTick tick) => tick.Label.Length * charWidth / 2;

        var days = new List<DateOnly>();
        for (var day = first; day <= last; day = day.AddDays(1))
        {
            if (IsTickDay(day, span))
            {
                days.Add(day);
            }
        }

        // 1. Edges: a tick whose label would cross an edge of the SVG is not drawn. The year moves with the first tick.
        while (true)
        {
            var crossing = Label(days).FindIndex(tick => tick.X - Half(tick) < 0 || tick.X + Half(tick) > svgWidth);
            if (crossing < 0)
            {
                break;
            }

            days.RemoveAt(crossing);
        }

        // 2. Room: while two labels next to each other are less than the gap apart, every second tick is dropped.
        while (true)
        {
            var ticks = Label(days);
            var tight = ticks.Where((tick, index) => index > 0 && tick.X - Half(tick) - (ticks[index - 1].X + Half(ticks[index - 1])) < leastGap)
                .Any();
            if (!tight || days.Count < 2)
            {
                break;
            }

            days = days.Where((_, index) => index % 2 == 0).ToList();
        }

        // 3. Never fewer than two: the first and the last day, each label kept inside the plot.
        if (days.Count < 2)
        {
            return [Tick(first, true, TickAnchor.Start), Tick(last, IsFirstOfYear(last), TickAnchor.End)];
        }

        return Label(days);
    }

    /// <summary>"1 Oct", or "1 Oct 2026" with the year.</summary>
    public static string DayLabel(DateOnly day, bool withYear) =>
        withYear ? $"{day.Day} {MonthNames[day.Month - 1]} {day.Year}" : $"{day.Day} {MonthNames[day.Month - 1]}";

    /// <summary>The short English name of a month: "Jun".</summary>
    public static string MonthName(int month) => MonthNames[month - 1];

    /// <summary>The decimals a value needs: 2.5 needs 1, 0.025 needs 3.</summary>
    public static int DecimalsOf(decimal value)
    {
        for (var places = 0; places < 28; places++)
        {
            if (decimal.Round(value, places) == value)
            {
                return places;
            }
        }

        return 28;
    }

    /// <summary>Rule 3: the first of 1, 2, 2.5, 5 and 10, times a power of 10, that is at least the given size.</summary>
    private static decimal NiceStep(decimal least)
    {
        var power = 1m;
        while (power > least)
        {
            power /= 10m;
        }

        while (power * 10m <= least)
        {
            power *= 10m;
        }

        foreach (var factor in new[] { 1m, 2m, 2.5m, 5m, 10m })
        {
            if (factor * power >= least)
            {
                return Normal(factor * power);
            }
        }

        return Normal(10m * power);
    }

    private static string Grouped(decimal value, int decimals) =>
        value.ToString("N" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    /// <summary>Drops the trailing zeros of a decimal's scale, so that a tick of 2.50 reads as 2.5.</summary>
    private static decimal Normal(decimal value) => value / 1.000000000000000000000000000000000m;

    private static bool IsFirstOfYear(DateOnly day) => day is { Month: 1, Day: 1 };

    /// <summary>Whether a day is a tick for a span: each Monday, the 1st of each month, or the first day of each quarter.</summary>
    private static bool IsTickDay(DateOnly day, int span) =>
        span <= 45 ? day.DayOfWeek == DayOfWeek.Monday
        : span <= 200 ? day.Day == 1
        : day.Day == 1 && (day.Month - 1) % 3 == 0;
}
