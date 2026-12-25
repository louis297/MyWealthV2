using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.AdjustmentRequests;
using MyWealthV2.Application.FunctionalTests.CorporateActions;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.InKindTransfers;
using MyWealthV2.Application.FunctionalTests.Instruments;
using MyWealthV2.Application.FunctionalTests.MigrationBatches;
using MyWealthV2.Application.FunctionalTests.Orders;
using MyWealthV2.Application.FunctionalTests.Portfolios;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund units R6 (docs/features/fund-units.md): a unit comes into an account and leaves it only through the unit
/// register, so every other flow refuses a unit Instrument with nothing written.</summary>
[Parallelizable]
public class FundUnitRefusalTests : TestBase
{
    private const string IssuedByItsFund = "A unit of a managed fund is issued and cancelled by its fund.";

    [Test]
    public async Task AnOrder_AnAdjustment_AndAnInKindTransfer_AreRefused()
    {
        var world = await TransferWorld.CreateAsync();
        var unit = (await FundUnitDb.InsertAsync(world.Tenant.Id)).PublicId;
        var before = await TransferHttp.TransactionCountAsync(world.AccountId);

        foreach (var side in new[] { "Buy", "Sell" })
        {
            var order = OrderHttp.Body(world.AccountId, unit, side, 10m);
            await FundHttp.ShouldRefuseAsync(await OrderHttp.PostAsync(world.Adviser, order), "InstrumentId", IssuedByItsFund);
            await FundHttp.ShouldRefuseAsync(
                await OrderHttp.Send(HttpMethod.Post, "/orders/preview", world.Adviser, order), "InstrumentId", IssuedByItsFund);
        }

        foreach (var direction in new[] { "In", "Out" })
        {
            await FundHttp.ShouldRefuseAsync(
                await TransferHttp.PostAsync(world.Adviser, TransferHttp.Body(world.AccountId, unit, direction, 10m)), "InstrumentId", IssuedByItsFund);
        }

        await FundHttp.ShouldRefuseAsync(
            await AdjustmentRequestHttp.PostAsync(
                world.TenantAdmin, AdjustmentWorld.Body(world.AccountId, security: AdjustmentWorld.Holding(unit, 10m, 10m))),
            "Security",
            IssuedByItsFund);

        (await OrderHttp.OrderCountAsync(world.AccountId)).ShouldBe(0);
        (await TransferHttp.ListIdsAsync(world.TenantAdmin)).ShouldBeEmpty();
        (await AdjustmentRequestHttp.CountAsync(world.AccountId)).ShouldBe(0);
        (await TransferHttp.TransactionCountAsync(world.AccountId)).ShouldBe(before);
    }

    [Test]
    public async Task EachHandEntry_IsRefused_OnAnExternalAccount()
    {
        var world = await OrderWorld.CreateAsync();
        var unit = (await FundUnitDb.InsertAsync(world.Tenant.Id)).PublicId;
        var account = await CustodialHttp.OpenExternalAsync(world.TenantAdmin, world.Customer.PublicId);
        var at = DateTimeOffset.UtcNow.AddMinutes(-5).ToString("o");
        var dividend = new HandEntryBody(ExternalDividendTests.DividendPath)
        {
            ["accountId"] = account,
            ["instrumentId"] = unit,
            ["quantity"] = 10m,
            ["grossAmount"] = 5m,
            ["taxSource"] = "NewZealand",
            ["taxes"] = Array.Empty<object>(),
            ["imputationCredit"] = 0m,
            ["bookedAt"] = at
        };
        HandEntryBody[] entries =
        [
            HandEntryHttp.Trade(HandEntryHttp.BuyPath, account, unit, 1m, 10m, at),
            HandEntryHttp.Trade(HandEntryHttp.SellPath, account, unit, 1m, 10m, at),
            HandEntryHttp.StockIn(account, unit, 1m, 10m, at),
            HandEntryHttp.StockOut(account, unit, 1m, at),
            HandEntryHttp.ShareChange(HandEntryHttp.SplitPath, account, unit, 200m, at),
            HandEntryHttp.ShareChange(HandEntryHttp.BonusPath, account, unit, 200m, at),
            HandEntryHttp.ShareChange(HandEntryHttp.ScripPath, account, unit, 200m, at),
            dividend
        ];

        foreach (var entry in entries)
        {
            await FundHttp.ShouldRefuseAsync(await HandEntryHttp.PostAsync(world.TenantAdmin, entry), "InstrumentId", IssuedByItsFund);
        }

        await FundHttp.ShouldRefuseAsync(
            await HandEntryHttp.PostAsync(world.TenantAdmin, HandEntryHttp.OpeningHoldings(account, at, (world.InstrumentId, 1m, 10m), (unit, 1m, 10m))),
            "Security[1].InstrumentId",
            IssuedByItsFund);
        (await TransferHttp.TransactionCountAsync(account)).ShouldBe(0);
    }

    [Test]
    public async Task ACorporateAction_IsRefused()
    {
        var world = await FundWorld.CreateAsync();
        var unit = await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);

        foreach (var body in new[] { CorporateActionHttp.CreateBody(unit), CorporateActionHttp.DividendBody(unit) })
        {
            await FundHttp.ShouldRefuseAsync(
                await CorporateActionHttp.Send(HttpMethod.Post, CorporateActionHttp.Root, world.Admin, body),
                "InstrumentId",
                "A unit of a managed fund takes no corporate action.");
        }

