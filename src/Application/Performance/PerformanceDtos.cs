using MyWealthV2.Domain.Performance;

namespace MyWealthV2.Application.Performance;

/// <summary>The parts of an answer that the performance of an account and of a Customer share (account-performance
/// R25; customer-performance R20).</summary>
internal static class PerformanceDtos
{
    public static PerformanceAmountsDto Amounts(ReturnAmounts amounts) =>
        new(amounts.MoneyIn, amounts.MoneyOut, amounts.WithholdingTax, amounts.AdvisoryFees, amounts.TradeFees, amounts.Income,
            amounts.ForeignTax, amounts.Gain, amounts.GainBeforeAdvisoryFees, amounts.Fees);

    public static TimeWeightedReturnDto TimeWeighted(TimeWeightedReturn timeWeighted) =>
        new(
            timeWeighted.Status.ToString(),
            timeWeighted.Approximate,
            timeWeighted.BridgedDays,
            timeWeighted.NoCapitalDays,
            timeWeighted.UnlinkedGain,
            Figure(timeWeighted.Net),
            Figure(timeWeighted.Gross));

    public static MoneyWeightedReturnDto MoneyWeighted(AccountReturn result) =>
        new(Figure(result.MoneyWeightedNet), Figure(result.MoneyWeightedGross));

    /// <summary>Performance-report R1–R3: the months of a result.</summary>
    public static IReadOnlyList<ReturnMonthDto> Months(AccountReturn result) =>
        result.Months.Select(month => new ReturnMonthDto(
            month.Month,
            month.From,
            month.To,
            month.DayCount,
            month.Through,
            month.EndValue,
            month.MoneyIn,
            month.MoneyOut,
            month.AdvisoryFees,
            month.Approximate,
            new ReturnMonthFigureDto(month.Net.ReturnPercent, month.Net.ToDatePercent),
            new ReturnMonthFigureDto(month.Gross.ReturnPercent, month.Gross.ToDatePercent))).ToList();

    private static ReturnFigureDto Figure(ReturnFigure figure) => new(figure.ReturnPercent, figure.AnnualisedPercent);

    private static MoneyWeightedFigureDto Figure(MoneyWeightedFigure figure) =>
        new(figure.Status.ToString(), figure.ReturnPercent, figure.AnnualisedPercent);
}
