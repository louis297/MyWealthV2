using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankReconciliations;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.LedgerChecks;
using MyWealthV2.Application.FunctionalTests.StatementLines;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Valuations;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund tax R29 and R46 (docs/features/fund-tax.md): a line of the bank settles a part of a quarter, a whole one or several, and may
/// have another amount than they have.</summary>
[Parallelizable]
public class FundTaxPaymentPartTests : TestBase
{
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    /// <summary>The PublicId of a new line of the bank account of the fund that nothing explains.</summary>
    private static async Task<Guid> LineAsync(FundWorld world, decimal amount, BankLineDirection direction = BankLineDirection.Debit)
    {
        var bank = await FundOutsideHttp.BankAccountAsync(world.Fund, "NZD");
        var line = new BankFeedLine(
            "fake-" + Guid.NewGuid().ToString("N"), Today, direction, amount, "NZD", "Inland Revenue", "03-0049-0001100-27", "PIE 2022");
        BankFeedHttp.Feed.Add(bank.AccountNumber, line);
        await BankFeedHttp.RunAsync();
        return (await BankFeedHttp.LineAsync(line.Id!)).PublicId;
    }

    private static Task<Guid> LineAsync(FundTaxWorld world, decimal amount, BankLineDirection direction = BankLineDirection.Debit) =>
        LineAsync(world.Fund, amount, direction);

    private static object Settle(FundTaxQuarter quarter, decimal amount) =>
        new { quarterId = quarter.PublicId, amount, rowVersion = Convert.ToBase64String(quarter.RowVersion) };

    private static Task<HttpResponseMessage> PayAsync(FundTaxWorld world, Guid lineId, string? reason, params object[] quarters) =>
        FundTaxHttp.PayAsync(world.Admin, world.FundId, new { statementLineId = lineId, quarters, differenceReason = reason });

    private static async Task ShouldPayAsync(FundTaxWorld world, Guid lineId, string? reason, params object[] quarters)
    {
        var response = await PayAsync(world, lineId, reason, quarters);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
    }

    private static async Task<FundTaxQuarter> QuarterAsync(FundTaxWorld world) => (await world.QuartersAsync())[0];

