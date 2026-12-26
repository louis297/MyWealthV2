using System.Globalization;
using MyWealthV2.Application.Reports.Charts;
using MyWealthV2.Application.Reports.CustomerTradeConfirmation;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.ValueObjects;

namespace MyWealthV2.Application.Reports.CustomerUnitConfirmation;

/// <summary>Fund-dealing R39: what the generator read for one document: the dealt instruction, its Transaction with the sums of its
/// legs on the Account (signed), and the names.</summary>
public sealed record UnitConfirmationSources(
    string TenantName,
    FirmDetails FirmDetails,
    string CustomerName,
    string AccountName,
    string Currency,
    int CurrencyDecimalPlaces,
    string FundName,
    string Symbol,
    DealingInstructionKind Kind,
    decimal Units,
    decimal Price,
    decimal Amount,
    bool AllUnits,
    DateOnly PricingDay,
    DateTimeOffset EnteredAt,
    Guid TransactionId,
    DateTimeOffset BookedAt,
    decimal SecurityLegs,
    decimal CashLegs);

/// <summary>Builds the content of a Unit Confirmation from what was read (docs/features/fund-dealing.md R39). It forms no figure: it
/// prints the figures of the instruction and checks that the ledger has the same.</summary>
public static class UnitConfirmationReport
{
    public const string Title = "Unit Confirmation";

    public const string CheckFailureMessage = "The entries of this deal are not the units and the amount of its instruction.";

    public static TradeConfirmationContent Build(UnitConfirmationSources sources, DateTimeOffset generatedAt)
    {
        ArgumentNullException.ThrowIfNull(sources);
        var firm = FirmBlockOf(sources);
        var reference = sources.TransactionId.ToString("D")[..8];
        return new TradeConfirmationContent(
            firm,
            Title,
            [
                $"Customer: {sources.CustomerName}",
                $"Account: {sources.AccountName} ({sources.Currency})",
                $"Reference: {reference}",
                $"Generated: {generatedAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} (UTC)"
            ],
            [.. Blocks(sources, firm[0])],
            sources.CustomerName,
            $"{Title} {reference}",
            Agrees(sources) ? null : CheckFailureMessage);
    }

    private static IEnumerable<TradeConfirmationBlock> Blocks(UnitConfirmationSources sources, string firm)
    {
        var issue = sources.Kind == DealingInstructionKind.Application;
        yield return new TradeConfirmationLines([
            new(issue ? "We issued to you" : "We redeemed for you", $"{Plain(sources.Units)} units of {sources.FundName} ({sources.Symbol})"),
            new("Managed by", firm),
            new("Price per unit", $"{Plain(sources.Price)} {sources.Currency}"),
            new("Pricing day", Day(sources.PricingDay)),
            new("Entered", Day(sources.EnteredAt)),
            new("Dealt and booked to your account", Day(sources.BookedAt)),
            new(issue ? "Paid from your account" : "Paid into your account",
                $"{ReportChart.AmountText(sources.Amount, sources.CurrencyDecimalPlaces)} {sources.Currency}"),
            new("Fees deducted", "None")
        ]);
        if (!issue && sources.AllUnits)
        {
            yield return new TradeConfirmationText("This redemption took all the units of this account.");
        }

        yield return new TradeConfirmationText(
            "The price of a pricing day is worked out after that day. It was not known when this instruction was entered.");
        if (!issue)
        {
            yield return new TradeConfirmationText(
                "The money can be withdrawn once the fund has paid it into our client money account.");
        }

        yield return new TradeConfirmationText($"Check this against your own records. If it is not what you expect, tell {firm}.");
        yield return new TradeConfirmationText("Every date is a UTC date.");
    }

    /// <summary>R39: an application adds units and takes cash; a redemption the other way round.</summary>
    private static bool Agrees(UnitConfirmationSources sources)
    {
        var sign = sources.Kind == DealingInstructionKind.Application ? 1 : -1;
        return sources.SecurityLegs == sign * sources.Units && sources.CashLegs == -sign * sources.Amount;
    }

    /// <summary>Customer-statement R31: the name to print, or the Tenant's, then each line of the address, the contact line and the
    /// note.</summary>
    private static List<string> FirmBlockOf(UnitConfirmationSources sources)
    {
        var details = sources.FirmDetails;
        return [details.Name ?? sources.TenantName, .. details.AddressLines, .. new[] { details.Contact, details.Note }.OfType<string>()];
    }

    /// <summary>Trade-confirmation R20: a quantity or a price with up to 8 decimal places and no trailing zeros.</summary>
    private static string Plain(decimal value) => value.ToString("#,0.########", CultureInfo.InvariantCulture);

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Day(DateTimeOffset instant) => Day(DateOnly.FromDateTime(instant.UtcDateTime));
}
