using System.Net;
using System.Text.Json;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankReconciliations;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund tax R27 to R30, R34 and R35 (docs/features/fund-tax.md): what the fund owes Inland Revenue after a quarter is applied,
/// until a person records the bank's line that paid it.</summary>
[Parallelizable]
public class FundTaxPaymentTests : TestBase
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static async Task<FundTaxQuarter> QuarterAsync(FundTaxWorld world) => (await world.QuartersAsync())[0];

    private static async Task<ClientMoneyAccount> BankAsync(FundTaxWorld world) => await FundOutsideHttp.BankAccountAsync(world.Fund.Fund, "NZD");

    /// <summary>A line of the bank that no payment of the platform explains.</summary>
    private static async Task<BankStatementLine> LineAsync(
        ClientMoneyAccount bank, decimal amount = 120.53m, BankLineDirection direction = BankLineDirection.Debit, string? returnOf = null)
    {
        var line = new BankFeedLine(
            "fake-" + Guid.NewGuid().ToString("N"), Today, direction, amount, "NZD", "Inland Revenue", "03-0049-0001100-27", "PIE 2022 Q3",
            ReturnOf: returnOf);
        BankFeedHttp.Feed.Add(bank.AccountNumber, line);
        await BankFeedHttp.RunAsync();
        return await BankFeedHttp.LineAsync(line.Id!);
    }

    private static async Task<HttpResponseMessage> RecordAsync(FundTaxWorld world, Guid lineId, string? token = null, string? rowVersion = null)
    {
        var quarter = await QuarterAsync(world);
        return await FundTaxHttp.PayAsync(
            token ?? world.Admin, world.FundId,
            new
            {
                statementLineId = lineId,
                quarters = new[]
                {
                    new
                    {
                        quarterId = quarter.PublicId, amount = Math.Abs(quarter.TaxPayable!.Value),
                        rowVersion = rowVersion ?? Convert.ToBase64String(quarter.RowVersion)
                    }
                }
            });
    }

    private static async Task ShouldRecordAsync(FundTaxWorld world, Guid lineId)
    {
        var response = await RecordAsync(world, lineId);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static async Task<decimal> ReservedAsync(FundTaxWorld world) =>
        (await FundAccountHttp.ItemAsync(world.Admin, world.CashAccountId)).GetProperty("reservedCash").GetDecimal();

    /// <summary>§1.1: the debit line pays the 120.53, and the quarter says so.</summary>
    [Test]
    public async Task TheDebitLine_IsRecordedAsThePayment()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var (cash, reserved) = (await FundAccountHttp.CashAsync(world.Admin, world.CashAccountId), await ReservedAsync(world));
        var line = await LineAsync(await BankAsync(world));
        (line.Status, line.UnmatchedReason).ShouldBe((BankStatementLineStatus.Unmatched, UnmatchedReason.UnknownPayment));

        await ShouldRecordAsync(world, line.PublicId);

        var quarter = await QuarterAsync(world);
        (quarter.PaymentStatus, quarter.PaidAmount).ShouldBe((FundTaxPaymentStatus.Recorded, 120.53m));
        var recorded = (await FundTaxDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        (recorded.StatementLineId, recorded.Amount, recorded.Difference).ShouldBe((line.Id, 120.53m, 0m));
        recorded.Parts.Select(part => (part.FundTaxQuarterId, part.Amount)).ShouldBe([(quarter.Id, 120.53m)]);
        var posted = await FundTaxDb.TransactionAsync(recorded.TransactionId);
        (posted.Type, posted.Memo, posted.SourceKind, posted.SourcePublicId)
            .ShouldBe((TransactionType.TransferOut, "PIE tax", TransactionSourceKind.FundTaxPayment, recorded.PublicId));
        posted.CashLegs.Select(leg => (leg.Role, leg.Amount)).ShouldBe([(CashLegRole.Principal, -120.53m)]);
        var detail = posted.PaymentDetail.ShouldNotBeNull();
        (detail.ValueDate, detail.PayeeName, detail.Reference).ShouldBe((Today, "Inland Revenue", "PIE 2022 Q3"));
        (await FundAccountHttp.CashAsync(world.Admin, world.CashAccountId)).ShouldBe(cash - 120.53m);
        (await ReservedAsync(world)).ShouldBe(reserved - 120.53m);

        line = await BankFeedHttp.LineAsync(line.OutsideId);
        (line.Status, line.MatchMethod, line.FundTaxPaymentId, line.MatchedTransactionId, line.LastAction)
            .ShouldBe((BankStatementLineStatus.Matched, StatementLineMatchMethod.FundTaxPayment, recorded.Id, posted.Id, StatementLineAction.Matched));
        var item = await FundTaxHttp.QuarterAsync(world.Admin, world.FundId, quarter.PublicId);
        var payment = item.GetProperty("payment");
        (FundHttp.Text(payment, "status"), FundTaxHttp.Number(payment, "amount"), FundHttp.Text(payment, "direction"))
            .ShouldBe(("Recorded", 120.53m, "ToInlandRevenue"));
        FundTaxHttp.Fields(payment).ShouldContain("records");
        var record = payment.GetProperty("records").EnumerateArray().ShouldHaveSingleItem();
        (record.GetProperty("statementLineId").GetGuid(), record.GetProperty("transactionId").GetGuid()).ShouldBe((line.PublicId, posted.PublicId));
        FundHttp.Text(record.GetProperty("recordedBy"), "name").ShouldBe("Tess Admin");
        item.GetProperty("allowed").EnumerateArray().Select(step => step.GetString()).ShouldBe(["MakeExitNotices"]);
        (await StatementLineHttp.GetAsync(world.Admin, line.PublicId)).GetProperty("fundTaxQuarterIds").EnumerateArray()
            .Select(id => id.GetGuid()).ShouldBe([quarter.PublicId]);

        // R29: the entry is no hand's to reverse, and the payment is recorded once.
        (await TenantHttp.Send(HttpMethod.Post, $"/transactions/{posted.PublicId}/reverse", world.Admin, new { }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await FundHttp.ShouldRefuseAsync(
            await RecordAsync(world, (await LineAsync(await BankAsync(world))).PublicId), string.Empty, "This quarter has no payment to record.");
    }

    /// <summary>R27: from the day after the tax is applied until its payment is booked, the fund owes it, so the price does not
    /// move.</summary>
    [Test]
    public async Task TheTax_IsALiabilityOfTheFund_UntilItIsPaid()
    {
        var world = await FundTaxWorld.AppliedAsync();
        await world.RunAsync(Monday.AddDays(2));

        var stored = await FundValuationDb.StoredAsync(world.FundId);
        stored.Single(row => row.Date == Monday).Lines.ShouldNotContain(line => line.Kind == FundValuationLineKind.TaxPayable);
        foreach (var day in new[] { Monday.AddDays(1), Monday.AddDays(2) })
        {
            var line = stored.Single(row => row.Date == day).Lines.Where(row => row.Kind == FundValuationLineKind.TaxPayable).ShouldHaveSingleItem();
            (line.Amount, line.Value, line.Status, line.Currency.Trim()).ShouldBe((120.53m, 120.53m, FundValuationLineStatus.Counted, "NZD"));
            line.FundTaxQuarterId.ShouldBe((await QuarterAsync(world)).Id);
        }

        var prices = (await FundUnitDb.PricesAsync(world.FundId)).Where(row => row.Date > Monday).ToList();
        prices.Select(row => (row.UnitsOnIssue, row.Price)).ShouldBe([(799_884.3281m, 1.0420m), (799_884.3281m, 1.0420m)]);

        // R42: the last of the liabilities, and it names its quarter.
        var item = await FundChargeHttp.GetAsync(world.Admin, $"{FundHttp.Path}/{world.FundId}/valuations/{Monday.AddDays(1):yyyy-MM-dd}");
        var last = item.GetProperty("lines").EnumerateArray().Last();
        (FundHttp.Text(last, "kind"), last.GetProperty("fundTaxQuarterId").GetGuid(), last.GetProperty("taxYear").GetInt32(), last.GetProperty("quarter").GetInt32())
            .ShouldBe(("TaxPayable", (await QuarterAsync(world)).PublicId, 2022, 3));

        await ShouldRecordAsync(world, (await LineAsync(await BankAsync(world))).PublicId);
        await FundTaxDb.BookPaymentOnAsync(world.FundId, Monday.AddDays(3));
        await world.RunAsync(Monday.AddDays(3));
        var after = (await FundValuationDb.StoredAsync(world.FundId))[^1];
        after.Lines.ShouldNotContain(row => row.Kind == FundValuationLineKind.TaxPayable);
        after.NetAssetValue.ShouldBe(stored.Single(row => row.Date == Monday.AddDays(2)).NetAssetValue);
    }

    /// <summary>R28: what the fund owes is not there for an order or for a fund charge.</summary>
    [Test]
    public async Task TheTax_IsReservedCash_FromTheMomentItIsApplied()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await world.RiseAsync();
        var before = await ReservedAsync(world);

        await world.RunAsync(Monday);

        var item = await FundAccountHttp.ItemAsync(world.Admin, world.CashAccountId);
        (FundTaxHttp.Number(item, "reservedCash"), FundTaxHttp.Number(item, "availableCash"))
            .ShouldBe((before + 120.53m, FundTaxHttp.Number(item, "cashBalance") - before - 120.53m));
    }

    /// <summary>R27, R29: a quarter of credits is owed to the fund, reserves nothing, and is recorded with a credit line.</summary>
    [Test]
    public async Task ARefund_IsAnAsset_AndComesIntoTheFund()
    {
        var world = await FundTaxWorld.WorkedOutAsync();
        await DealingDb.RedeemAsync(world.FundId, world.A.AccountId, RedemptionForm.All, null, Monday);
        await world.RiseAsync();
        await world.RunAsync(Monday.AddDays(1));
        var quarter = await QuarterAsync(world);
        (quarter.TaxPayable, quarter.PaymentStatus).ShouldBe((-51.87m, FundTaxPaymentStatus.Due));
        var line = (await FundValuationDb.StoredAsync(world.FundId))[^1].Lines
            .Where(row => row.Kind == FundValuationLineKind.TaxReceivable).ShouldHaveSingleItem();
        (line.Amount, line.Side).ShouldBe((51.87m, FundValuationLineSide.Asset));
        var reserved = await ReservedAsync(world);
        var bank = await BankAsync(world);
        await FundHttp.ShouldRefuseAsync(
            await RecordAsync(world, (await LineAsync(bank, 51.87m)).PublicId), "StatementLineId", "This line cannot pay the tax of a fund.");

        var receipt = await LineAsync(bank, 51.87m, BankLineDirection.Credit);
        await ShouldRecordAsync(world, receipt.PublicId);

        var posted = await FundTaxDb.TransactionAsync((await FundTaxDb.PaymentsAsync(world.FundId)).Single().TransactionId);
        (posted.Type, posted.Memo, posted.CashLegs.Single().Amount, posted.BankReceiptDetail!.PayerName)
            .ShouldBe((TransactionType.TransferIn, "PIE tax refund", 51.87m, "Inland Revenue"));
        (await ReservedAsync(world)).ShouldBe(reserved);
        await FundHttp.ShouldRefuseAsync(
            await StatementLineHttp.ActAsync(world.Admin, receipt.PublicId, "unmatch", new() { ["note"] = "Wrong" }), "Status",
            "This line is the tax of a managed fund and cannot be unmatched.");

        // The bank takes it back: nothing is reversed, and a person corrects the account.
        var recall = await LineAsync(bank, 51.87m, BankLineDirection.Debit, returnOf: receipt.OutsideId);
        (recall.Status, recall.UnmatchedReason).ShouldBe((BankStatementLineStatus.Unmatched, UnmatchedReason.RecallNotCovered));
        (await QuarterAsync(world)).PaymentStatus.ShouldBe(FundTaxPaymentStatus.Recorded);
        (await FundTaxDb.TransactionAsync(posted.Id)).ReversedByTransactionId.ShouldBeNull();
    }

    /// <summary>R35: what the fund owes is reserved, and the entry of its payment is explained by the bank's line.</summary>
    [Test]
    public async Task ABankReconciliationOfTheFund_HasNoItemForTheTax()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var bank = await BankAsync(world);
        async Task<JsonElement> ReconcileAsync()
        {
            await BankFeedHttp.PullAsync();
            var created = await FundHttp.JsonAsync(
                await BankReconciliationHttp.PostAsync(world.Admin, new { fundBankAccountId = bank.PublicId }), HttpStatusCode.Created);
            return await BankReconciliationHttp.GetAsync(world.Admin, created.GetProperty("id").GetGuid());
        }

        var before = await ReconcileAsync();
        await ShouldRecordAsync(world, (await LineAsync(bank)).PublicId);
        var after = await ReconcileAsync();

        after.GetProperty("reservedCash").GetDecimal().ShouldBe(before.GetProperty("reservedCash").GetDecimal() - 120.53m);
        BankReconciliationHttp.Items(after).ShouldBe(BankReconciliationHttp.Items(before));
        after.GetProperty("difference").GetDecimal().ShouldBe(before.GetProperty("difference").GetDecimal());
    }

    [Test]
    public async Task ALineThatDoesNotFit_IsRefused()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        var bank = await BankAsync(world);
        var (clientMoney, _) = await DealingSettlementDb.BanksAsync(world.Fund);
        const string cannot = "This line cannot pay the tax of a fund.";

        await FundHttp.ShouldRefuseAsync(
            await RecordAsync(world, (await LineAsync(bank, 100m)).PublicId), "Quarters",
            "The line is 100.00 NZD, and a payment settles at most 1.00 NZD more than its line. These amounts are 120.53 NZD.");
        await FundHttp.ShouldRefuseAsync(
            await RecordAsync(world, (await LineAsync(bank, 120.53m, BankLineDirection.Credit)).PublicId), "StatementLineId", cannot);
        await FundHttp.ShouldRefuseAsync(await RecordAsync(world, (await LineAsync(clientMoney)).PublicId), "StatementLineId", cannot);
        (await RecordAsync(world, Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RecordAsync(world, (await LineAsync(await FundOutsideHttp.BankAccountAsync(south.Fund, "NZD"))).PublicId))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var line = (await LineAsync(bank)).PublicId;
        (await RecordAsync(world, line, rowVersion: "AAAAAAAAAAE=")).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await RecordAsync(world, line, world.Fund.Officer)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await RecordAsync(world, line, south.Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await PricingErrorDb.CloseAsync(world.CashAccountId);
        await FundHttp.ShouldRefuseAsync(await RecordAsync(world, line), string.Empty, "The fund has no open account in NZD.");
        await PricingErrorDb.CloseAsync(world.CashAccountId, AccountStatus.Open);
        await DealingSettlementDb.SetActiveAsync(bank.Id, false);
        await ShouldRecordAsync(world, line);
    }

    /// <summary>R34: the account of the fund stays open while the tax of a quarter is not applied or not paid.</summary>
    [Test]
    public async Task TheAccountOfTheFund_StaysOpen_WhileTheTaxIsOpen()
    {
        const string message = "Cannot close an account while tax of the fund is not applied or not paid.";
        var fund = await FundWorld.ForAsync("North Advisory", "north-advisory", "NZD");
        await FundValuationDb.StartOnAsync(fund.FundId, Tuesday);
        var account = await FundValuationDb.AddAccountAsync(fund.FundId, "NZD", Tuesday);
        await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId);
        await FundIncomeDb.StateAsync(fund.FundId, Wednesday);
        await Valuations.ValuationRunDb.RunAsync(fund.Tenant.Id, Friday);
        (await FundTaxDb.QuartersAsync(fund.FundId)).ShouldHaveSingleItem().Status.ShouldBe(FundTaxQuarterStatus.Ready);

        await FundHttp.ShouldRefuseAsync(await FundAccountHttp.SetOpenAsync(fund.Admin, account, open: false), string.Empty, message);

        await Valuations.ValuationRunDb.RunAsync(fund.Tenant.Id, Monday);
        (await FundTaxDb.QuartersAsync(fund.FundId))[0].Status.ShouldBe(FundTaxQuarterStatus.Applied);
        (await FundAccountHttp.SetOpenAsync(fund.Admin, account, open: false)).IsSuccessStatusCode.ShouldBeTrue();
    }
}
