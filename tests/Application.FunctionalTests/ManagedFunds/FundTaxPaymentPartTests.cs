using System.Net;
using Microsoft.EntityFrameworkCore;
using MyWealthV2.Application.BankFeed;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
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
    private static async Task<Guid> LineAsync(FundTaxWorld world, decimal amount, BankLineDirection direction = BankLineDirection.Debit)
    {
        var bank = await FundOutsideHttp.BankAccountAsync(world.Fund.Fund, "NZD");
        var line = new BankFeedLine(
            "fake-" + Guid.NewGuid().ToString("N"), Today, direction, amount, "NZD", "Inland Revenue", "03-0049-0001100-27", "PIE 2022");
        BankFeedHttp.Feed.Add(bank.AccountNumber, line);
        await BankFeedHttp.RunAsync();
        return (await BankFeedHttp.LineAsync(line.Id!)).PublicId;
    }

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