    /// <summary>R46: the firm paid late, with the interest in the same payment. The whole line leaves the fund, and the quarter is
    /// settled.</summary>
    [Test]
    public async Task APaymentWithInterestInIt_SettlesTheQuarter_AndKeepsTheDifference()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var cash = await FundAccountHttp.CashAsync(world.Admin, world.CashAccountId);
        var quarter = await QuarterAsync(world);
        var line = await LineAsync(world, 121.80m);
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, line, null, Settle(quarter, 120.53m)), "DifferenceReason", "Give a reason for the difference of 1.27 NZD.");

        await ShouldPayAsync(world, line, " Interest for paying on 20 February. ", Settle(quarter, 120.53m));

        var payment = (await FundTaxDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        (payment.Amount, payment.Difference, payment.DifferenceReason).ShouldBe((121.80m, 1.27m, "Interest for paying on 20 February."));
        payment.Parts.Select(part => part.Amount).ShouldBe([120.53m]);
        quarter = await QuarterAsync(world);
        (quarter.PaymentStatus, quarter.PaidAmount).ShouldBe((FundTaxPaymentStatus.Recorded, 120.53m));
        (await FundTaxDb.TransactionAsync(payment.TransactionId)).CashLegs.Single().Amount.ShouldBe(-121.80m);
        (await FundAccountHttp.CashAsync(world.Admin, world.CashAccountId)).ShouldBe(cash - 121.80m);
    }

    /// <summary>R29: the quarter waits for the rest, and a stale read of it is refused.</summary>
    [Test]
    public async Task TwoPayments_SettleAQuarterInParts()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var before = await QuarterAsync(world);

        await ShouldPayAsync(world, await LineAsync(world, 100m), null, Settle(before, 100m));

        var quarter = await QuarterAsync(world);
        (quarter.PaymentStatus, quarter.PaidAmount, quarter.Outstanding, quarter.PaymentRecordedAt).ShouldBe((FundTaxPaymentStatus.Due, 100m, 20.53m, null));
        var rest = await LineAsync(world, 20.53m);
        (await PayAsync(world, rest, null, Settle(before, 20.53m))).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, rest, null, Settle(quarter, 120.53m)), "Quarters",
            "120.53 NZD is more than the 20.53 NZD outstanding of quarter 3 of tax year 2022.");

        await ShouldPayAsync(world, rest, null, Settle(quarter, 20.53m));

        quarter = await QuarterAsync(world);
        (quarter.PaymentStatus, quarter.PaidAmount, quarter.PaymentRecordedAt is null).ShouldBe((FundTaxPaymentStatus.Recorded, 120.53m, false));
        (await FundTaxDb.PaymentsAsync(world.FundId)).Select(row => row.Amount).ShouldBe([100m, 20.53m]);
    }

    /// <summary>R27, R28, R35: what is left is owed and reserved. The difference reaches the net asset value on the day the payment is
    /// booked.</summary>
    [Test]
    public async Task WhatIsOutstanding_IsOwedAndReserved_UntilTheLastPayment()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var bank = await FundOutsideHttp.BankAccountAsync(world.Fund.Fund, "NZD");
        async Task<decimal> ReservedAsync()
        {
            var reserved = (await FundAccountHttp.ItemAsync(world.Admin, world.CashAccountId)).GetProperty("reservedCash").GetDecimal();
            await BankFeedHttp.PullAsync();
            var run = await FundHttp.JsonAsync(
                await BankReconciliationHttp.PostAsync(world.Admin, new { fundBankAccountId = bank.PublicId }), HttpStatusCode.Created);
            (await BankReconciliationHttp.GetAsync(world.Admin, run.GetProperty("id").GetGuid())).GetProperty("reservedCash").GetDecimal().ShouldBe(reserved);
            return reserved;
        }

        async Task<(decimal? Tax, decimal Assets)> ValuedAsync(DateOnly day)
        {
            await FundTaxDb.BookPaymentOnAsync(world.FundId, day);
            await world.RunAsync(day);
            var valuation = (await FundValuationDb.StoredAsync(world.FundId)).Single(row => row.Date == day);
            return (valuation.Lines.SingleOrDefault(line => line.Kind == FundValuationLineKind.TaxPayable)?.Amount, valuation.NetAssetValue);
        }

        var all = await ReservedAsync();
        await world.RunAsync(FundTaxWorld.Monday.AddDays(1));
        var before = (await FundValuationDb.StoredAsync(world.FundId))[^1].NetAssetValue;

        await ShouldPayAsync(world, await LineAsync(world, 100m), null, Settle(await QuarterAsync(world), 100m));

        (await ReservedAsync()).ShouldBe(all - 100m);
        (await ValuedAsync(FundTaxWorld.Monday.AddDays(2))).ShouldBe((20.53m, before));

        await ShouldPayAsync(world, await LineAsync(world, 21.80m), "Interest.", Settle(await QuarterAsync(world), 20.53m));

        (await ReservedAsync()).ShouldBe(all - 120.53m);
        (await ValuedAsync(FundTaxWorld.Monday.AddDays(3))).ShouldBe((null, before - 1.27m));
    }

    /// <summary>R34: a payment that had another amount than the tax does not keep the account of the fund open.</summary>
    [Test]
    public async Task TheAccountOfTheFund_CanBeClosed_OnceNothingIsOutstanding()
    {
        var fund = await FundWorld.ForAsync("North Advisory", "north-advisory", "NZD");
        await FundValuationDb.StartOnAsync(fund.FundId, FundTaxWorld.Tuesday);
        var account = await FundValuationDb.AddAccountAsync(fund.FundId, "NZD", FundTaxWorld.Tuesday);
        await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId);
        await FundIncomeDb.StateAsync(fund.FundId, FundTaxWorld.Wednesday);
        await ValuationRunDb.RunAsync(fund.Tenant.Id, FundTaxWorld.Friday);
        await ValuationRunDb.RunAsync(fund.Tenant.Id, FundTaxWorld.Monday);
        // A quarter of a fund that has no unit any more, with a tax that waits.
        await FundIncomeDb.InDbAsync(db => db.FundTaxQuarters.IgnoreQueryFilters()
            .ExecuteUpdateAsync(row => row.SetProperty(item => item.TaxPayable, 120.53m).SetProperty(item => item.PaymentStatus, FundTaxPaymentStatus.Due)));
        async Task PayAsync(decimal line, decimal amount, string? reason)
        {
            var quarter = (await FundTaxDb.QuartersAsync(fund.FundId)).ShouldHaveSingleItem();
            var body = new { statementLineId = await LineAsync(fund, line), quarters = new[] { Settle(quarter, amount) }, differenceReason = reason };
            (await FundTaxHttp.PayAsync(fund.Admin, fund.FundId, body)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
            await PostedBeforeTheEntryCheck.InsertCashAsync(account, "TransferIn", line, FundValuationDb.At(FundTaxWorld.Monday).ToString("o"));
        }

        await PayAsync(100m, 100m, null);
        await FundHttp.ShouldRefuseAsync(
            await FundAccountHttp.SetOpenAsync(fund.Admin, account, open: false), string.Empty,
            "Cannot close an account while tax of the fund is not applied or not paid.");

        await PayAsync(21.80m, 20.53m, "Interest.");
        (await FundAccountHttp.SetOpenAsync(fund.Admin, account, open: false)).IsSuccessStatusCode.ShouldBeTrue();
    }

    /// <summary>R46: a return that was rounded is settled, and a debt is not written off with a small line.</summary>
    [Test]
    public async Task APaymentOfLessThanTheTax_SettlesIt_OnlyWithinTheBound()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var quarter = await QuarterAsync(world);

        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, await LineAsync(world, 119m), "Rounded.", Settle(quarter, 120.53m)), "Quarters",
            "The line is 119.00 NZD, and a payment settles at most 1.00 NZD more than its line. These amounts are 120.53 NZD.");
        (await FundTaxDb.PaymentsAsync(world.FundId)).ShouldBeEmpty();
        (await QuarterAsync(world)).Outstanding.ShouldBe(120.53m);

        await ShouldPayAsync(world, await LineAsync(world, 120.50m), "Rounded.", Settle(quarter, 120.53m));

        (await FundTaxDb.PaymentsAsync(world.FundId)).Single().Difference.ShouldBe(-0.03m);
        (await QuarterAsync(world)).PaymentStatus.ShouldBe(FundTaxPaymentStatus.Recorded);
    }

    /// <summary>R29: one payment for two quarters, and a refund that Inland Revenue took off a tax.</summary>
    [Test]
    public async Task OnePayment_SettlesTwoQuarters_AndNetsARefund()
    {
        var world = await FundTaxWorld.YearAsync();
        var quarters = (await world.QuartersAsync()).OrderBy(row => row.To).ToList();
        quarters.Select(row => (row.TaxPayable, row.PaymentStatus)).ShouldBe([(120.53m, FundTaxPaymentStatus.Due), (389.90m, FundTaxPaymentStatus.Due)]);
        var line = await LineAsync(world, 510.43m);

        await ShouldPayAsync(world, line, null, Settle(quarters[0], 120.53m), Settle(quarters[1], 389.90m));

        var payment = (await FundTaxDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        (payment.Amount, payment.Difference).ShouldBe((510.43m, 0m));
        payment.Parts.OrderBy(part => part.Id).Select(part => (part.FundTaxQuarterId, part.Amount)).ShouldBe([(quarters[0].Id, 120.53m), (quarters[1].Id, 389.90m)]);
        (await world.QuartersAsync()).ShouldAllBe(row => row.PaymentStatus == FundTaxPaymentStatus.Recorded);
    }

    /// <summary>R40: a quarter names each payment that settled some of it, and says what is left.</summary>
    [Test]
    public async Task AQuarter_NamesItsPayments_AndWhatIsOutstanding()
    {
        var world = await FundTaxWorld.AppliedAsync();
        async Task<JsonElement> PaymentAsync()
        {
            var quarter = await QuarterAsync(world);
            var item = await FundTaxHttp.QuarterAsync(world.Admin, world.FundId, quarter.PublicId);
            var row = FundTaxHttp.Items(await FundChargeHttp.GetAsync(world.Admin, FundTaxHttp.QuartersPath(world.FundId))).ShouldHaveSingleItem();
            var payment = item.GetProperty("payment");
            (FundTaxHttp.Fields(row).Contains("outstanding"), FundTaxHttp.Fields(payment).Contains("records")).ShouldBe((true, true));
            FundTaxHttp.Number(row, "outstanding").ShouldBe(FundTaxHttp.Number(payment, "outstanding"));
            FundHttp.Text(row, "rowVersion").ShouldBe(Convert.ToBase64String(quarter.RowVersion));
            return payment;
        }

        var payment = await PaymentAsync();
        (FundTaxHttp.Number(payment, "outstanding"), payment.GetProperty("records").GetArrayLength()).ShouldBe((120.53m, 0));
        var first = await LineAsync(world, 100m);
        await ShouldPayAsync(world, first, null, Settle(await QuarterAsync(world), 100m));

        payment = await PaymentAsync();
        (FundHttp.Text(payment, "status"), FundTaxHttp.Number(payment, "amount"), FundTaxHttp.Number(payment, "outstanding"), FundHttp.Text(payment, "recordedAt"))
            .ShouldBe(("Due", 120.53m, 20.53m, null));
        var second = await LineAsync(world, 21.80m);
        await ShouldPayAsync(world, second, "Interest.", Settle(await QuarterAsync(world), 20.53m));

        payment = await PaymentAsync();
        (FundHttp.Text(payment, "status"), FundTaxHttp.Number(payment, "outstanding")).ShouldBe(("Recorded", 0m));
        FundHttp.Text(payment, "recordedAt").ShouldNotBeNull();
        var records = payment.GetProperty("records").EnumerateArray().ToList();
        FundTaxHttp.Fields(records[0]).ShouldBe(
        [
            "id", "amount", "statementLineId", "transactionId", "lineAmount", "difference", "differenceReason", "quarterCount", "recordedBy", "recordedAt"
        ]);
        records.Select(row => (row.GetProperty("statementLineId").GetGuid(), FundTaxHttp.Number(row, "amount"), FundTaxHttp.Number(row, "lineAmount"),
                FundTaxHttp.Number(row, "difference"), FundHttp.Text(row, "differenceReason"), row.GetProperty("quarterCount").GetInt32()))
            .ShouldBe([(first, 100m, 100m, 0m, null, 1), (second, 20.53m, 21.80m, 1.27m, "Interest.", 1)]);
        var stored = await FundTaxDb.PaymentsAsync(world.FundId);
        records.Select(row => row.GetProperty("id").GetGuid()).ShouldBe(stored.Select(row => row.PublicId));
    }

    /// <summary>R42: the Transaction and the line of the bank name every quarter that the payment settled.</summary>
    [Test]
    public async Task TheTransactionAndTheLine_NameTheQuartersOfThePayment()
    {
        var world = await FundTaxWorld.YearAsync();
        var quarters = (await world.QuartersAsync()).OrderBy(row => row.To).ToList();
        var line = await LineAsync(world, 511.43m);
        await ShouldPayAsync(world, line, "A penalty.", Settle(quarters[1], 389.90m), Settle(quarters[0], 120.53m));
        var payment = (await FundTaxDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        var transactionId = (await FundTaxDb.TransactionAsync(payment.TransactionId)).PublicId;

        foreach (var row in new[]
                 {
                     await FundChargeHttp.GetAsync(world.Admin, $"/transactions/{transactionId}"),
                     FundTaxHttp.Items(await FundChargeHttp.GetAsync(world.Admin, $"/transactions?accountId={world.CashAccountId}&pageSize=100"))
                         .Single(row => row.GetProperty("id").GetGuid() == transactionId)
                 })
        {
            var item = row.GetProperty("fundTaxPayment");
            FundTaxHttp.Fields(item).ShouldBe(["managedFundId", "difference", "differenceReason", "quarters"]);
            (item.GetProperty("managedFundId").GetGuid(), FundTaxHttp.Number(item, "difference"), FundHttp.Text(item, "differenceReason"))
                .ShouldBe((world.FundId, 1m, "A penalty."));
            item.GetProperty("quarters").EnumerateArray().Select(quarter => (quarter.GetProperty("fundTaxQuarterId").GetGuid(),
                    quarter.GetProperty("taxYear").GetInt32(), quarter.GetProperty("quarter").GetInt32(), FundTaxHttp.Number(quarter, "amount")))
                .ShouldBe([(quarters[0].PublicId, 2022, 3, 120.53m), (quarters[1].PublicId, 2022, 4, 389.90m)]);
        }

        (await StatementLineHttp.GetAsync(world.Admin, line)).GetProperty("fundTaxQuarterIds").EnumerateArray().Select(id => id.GetGuid())
            .ShouldBe([quarters[0].PublicId, quarters[1].PublicId]);
        var other = await LineAsync(world, 7m);
        (await StatementLineHttp.GetAsync(world.Admin, other)).GetProperty("fundTaxQuarterIds").GetArrayLength().ShouldBe(0);
        foreach (var quarter in quarters)
        {
            (await FundTaxHttp.QuarterAsync(world.Admin, world.FundId, quarter.PublicId)).GetProperty("payment").GetProperty("records").EnumerateArray()
                .ShouldHaveSingleItem().GetProperty("quarterCount").GetInt32().ShouldBe(2);
        }
    }

    [Test]
    public async Task ARefundOfOneQuarter_IsTakenOffTheTaxOfAnother()
    {
        var world = await FundTaxWorld.YearAsync();
        // Quarter 4 as a quarter of credits: no run of this world makes one beside a tax.
        await FundIncomeDb.InDbAsync(db => db.FundTaxQuarters.IgnoreQueryFilters().Where(row => row.TaxPayable == 389.90m)
            .ExecuteUpdateAsync(row => row.SetProperty(item => item.TaxPayable, -51.87m)));
        var quarters = (await world.QuartersAsync()).OrderBy(row => row.To).ToList();
        var net = await LineAsync(world, 68.66m);
        await FundHttp.ShouldRefuseAsync(
            await PayAsync(world, await LineAsync(world, 68.66m, BankLineDirection.Credit), null, Settle(quarters[0], 120.53m), Settle(quarters[1], 51.87m)),
            "StatementLineId", "This line cannot pay the tax of a fund.");

        await ShouldPayAsync(world, net, null, Settle(quarters[0], 120.53m), Settle(quarters[1], 51.87m));

        var payment = (await FundTaxDb.PaymentsAsync(world.FundId)).ShouldHaveSingleItem();
        payment.Parts.OrderBy(part => part.Id).Select(part => part.Amount).ShouldBe([120.53m, -51.87m]);
        (await world.QuartersAsync()).ShouldAllBe(row => row.PaymentStatus == FundTaxPaymentStatus.Recorded);
    }

    [Test]
    public async Task ABodyOutOfShape_IsRefused_AndNobodyElseRecords()
    {
        var world = await FundTaxWorld.AppliedAsync();
        var south = await FundWorld.ForAsync("South Advisory", "south-advisory", "NZD");
        var quarter = await QuarterAsync(world);
        var line = await LineAsync(world, 120.53m);
        var settle = Settle(quarter, 120.53m);
        var body = new { statementLineId = line, quarters = new[] { settle } };

        await FundHttp.ShouldRefuseAsync(
            await FundTaxHttp.PayAsync(world.Admin, world.FundId, new { quarters = new[] { settle } }), "StatementLineId", "'Statement Line Id' must not be empty.");
        foreach (var (quarters, message) in new (object[], string)[]
                 {
                     ([], "Name 1 to 20 quarters."),
                     ([.. Enumerable.Repeat(settle, 21)], "Name 1 to 20 quarters."),
                     ([settle, settle], "A quarter is named twice."),
                     ([Settle(quarter, 0m)], "An amount must be above 0, with at most 2 decimals."),
                     ([Settle(quarter, 1.005m)], "An amount must be above 0, with at most 2 decimals."),
                     ([new { amount = 120.53m, rowVersion = "AAAAAAAAAAE=" }], "Give the quarterId, the amount and the rowVersion of each quarter."),
                     ([new { quarterId = quarter.PublicId, rowVersion = "AAAAAAAAAAE=" }], "Give the quarterId, the amount and the rowVersion of each quarter."),
                     ([new { quarterId = quarter.PublicId, amount = 120.53m }], "Give the quarterId, the amount and the rowVersion of each quarter.")
                 })
        {
            await FundHttp.ShouldRefuseAsync(await PayAsync(world, line, null, quarters), "Quarters", message);
        }

        await FundHttp.ShouldRefuseAsync(await PayAsync(world, line, "Interest.", settle), "DifferenceReason", "This payment has no difference to explain.");
        (await FundTaxHttp.PayAsync(world.Admin, world.FundId, new { statementLineId = line, quarters = new[] { settle }, tenantId = Guid.NewGuid() }))
            .StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await PayAsync(world, line, null, new { quarterId = Guid.NewGuid(), amount = 1m, rowVersion = "AAAAAAAAAAE=" })).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var anonymous = await FundTaxHttp.PayAsync(null, world.FundId, body);
        (anonymous.StatusCode, anonymous.Headers.Location).ShouldBe((HttpStatusCode.Unauthorized, null));
        foreach (var token in new[] { world.Fund.Officer, world.Fund.Adviser, world.Fund.Customer, world.Fund.System })
        {
            (await FundTaxHttp.PayAsync(token, world.FundId, body)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await FundTaxHttp.PayAsync(south.Admin, world.FundId, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await FundTaxHttp.PayAsync(south.Admin, south.FundId, body)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await TenantHttp.Send(
                HttpMethod.Post, FundTaxHttp.QuartersPath(world.FundId, $"/{quarter.PublicId}/record-payment"), world.Admin,
                new { statementLineId = line, rowVersion = Convert.ToBase64String(quarter.RowVersion) }))
            .StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await QuarterAsync(world)).PaymentStatus.ShouldBe(FundTaxPaymentStatus.Due);

        await ShouldPayAsync(world, line, null, settle);
    }
}