        (await CorporateActionFeedHttp.ActionsOfAsync(world.Tenant.Id)).ShouldBeEmpty();
    }

    [Test]
    public async Task ATargetOfAPortfolio_IsRefused_AtItsLine()
    {
        var world = await FundWorld.CreateAsync();
        var unit = await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        var share = await OrderHttp.CreateInstrumentAsync(world.Admin, quoteCurrency: "NZD");
        object Lines(Guid second) => new object[] { new { instrumentId = share, targetWeight = 60m }, new { instrumentId = second, targetWeight = 40m } };
        const string message = "A unit of a managed fund cannot be a target of a portfolio.";

        await FundHttp.ShouldRefuseAsync(
            await PortfolioHttp.Send(HttpMethod.Post, "/portfolios", world.Admin, new { name = "Balanced", baseCurrency = "NZD", lines = Lines(unit) }),
            "Lines[1].InstrumentId",
            message);
        var other = await OrderHttp.CreateInstrumentAsync(world.Admin, "BETA", "NZD");
        var created = await PortfolioHttp.Send(
            HttpMethod.Post, "/portfolios", world.Admin, new { name = "Balanced", baseCurrency = "NZD", lines = Lines(other) });
        var id = (await FundHttp.JsonAsync(created, HttpStatusCode.Created)).GetProperty("id").GetGuid();
        var rowVersion = FundHttp.Text(await PortfolioAsync(world.Admin, id), "rowVersion");
        await FundHttp.ShouldRefuseAsync(
            await PortfolioHttp.Send(HttpMethod.Put, $"/portfolios/{id}", world.Admin, new { name = "Growth", rowVersion, lines = Lines(unit) }),
            "Lines[1].InstrumentId",
            message);

        FundHttp.Text(await PortfolioAsync(world.Admin, id), "rowVersion").ShouldBe(rowVersion);
    }

    [Test]
    public async Task AHoldingOfAMigrationBatch_IsAnIssue_AndTheBatchIsNotSubmitted()
    {
        var world = await MigrationWorld.CreateAsync();
        var unit = (await FundUnitDb.InsertAsync(world.Tenant.Id)).PublicId;

        var id = await MigrationBatchHttp.CreateIdAsync(
            world.TenantAdmin,
            MigrationBatchHttp.Body([MigrationBatchHttp.Entry(world.AccountId, null, MigrationBatchHttp.Holding(unit, 40_000m, 40_000m))]));

        MigrationBatchHttp.Codes(await MigrationBatchHttp.GetAsync(world.TenantAdmin, id)).ShouldContain(nameof(MigrationIssueCode.InstrumentIsFundUnit));
        var submit = await MigrationBatchHttp.ActAsync(world.TenantAdmin, id, "submit");
        submit.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ProblemResponse.ReadAsync(submit)).Code.ShouldBe("migration_batch_not_valid");
    }

    /// <summary>R5, R6: its fund makes and changes a unit; only the tax attributes and the asset categories are a
    /// person's.</summary>
    [Test]
    public async Task AUnitInstrument_IsNotMade_Renamed_DisabledOrEnabled_ByTheInstrumentRoutes()
    {
        var world = await FundWorld.CreateAsync();
        var unit = await FundUnitHttp.SetUpAsync(world.Admin, world.FundId);
        const string changedOnItsFund = "The unit of a managed fund is changed on its fund.";

        await FundHttp.ShouldRefuseAsync(
            await InstrumentHttp.Send(HttpMethod.Post, "/instruments", world.Admin, new { symbol = "NGF", name = "North Growth", quoteCurrency = "NZD", managedFundId = world.FundId }),
            "ManagedFundId",
            "The unit of a managed fund is set up on its fund.");
        var before = await InstrumentAsync(world.Admin, unit);
        var rowVersion = FundHttp.Text(before, "rowVersion");
        foreach (var token in new[] { world.Admin, world.System })
        {
            await FundHttp.ShouldRefuseAsync(
                await InstrumentHttp.Send(HttpMethod.Put, $"/instruments/{unit}", token, new { name = "Another name", rowVersion }), "", changedOnItsFund);
            foreach (var action in new[] { "disable", "enable" })
            {
                await FundHttp.ShouldRefuseAsync(
                    await InstrumentHttp.Send(HttpMethod.Post, $"/instruments/{unit}/{action}", token, new { rowVersion }), "", changedOnItsFund);
            }
        }

        (await InstrumentAsync(world.Admin, unit)).ToString().ShouldBe(before.ToString());
        var categories = await InstrumentHttp.Send(HttpMethod.Put, $"/instruments/{unit}/asset-categories", world.Admin, new
        {
            assetCategories = new[] { new { category = "AustralasianEquities", percent = 100 } },
            assetCategoryNote = (string?)null,
            rowVersion
        });
        categories.StatusCode.ShouldBe(HttpStatusCode.NoContent, await categories.Content.ReadAsStringAsync());
    }

    private static async Task<JsonElement> PortfolioAsync(string token, Guid id) =>
        await FundHttp.JsonAsync(await PortfolioHttp.Send(HttpMethod.Get, $"/portfolios/{id}", token), HttpStatusCode.OK);

    private static async Task<JsonElement> InstrumentAsync(string token, Guid id) =>
        await FundHttp.JsonAsync(await InstrumentHttp.Send(HttpMethod.Get, $"/instruments/{id}", token), HttpStatusCode.OK);
}
