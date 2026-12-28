using System.Globalization;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Reports.CustomerPricingErrorNotice;

/// <summary>Fund-pricing-errors R38: what the generator read for one notice: the compensation line with its deals, the words of the
/// error, the time its Transaction was booked at, and the names.</summary>
public sealed record PricingErrorNoticeSources(
    string TenantName,
    FirmDetails FirmDetails,
    string CustomerName,
    string AccountName,
    string Currency,
    int CurrencyDecimalPlaces,
    string FundName,
    string Symbol,
    int UnitDecimals,
    string NoticeText,
    decimal MinimumCompensationAmount,
    IReadOnlyList<PricingErrorNoticeDeal> Deals,
    decimal Loss,
    decimal Units,
    decimal Amount,
    bool BelowMinimum,
    CompensationRemedy? Remedy,
    DateTimeOffset? BookedAt);

/// <summary>A deal of the line, as it was dealt and at the correct price. <c>Kind</c> and the three fields after it are those of the
/// instruction; units that tax cancelled or issued have none (fund-tax R33).</summary>
public sealed record PricingErrorNoticeDeal(
    DateOnly PricingDay,
    int PriceDecimals,
    decimal PublishedPrice,
    decimal CorrectPrice,
    DealingInstructionKind? Kind,
    RedemptionForm? Form,
    decimal? RequestedUnits,
    decimal? RequestedAmount,
    decimal Units,
    decimal Amount,
    decimal CorrectUnits,
    decimal CorrectAmount,
    decimal Loss,
    PricingErrorDealKind DealKind = PricingErrorDealKind.Instruction);

/// <summary>Builds the content of a Pricing Error Notice from what was read (docs/features/fund-pricing-errors.md R38). It forms no
/// figure: it prints those of the line and of its deals.</summary>
public static class PricingErrorNoticeReport
{
    public const string Title = "Notice of a pricing error";

    private static readonly string[] Columns =
        ["Pricing day", "Instruction", "Price published", "Correct price", "As dealt", "At the correct price", "Difference"];

    private static readonly float[] Widths = [0.95f, 2f, 0.85f, 0.95f, 1.45f, 1.45f, 1.3f];

    public static TradeConfirmationContent Build(PricingErrorNoticeSources sources, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var details = sources.FirmDetails;
        var firm = details.Name ?? sources.TenantName;
        return new TradeConfirmationContent(
            [firm, .. details.AddressLines, .. new[] { details.Contact, details.Note }.OfType<string>()],
            Title,
            [
                $"Customer: {sources.CustomerName}",
                $"Account: {sources.AccountName} ({sources.Currency})",
                $"Fund: {sources.FundName} ({sources.Symbol})",
                $"Generated: {generatedAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} (UTC)"
            ],
            [
                new TradeConfirmationHeading("What happened"),
                new TradeConfirmationText(sources.NoticeText),
                new TradeConfirmationHeading("Your dealing at these prices"),
                new TradeConfirmationTable(Columns, sources.Deals.Select(deal => Row(sources, deal)).ToList(), Widths),
                new TradeConfirmationText($"In all: {Money(sources, sources.Loss)}."),
                new TradeConfirmationHeading("What we have done"),
                new TradeConfirmationText(Done(sources, firm)),
                new TradeConfirmationText("The published price of a day is not changed. The correct price is shown here for your records."),
                new TradeConfirmationText($"Check this against your own records. If it is not what you expect, tell {firm}."),
                new TradeConfirmationText("Every date is a UTC date.")
            ],
            sources.CustomerName,
            Title,
            CheckFailure: null);
    }

    private static string Done(PricingErrorNoticeSources sources, string firm) => sources switch
    {
        { BelowMinimum: true } =>
            $"The difference is below {Money(sources, sources.MinimumCompensationAmount)}, the least amount this fund pays for a pricing error. Nothing was issued or paid.",
        { Remedy: CompensationRemedy.Units, BookedAt: { } at } =>
            $"We issued {Units(sources, sources.Units)} of {sources.FundName} to this account on {Day(at)}, at no cost to you. They are the units you are short of.",
        { Remedy: CompensationRemedy.Payment, BookedAt: { } at } =>
            $"We paid {Money(sources, sources.Amount)} into this account on {Day(at)}. It can be withdrawn once the fund has paid it into our client money account.",
        { Remedy: CompensationRemedy.OutsidePlatform } =>
            $"We owe you {Money(sources, sources.Amount)}. Nothing can be paid into this account, so {firm} will pay you directly.",
        _ => throw new InvalidOperationException("A notice is made of a compensation line that was applied, or that is below the least amount.")
    };

    private static List<string> Row(PricingErrorNoticeSources sources, PricingErrorNoticeDeal deal) =>
    [
        Day(deal.PricingDay),
        Instruction(sources, deal),
        Price(deal.PublishedPrice, deal.PriceDecimals),
        Price(deal.CorrectPrice, deal.PriceDecimals),
        Dealt(sources, deal, deal.Units, deal.Amount),
        Dealt(sources, deal, deal.CorrectUnits, deal.CorrectAmount),
        deal.Loss < 0m ? $"{Money(sources, -deal.Loss)} in your favour" : Money(sources, deal.Loss)
    ];

    private static string Instruction(PricingErrorNoticeSources sources, PricingErrorNoticeDeal deal) => deal.DealKind switch
    {
        PricingErrorDealKind.TaxCancellation => $"Units cancelled for tax of {Money(sources, deal.Amount)}",
        PricingErrorDealKind.TaxIssue => $"Units issued for a tax credit of {Money(sources, deal.Amount)}",
        _ => Entered(sources, deal)
    };

    private static string Entered(PricingErrorNoticeSources sources, PricingErrorNoticeDeal deal) => (deal.Kind, deal.Form) switch
    {
        (DealingInstructionKind.Application, _) => $"Application of {Money(sources, deal.RequestedAmount!.Value)}",
        (_, RedemptionForm.All) => "Redemption of all units",
        (_, RedemptionForm.Amount) => $"Redemption of {Money(sources, deal.RequestedAmount!.Value)}",
        _ => $"Redemption of {Units(sources, deal.RequestedUnits!.Value)}"
    };

    /// <summary>What the price decided: the units of an application and of tax, the money of a redemption, and both for a redemption by
    /// amount, which may have taken every unit.</summary>
    private static string Dealt(PricingErrorNoticeSources sources, PricingErrorNoticeDeal deal, decimal units, decimal amount) =>
        (deal.Kind, deal.Form) switch
        {
            (null, _) => Units(sources, units),
            (DealingInstructionKind.Application, _) => Units(sources, units),
            (_, RedemptionForm.Amount) => $"{Units(sources, units)}, {Money(sources, amount)}",
            _ => Money(sources, amount)
        };

    private static string Money(PricingErrorNoticeSources sources, decimal value) =>
        $"{ReportChart.AmountText(value, sources.CurrencyDecimalPlaces)} {sources.Currency}";

    private static string Units(PricingErrorNoticeSources sources, decimal value) => $"{UnitText.Units(value, sources.UnitDecimals)} units";

    private static string Price(decimal value, int decimals) => UnitText.Price(value, decimals);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Day(DateTimeOffset instant) => Day(DateOnly.FromDateTime(instant.UtcDateTime));
}
