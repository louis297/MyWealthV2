using MyWealthV2.Application.BankReconciliations;
using MyWealthV2.Application.ClientMoneyAccounts;
using MyWealthV2.Application.Reports.BankReconciliation;
using NUnit.Framework;
using Shouldly;
using UglyToad.PdfPig;

namespace MyWealthV2.Application.UnitTests.Reports.BankReconciliation;

/// <summary>
/// Bank-reconciliation R25: the PDF prints the item labels of the run page (adviser-portal-dashboard D51, with the
/// kinds that trade-settlement, migration-batches and advisory-fee-collection added to it).
/// </summary>
public class BankReconciliationPdfTests
{
    private static readonly DateTimeOffset RanAt = new(2026, 11, 24, 17, 0, 0, TimeSpan.Zero);

    [TestCase("UnsettledTrades", "Timing", "Trades waiting for settlement")]
    [TestCase("TradesNeedingAction", "Break", "Trades that need action")]
    [TestCase("UnbookedFills", "Break", "Settled trades not booked yet")]
    [TestCase("TradeFees", "Known", "Trade fees held in the trust account")]
    [TestCase("MigrationNotPosted", "Timing", "Received for a migration batch not posted yet")]
    [TestCase("AdvisoryFees", "Known", "Advisory fees held in the trust account")]
    [TestCase("UnitDealingUnsettled", "Timing", "Applications and redemptions waiting for their money")]
    public void AnItem_PrintsTheLabelOfItsKind_NotTheKindItself(string kind, string itemClass, string label)
    {
        var pdf = BankReconciliationPdf.Render(Model(new BankReconciliationItemDto(kind, itemClass, 12.5m, 1, null, null, null)));

        var text = Text(pdf);
        text.ShouldContain($"{label}: ");
        text.ShouldNotContain($"{kind}:");
    }

    private static string Text(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        return string.Join(' ', document.GetPages().SelectMany(page => page.GetWords()).Select(word => word.Text));
    }

    private static BankReconciliationPdfModel Model(BankReconciliationItemDto item)
    {
        var totals = new BankReconciliationTotalsDto(
            Total(item, "Break"), Total(item, "Timing"), Total(item, "Known"));
        var run = new BankReconciliationDto
        {
            Id = Guid.Parse("0f3c2a71-5b8e-4d29-9a61-7c4e2b9d1f08"),
            ClientMoneyAccount = new BankReconciliationAccountDto(
                Guid.Parse("4a7d1e92-3c5b-4f80-b2e6-9d1a8c7f3e15"), "NZD", "Simulator Bank", "Demo Advisory Trust", "SIM-DEMO-NZD", true),
            FundBankAccount = null,
            ManagedFundId = null,
            ManagedFundName = null,
            Trigger = "Daily",
            RanAt = RanAt,
            RanBy = null,
            Status = "Breaks",
            BankBalance = 1_000m,
            BalanceAt = RanAt.AddMinutes(-5),
            OpeningBalance = 0m,
            StatementLinesTotal = 1_000m,
            CustodialCash = 987.5m,
            Difference = 12.5m,
            Totals = totals,
            ReservedCash = 0m,
            PaymentsInFlight = new BankReconciliationPaymentsDto(0, 0m),
            OpenSettlements = new BankReconciliationPaymentsDto(0, 0m),
            OpenDealingSettlements = new BankReconciliationPaymentsDto(0, 0m),
            Feed = new ClientMoneyAccountFeedDto(RanAt.AddMinutes(-5), null, null),
            Items = [item]
        };

        return new BankReconciliationPdfModel("Demo Advisory", RanAt.AddMinutes(5), run, NoBankBalance: false, DecimalPlaces: 2);
    }

    private static BankReconciliationTotalDto Total(BankReconciliationItemDto item, string itemClass) =>
        item.Class == itemClass ? new BankReconciliationTotalDto(1, item.Amount) : new BankReconciliationTotalDto(0, 0m);
}
