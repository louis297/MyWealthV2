using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.BankFeed;
using MyWealthV2.Application.FunctionalTests.Infrastructure;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund pricing errors R44 (docs/features/fund-pricing-errors.md): what the items that exist say of a pricing
/// error.</summary>
[Parallelizable]
public class PricingErrorFieldTests : TestBase
{
    private static JsonElement? Field(JsonElement item, string name) => item.TryGetProperty(name, out var value) ? value : null;

    private static Task<JsonElement> TransactionAsync(string token, Guid id) => ReadAsync(token, $"/transactions/{id}");

    [Test]
    public async Task ThePrice_AndTheFund_NameTheErrorOfTheDay()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var prices = $"{FundHttp.Path}/{world.FundId}/unit-prices";
        async Task ShouldShowAsync(Guid? errorId, string? status, int open)
        {
            var item = await ReadAsync(world.Admin, $"{prices}/2021-06-08");
            var listed = (await ReadAsync(world.Admin, $"{prices}?from=2021-06-08&to=2021-06-10")).GetProperty("items").EnumerateArray().ToList();
            (FundHttp.Text(item, "status"), Number(item, "price")).ShouldBe(("Published", 1.1059m));
            foreach (var price in new[] { item, listed[2] })
            {
                var error = Field(price, "pricingError").ShouldNotBeNull();
                if (errorId is null)
                {
                    error.ValueKind.ShouldBe(JsonValueKind.Null);
                    continue;
                }

                Fields(error).ShouldBe(["id", "status", "correctPrice", "errorPercent"]);
                (error.GetProperty("id").GetGuid(), FundHttp.Text(error, "status"), Number(error, "correctPrice"), Number(error, "errorPercent"))
                    .ShouldBe((errorId.Value, status, 1.1005m, 0.49m));
            }

            Field(listed[0], "pricingError")!.Value.ValueKind.ShouldBe(JsonValueKind.Null);
            var fund = await ReadAsync(world.Admin, $"{FundHttp.Path}/{world.FundId}");
            var funds = (await ReadAsync(world.Admin, FundHttp.Path)).GetProperty("items").EnumerateArray().Single();
            foreach (var row in new[] { fund, funds })
            {
                Number(row.GetProperty("unit"), "openPricingErrors").ShouldBe(open);
            }
        }

        await ShouldShowAsync(null, null, 0);

        // A record that was decided as not material counts for nothing, and a later one takes the day.
        var refused = await RecordAsync(world.Admin, world.FundId, ExampleBody());
        await DecideAsync(world.Fund, refused, "NotMaterial");
        await ShouldShowAsync(null, null, 0);
        var id = await RecordAsync(world.Admin, world.FundId, ExampleBody());
        await RecordAsync(world.Admin, world.FundId, Body(null, (PricingErrorWorld.June(14), 1_000_000m)));
        await ShouldShowAsync(id, "Draft", 2);
        await DecideAsync(world.Fund, id);
        await world.RunAsync(PricingErrorWorld.June(18));
        await ShouldShowAsync(id, "Applied", 2);
    }

    [Test]
    public async Task TheRegisterLine_AndTheTransactions_NameTheCompensation()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var id = await RecordAsync(world.Admin, world.FundId, ExampleBody());
        await DecideAsync(world.Fund, id);
        await world.RunAsync(PricingErrorWorld.June(18));
        var posted = await PricingErrorDb.PostedAsync(id);

        var lines = (await ReadAsync(world.Admin, $"{FundHttp.Path}/{world.FundId}/unit-register/lines?accountId={world.Sam.AccountId}"))
            .GetProperty("items").EnumerateArray().ToList();
        lines.Select(line => (
                FundHttp.Text(line, "reason"), Number(line, "units"), FundHttp.Text(line, "dealingInstructionId") is null,
                Field(line, "pricingErrorId")?.GetString()))
            .ShouldBe([("PricingErrorCompensation", 88.7397m, true, id.ToString()), ("Application", 18_084.8177m, false, null)]);

        foreach (var (holder, transaction, type) in new[] { (world.Sam, posted[0], "UnitIssue"), (world.Taylor, posted[1], "UnitCompensation") })
        {
            var line = await PricingErrorDb.LineAsync(id, holder.AccountId);
            var token = (await TestApp.IssueAccessTokenAsync(holder.Person)).AccessToken;
            var item = await TransactionAsync(token, transaction.PublicId);
            var listed = (await ReadAsync(token, "/transactions?pageSize=100")).GetProperty("items").EnumerateArray().ToList();
            foreach (var row in new[] { item, listed.Single(row => row.GetProperty("id").GetGuid() == transaction.PublicId) })
            {
                FundHttp.Text(row, "type").ShouldBe(type);
                var compensation = row.GetProperty("pricingErrorCompensation");
                compensation.ValueKind.ShouldBe(JsonValueKind.Object);
                Fields(compensation).ShouldBe(["managedFundId", "managedFundName", "pricingErrorId", "compensationLineId", "documents"]);
                (compensation.GetProperty("managedFundId").GetGuid(), FundHttp.Text(compensation, "managedFundName"),
                        compensation.GetProperty("pricingErrorId").GetGuid(), compensation.GetProperty("compensationLineId").GetGuid())
                    .ShouldBe((world.FundId, world.Fund.Fund.Name, id, line.PublicId));
                compensation.GetProperty("documents").GetProperty("notice").ValueKind.ShouldBe(JsonValueKind.Null);
                row.GetProperty("pricingErrorPayment").ValueKind.ShouldBe(JsonValueKind.Null);
            }

            listed.Where(row => FundHttp.Text(row, "id") != transaction.PublicId.ToString())
                .ShouldAllBe(row => row.GetProperty("pricingErrorCompensation").ValueKind == JsonValueKind.Null);
        }

        // The units of a compensation were dealt for no instruction, so they have no confirmation.
        var deal = (await TransactionAsync(world.Admin, posted[0].PublicId)).GetProperty("unitDealing");
        (FundHttp.Text(deal, "dealingInstructionId"), Number(deal, "units"), FundHttp.Text(deal, "pricingDay"), deal.GetProperty("documents").GetProperty("confirmation").ValueKind)
            .ShouldBe((null, 88.7397m, "2021-06-18", JsonValueKind.Null));
        (await TransactionAsync(world.Admin, posted[1].PublicId)).GetProperty("unitDealing").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task TheTransactionOfTheFirmsPayment_NamesTheError()
    {
        var (world, id) = await FormerHolderWorld.CreateAsync();
        await world.Units.RunAsync(4);
        var (_, fundBank) = await DealingSettlementDb.BanksAsync(world.Fund);
        BankFeedHttp.Feed.AddReceipt(fundBank.AccountNumber, 20m, "NZD", (await PricingErrorDb.FindAsync(id)).FirmPaymentReference);
        await BankFeedHttp.RunAsync();
        var posted = (await PricingErrorDb.OfSourceAsync(TransactionSourceKind.PricingErrorPayment, id)).ShouldHaveSingleItem();

        var item = await TransactionAsync(world.Admin, posted.PublicId);

        var payment = item.GetProperty("pricingErrorPayment");
        payment.ValueKind.ShouldBe(JsonValueKind.Object);
        Fields(payment).ShouldBe(["managedFundId", "pricingErrorId"]);
        (payment.GetProperty("managedFundId").GetGuid(), payment.GetProperty("pricingErrorId").GetGuid()).ShouldBe((world.FundId, id));
        item.GetProperty("pricingErrorCompensation").ValueKind.ShouldBe(JsonValueKind.Null);
    }
}
