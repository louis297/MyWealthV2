using MyWealthV2.Application.Valuations;

namespace MyWealthV2.Application.NetWorth;

/// <summary>The item of the movement (funds-under-management-report R19) from its read.</summary>
public static class FundsUnderManagementMovementMapping
{
    public static FundsUnderManagementMovementDto ToDto(FundsUnderManagementMovementRead read, Func<string, int> decimalPlaces)
    {
        ArgumentNullException.ThrowIfNull(read);
        IReadOnlyList<FoldLineDto> Lines(FoldedDay day) =>
            day.Fold.Lines.Select(line => FoldLineDto.From(line, decimalPlaces, read.ReportingCurrency)).ToList();
        MovementEndDto End(MovementEnd end) => new(
            end.Day.Date, Lines(end.Day), end.Day.Total, end.Day.Complete, end.Customers, end.Day.Accounts, end.Day.IncompleteAccounts,
            end.Day.MissingAccounts);
        static MovementAdviserEndDto AdviserEnd(MovementAdviserEnd end) => new(end.Total, end.Complete, end.Customers, end.Accounts);
        static MovementFlowDto Flow(MovementFlow flow) => new(
            flow.Date, flow.TransactionId, flow.Type.ToString(), flow.CustomerId, flow.CustomerName, flow.AccountId, flow.AccountName,
            flow.AdviserId, flow.Currency, flow.Amount, flow.Value, flow.InstrumentId, flow.Quantity);

        return new FundsUnderManagementMovementDto(
            read.ReportingCurrency,
            read.From,
            read.To,
            read.DayCount,
            End(read.Start),
            End(read.End),
            Amounts(read.Amounts),
            read.Currencies.Select(row => new MovementCurrencyDto(
                    row.Currency, row.StartTotal, row.EndTotal, row.MoneyIn, row.MoneyOut, row.Internal, row.AdvisoryFees, row.Gain,
                    row.GainBeforeAdvisoryFees))
                .ToList(),
            read.ByAdviser.Select(entry => new MovementAdviserDto(
                    entry.AdviserId, entry.Name, AdviserEnd(entry.Start), AdviserEnd(entry.End), Amounts(entry.Amounts)))
                .ToList(),
            new MovementLargestFlowsDto(
                read.LargestFlows.In.Select(Flow).ToList(), read.LargestFlows.Out.Select(Flow).ToList(), read.LargestFlows.NotValued),
            read.Days.Select(day => new MovementDayDto(
                    day.Day.Date, Lines(day.Day), day.Day.Total, day.Day.Complete, day.Day.Accounts, day.Day.IncompleteAccounts,
                    day.Day.MissingAccounts, day.MoneyIn, day.MoneyOut, day.AdvisoryFees, day.Contributed))
                .ToList());
    }

    private static MovementAmountsDto Amounts(MovementAmounts amounts) => new(
        amounts.MoneyIn, amounts.MoneyOut, amounts.NetFlow, amounts.WithholdingTax, amounts.AdvisoryFees, amounts.TradeFees, amounts.Fees,
        amounts.Income, amounts.ForeignTax, amounts.Gain, amounts.GainBeforeAdvisoryFees);
}
