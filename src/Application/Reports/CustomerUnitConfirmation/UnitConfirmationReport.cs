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

    public static TradeConfirmationContent Build(UnitConfirmationSources sources, DateTimeOffset generatedAt) =>
        throw new NotImplementedException();
}
