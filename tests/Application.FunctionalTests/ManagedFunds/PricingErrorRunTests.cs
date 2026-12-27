using System.Net;
using System.Text.Json;
using MyWealthV2.Application.FunctionalTests.Custody;
using MyWealthV2.Application.FunctionalTests.Tenants;
using MyWealthV2.Application.FunctionalTests.Transactions;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorHttp;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.PricingErrorWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund pricing errors R25 to R31 (docs/features/fund-pricing-errors.md): the valuation run applies an approved error in
/// the dealing step of the next published pricing day.</summary>
[Parallelizable]
public class PricingErrorRunTests : TestBase
{
    private static async Task<Guid> ApprovedAsync(PricingErrorWorld world, Dictionary<string, object?>? body = null)
    {
        var id = await RecordAsync(world.Admin, world.FundId, body ?? ExampleBody());
        await DecideAsync(world.Fund, id);
        return id;
    }

    private static (PricingErrorStatus, DateOnly?) State(PricingError error) => (error.Status, error.AppliedDay);

    [Test]
    public async Task TheExample_IsAppliedInTheDealingStepOfTheNextPricingDay()
    {
        var world = await PricingErrorWorld.CreateAsync();
        await world.RunAsync(June(20));
        var id = await ApprovedAsync(world);
        (await PricingErrorDb.PostedAsync(id)).ShouldBeEmpty();
        var money = await CustodialHttp.CashBalanceAsync(world.Admin, world.Taylor.AccountId);
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        var run = await world.RunAsync(June(21));

        (run.PricingErrorsApplied, run.FundsProcessed, run.FundsFailed, run.InstructionsDealt).ShouldBe((1, 1, 0, 0));
        (await FundChargeHttp.GetAsync(world.Admin, $"/valuation-runs/{run.PublicId}")).GetProperty("pricingErrorsApplied").GetInt32().ShouldBe(1);
        var error = await PricingErrorDb.FindAsync(id);
        (error.Status, error.AppliedDay, error.ValuationRunId, error.FirmPaymentStatus)
            .ShouldBe((PricingErrorStatus.Applied, June(21), run.Id, FirmPaymentStatus.AwaitingReceipt));
        error.AppliedAt!.Value.ShouldBeGreaterThan(before);

        // Nothing for Riley, whose loss is below the least compensation, nor for those who got too much.
        var posted = await PricingErrorDb.PostedAsync(id);
        posted.Select(row => (row.Type, row.SourceKind, row.Memo, row.CreatedBy)).ShouldBe([
            (TransactionType.UnitIssue, TransactionSourceKind.PricingErrorCompensation, "Pricing error compensation", "system"),
            (TransactionType.UnitCompensation, TransactionSourceKind.PricingErrorCompensation, "Pricing error compensation", "system")
        ]);
        error.Lines.Count(line => line.Remedy is null).ShouldBe(3);

        // R27: Sam gets units at no cost, and a line of the register that is dated on the pricing day.
        var sam = await PricingErrorDb.LineAsync(id, world.Sam.AccountId);
        (sam.Remedy, sam.TransactionId, posted[0].SourcePublicId).ShouldBe((CompensationRemedy.Units, posted[0].Id, sam.PublicId));
        sam.AppliedAt.ShouldBe(posted[0].BookedAt);
        posted[0].BookedAt.ShouldBeGreaterThan(before);
        posted[0].CashLegs.ShouldBeEmpty();
        var units = posted[0].SecurityLegs.ShouldHaveSingleItem();
        (units.AccountId, units.Quantity).ShouldBe((sam.AccountId, 88.7397m));
        var price = (await FundUnitDb.PricesAsync(world.FundId))[^1];
        var detail = posted[0].UnitDealingDetail!;
        (price.Date, detail.PricingDay, detail.UnitPrice, detail.Units).ShouldBe((June(21), June(21), price.Price!.Value, 88.7397m));
        var registered = (await DealingDb.LinesAsync(world.FundId))[^1];
        (registered.Id, registered.Date, registered.SignedUnits, registered.Reason, registered.PricingErrorCompensationLineId, registered.TransactionId)
            .ShouldBe((sam.UnitRegisterLineId!.Value, June(21), 88.7397m, UnitRegisterLineReason.PricingErrorCompensation, sam.Id, posted[0].Id));
        var holding = (await DealingDb.HoldingAsync(world.Sam.AccountId))!;
        (holding.Quantity, holding.CostAmount).ShouldBe((18_173.5574m, 20_000m));

        // R28: Taylor holds none any more, and gets money.
        var taylor = await PricingErrorDb.LineAsync(id, world.Taylor.AccountId);
        (taylor.Remedy, taylor.TransactionId, taylor.UnitRegisterLineId, posted[1].SourcePublicId)
            .ShouldBe((CompensationRemedy.Payment, posted[1].Id, null, taylor.PublicId));
        posted[1].SecurityLegs.ShouldBeEmpty();
        var leg = posted[1].CashLegs.ShouldHaveSingleItem();
        (leg.Role, leg.Amount, leg.Currency.Trim()).ShouldBe((CashLegRole.Principal, 14.65m, "NZD"));
        (await CustodialHttp.CashBalanceAsync(world.Admin, world.Taylor.AccountId)).ShouldBe(money + 14.65m);

        await ShouldReadAsAppliedAsync(world, id, posted);

        // The units count in the price of the next pricing day, the register agrees, and nothing is applied twice.
        var again = await world.RunAsync(June(22));
        (again.PricingErrorsApplied, again.FundsFailed).ShouldBe((0, 0));
        var next = (await FundUnitDb.PricesAsync(world.FundId))[^1];
        (next.Date, next.Status, next.UnitsOnIssue).ShouldBe((June(22), UnitPriceStatus.Published, 975_133.0805m));
        (await PricingErrorDb.PostedAsync(id)).Count.ShouldBe(2);
    }

    private static async Task ShouldReadAsAppliedAsync(PricingErrorWorld world, Guid id, List<Transaction> posted)
    {
        var item = await ItemAsync(world.Admin, world.FundId, id);
        (FundHttp.Text(item, "status"), Flag(item, "settled"), FundHttp.Text(item, "appliedDay"), FundHttp.Text(item.GetProperty("firmPayment"), "status"))
            .ShouldBe(("Applied", false, "2021-06-21", "AwaitingReceipt"));
        item.GetProperty("allowed").GetArrayLength().ShouldBe(0);
        var totals = item.GetProperty("totals");
        (Number(totals, "unitsIssued"), Number(totals, "amountPaid"), Number(totals, "amountOutsidePlatform")).ShouldBe((88.7397m, 14.65m, 0m));
        var lines = await LinesAsync(world.Admin, world.FundId, id);
        lines.Select(line => (FundHttp.Text(line, "customerName"), FundHttp.Text(line, "remedy"), FundHttp.Text(line, "expectedRemedy"))).ShouldBe([
            ("Casey Wong", null, null), ("Jordan Lee", null, null), ("Riley Chen", null, null), ("Sam Patel", "Units", null), ("Taylor Reid", "Payment", null)
        ]);
        lines.Skip(3).Select(line => line.GetProperty("transactionId").GetGuid()).ShouldBe(posted.Select(row => row.PublicId));
        (await LinesAsync(world.Admin, world.FundId, id, "?remedy=payment")).ShouldHaveSingleItem().GetProperty("accountId").GetGuid().ShouldBe(world.Taylor.AccountId);
    }

    /// <summary>R26: the remedy is that of the moment the error is applied. The instructions of the day come first.</summary>
    [Test]
    public async Task AnAccountThatLeftTheFund_GetsMoney_AndAClosedOneIsPaidOutsideThePlatform()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var id = await ApprovedAsync(world);
        FundHttp.Text((await LinesAsync(world.Admin, world.FundId, id))[3], "expectedRemedy").ShouldBe("Units");
        await DealingDb.RedeemAsync(world.FundId, world.Sam.AccountId, RedemptionForm.All, null, June(18));
        await PricingErrorDb.CloseAsync(world.Taylor.AccountId);
        FundHttp.Text((await LinesAsync(world.Admin, world.FundId, id))[4], "expectedRemedy").ShouldBe("OutsidePlatform");

        var run = await world.RunAsync(June(18));

        (run.PricingErrorsApplied, run.InstructionsDealt, run.FundsFailed).ShouldBe((1, 1, 0));
        var sam = await PricingErrorDb.LineAsync(id, world.Sam.AccountId);
        var posted = (await PricingErrorDb.PostedAsync(id)).ShouldHaveSingleItem();
        (sam.Remedy, posted.Type, posted.Id, posted.CashLegs.Single().Amount)
            .ShouldBe((CompensationRemedy.Payment, TransactionType.UnitCompensation, sam.TransactionId!.Value, 97.66m));
        var taylor = await PricingErrorDb.LineAsync(id, world.Taylor.AccountId);
        (taylor.Remedy, taylor.TransactionId, taylor.AppliedAt is null).ShouldBe((CompensationRemedy.OutsidePlatform, null, false));
        var totals = (await ItemAsync(world.Admin, world.FundId, id)).GetProperty("totals");
        (Number(totals, "unitsIssued"), Number(totals, "amountPaid"), Number(totals, "amountOutsidePlatform")).ShouldBe((0m, 97.66m, 14.65m));
    }

    /// <summary>R25: behind a held price, and past a day that has none.</summary>
    [Test]
    public async Task AnApprovedError_WaitsForAPricingDayThatIsPublished()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var id = await ApprovedAsync(world);
        var draft = await RecordAsync(world.Admin, world.FundId, Body(null, (June(10), 1_000_000m)));
        await world.ChangeAsync(June(18), 200_000m);

        (await world.RunAsync(June(18))).PricingErrorsApplied.ShouldBe(0);
        (await FundUnitDb.PricesAsync(world.FundId))[^1].Status.ShouldBe(UnitPriceStatus.Held);
        State(await PricingErrorDb.FindAsync(id)).ShouldBe((PricingErrorStatus.Approved, null));

        (await FundUnitHttp.DecideAsync(world.Admin, world.FundId, June(18), "pass", new { reason = "The value is wrong." })).IsSuccessStatusCode.ShouldBeTrue();
        (await world.RunAsync(June(18))).PricingErrorsApplied.ShouldBe(0);
        (await DealingDb.ThroughAsync(world.FundId)).Dealt.ShouldBe(June(18));
        State(await PricingErrorDb.FindAsync(id)).ShouldBe((PricingErrorStatus.Approved, null));

        await world.ChangeAsync(June(19), -200_000m);
        (await world.RunAsync(June(21))).PricingErrorsApplied.ShouldBe(1);
        State(await PricingErrorDb.FindAsync(id)).ShouldBe((PricingErrorStatus.Applied, June(21)));
        State(await PricingErrorDb.FindAsync(draft)).ShouldBe((PricingErrorStatus.Draft, null));
    }

    /// <summary>R31: what was applied stays, the fund stops at the day, and the next run goes on at the line.</summary>
    [Test]
    public async Task ALineThatFails_StopsTheFund_AndTheNextRunGoesOnThere()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var id = await ApprovedAsync(world);
        var taylor = await PricingErrorDb.LineAsync(id, world.Taylor.AccountId);

        var failed = await PricingErrorDb.RunFailingAsync(world.Fund.Tenant.Id, June(21), taylor.PublicId);

        (failed.FundsFailed, failed.PricingErrorsApplied).ShouldBe((1, 0));
        (await DealingDb.ThroughAsync(world.FundId)).ShouldBe((June(18), June(18), June(17)));
        State(await PricingErrorDb.FindAsync(id)).ShouldBe((PricingErrorStatus.Approved, null));
        var issued = (await PricingErrorDb.PostedAsync(id)).ShouldHaveSingleItem();
        (await PricingErrorDb.LineAsync(id, world.Sam.AccountId)).TransactionId.ShouldBe(issued.Id);
        (await PricingErrorDb.LineAsync(id, world.Taylor.AccountId)).Remedy.ShouldBeNull();

        var next = await world.RunAsync(June(18));

        (next.FundsFailed, next.PricingErrorsApplied).ShouldBe((0, 1));
        State(await PricingErrorDb.FindAsync(id)).ShouldBe((PricingErrorStatus.Applied, June(18)));
        (await PricingErrorDb.PostedAsync(id)).Select(row => row.Type).ShouldBe([TransactionType.UnitIssue, TransactionType.UnitCompensation]);
    }

    /// <summary>R25, R27: every approved error in one step, one with no line to apply among them. The units keep the decimals of the
    /// error under settings that have fewer.</summary>
    [Test]
    public async Task TwoErrors_AreAppliedInOneStep_AlsoWhenTheSettingsHaveFewerDecimalsNow()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var first = await ApprovedAsync(world, Body(null, (June(8), 1_102_160.00m)));
        var second = await ApprovedAsync(world, Body(null, (June(9), 1_121_550.00m)));
        var settings = await FundUnitHttp.AddSettingsAsync(
            world.Admin, world.FundId, DateOnly.FromDateTime(DateTime.UtcNow).AddDays(30), new { unitDecimals = 2 });
        await FundUnitDb.SetEffectiveFromAsync(settings, June(18));

        (await world.RunAsync(June(18))).PricingErrorsApplied.ShouldBe(2);

        (await PricingErrorDb.PostedAsync(first)).Count.ShouldBe(2);
        (await PricingErrorDb.PostedAsync(second)).ShouldBeEmpty();
        State(await PricingErrorDb.FindAsync(second)).ShouldBe((PricingErrorStatus.Applied, June(18)));
        (await DealingDb.LinesAsync(world.FundId))[^1].SignedUnits.ShouldBe(88.7397m);
    }

    /// <summary>R26, R29: an account that is being closed takes no posting. The firm pays by itself, and one person records
    /// it.</summary>
    [Test]
    public async Task APaymentOutsideThePlatform_IsRecordedOnce()
    {
        var (world, id) = await ClosingAsync();
        var line = (await LinesAsync(world.Admin, world.FundId, id, "?position=Disadvantaged")).ShouldHaveSingleItem();
        (FundHttp.Text(line, "remedy"), Number(line, "amount"), line.GetProperty("paidOutside").ValueKind).ShouldBe(("OutsidePlatform", 10.00m, JsonValueKind.Null));
        (await PricingErrorDb.PostedAsync(id)).ShouldBeEmpty();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var applied = (await PricingErrorDb.FindAsync(id)).AppliedDay!.Value;
        var body = new Dictionary<string, object?>
        {
            ["paidOn"] = applied, ["note"] = " Cheque 1043, sent by post. ", ["rowVersion"] = FundHttp.Text(line, "rowVersion")
        };
        Task<HttpResponseMessage> RecordAs(string? token, object? with = null, Guid? fundId = null, Guid? lineId = null) => TenantHttp.Send(
            HttpMethod.Post, Path(fundId ?? world.FundId, id, $"compensation-lines/{lineId ?? line.GetProperty("id").GetGuid()}/record-payment"), token,
            FundUnitHttp.With(new Dictionary<string, object?>(body), with));

        const string day = "PaidOn must be on or after the day the error was applied and not after today (UTC).";
        await FundHttp.ShouldRefuseAsync(await RecordAs(world.Admin, new { paidOn = applied.AddDays(-1) }), "PaidOn", day);
        await FundHttp.ShouldRefuseAsync(await RecordAs(world.Admin, new { paidOn = today.AddDays(1) }), "PaidOn", day);
        foreach (var note in new[] { null, " ", new string('n', 501) })
        {
            await FundHttp.ShouldRefuseAsync(await RecordAs(world.Admin, new { note }), "Note", "Note must be 1 to 500 characters.");
        }

        (await CustodialHttp.ErrorsAsync(await RecordAs(world.Admin, new { paidOn = (DateOnly?)null, rowVersion = (string?)null })))
            .Keys.ShouldBe(["PaidOn", "RowVersion"], ignoreOrder: true);
        (await RecordAs(world.Admin, new { rowVersion = DealingHttp.StaleRowVersion })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await FundHttp.ShouldRefuseAsync(await RecordAs(world.Admin, new { tenantId = Guid.NewGuid() }), "TenantId", "TenantId cannot be set.");
        (await RecordAs(null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        foreach (var token in new[] { world.Fund.Officer, world.Fund.System, world.Fund.Adviser, world.Fund.Customer })
        {
            (await RecordAs(token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await RecordAs(world.Admin, lineId: Guid.NewGuid())).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await RecordAs((await FundWorld.ForAsync("South Co", "south-co")).Admin)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        (await RecordAs(world.Admin)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var recorded = (await LinesAsync(world.Admin, world.FundId, id, "?position=Disadvantaged")).ShouldHaveSingleItem();
        var paid = recorded.GetProperty("paidOutside");
        Fields(paid).ShouldBe(["paidOn", "note", "by", "at"]);
        (FundHttp.Text(paid, "paidOn"), FundHttp.Text(paid, "note"), FundHttp.Text(paid.GetProperty("by"), "name"))
            .ShouldBe((Text(applied), "Cheque 1043, sent by post.", "Tess Admin"));
        await FundHttp.ShouldRefuseAsync(
            await RecordAs(world.Admin, new { rowVersion = FundHttp.Text(recorded, "rowVersion") }), "", "This payment is already recorded.");
        (await PricingErrorDb.PostedAsync(id)).ShouldBeEmpty();
    }

    [Test]
    public async Task ALineThatThePlatformPays_IsNotRecordedAsPaidOutside()
    {
        var world = await PricingErrorWorld.CreateAsync();
        var id = await ApprovedAsync(world);
        await world.RunAsync(June(18));
        var line = (await LinesAsync(world.Admin, world.FundId, id, "?remedy=Payment")).ShouldHaveSingleItem();

        var response = await TenantHttp.Send(
            HttpMethod.Post, Path(world.FundId, id, $"compensation-lines/{line.GetProperty("id").GetGuid()}/record-payment"), world.Admin,
            new { paidOn = June(18), note = "Cheque", rowVersion = FundHttp.Text(line, "rowVersion") });

        await FundHttp.ShouldRefuseAsync(response, "", "This line is not paid outside the platform.");
    }

    /// <summary>The closure of the account of <see cref="FormerHolderWorld"/> is in progress when the error is applied.</summary>
    private static async Task<(DealingWorld World, Guid ErrorId)> ClosingAsync()
    {
        var (world, id) = await FormerHolderWorld.CreateAsync();
        var payee = await CustodialHttp.VerifiedPayeeAsync(world.CashId);
        (await TransactionHttp.Send(
                HttpMethod.Post, $"/accounts/{world.CashId}/closures", world.Adviser,
                new Dictionary<string, object?> { ["nominatedBankAccountId"] = payee, ["memo"] = "Customer is leaving" }, Guid.NewGuid()))
            .StatusCode.ShouldBe(HttpStatusCode.Created);
        (await world.Units.RunAsync(4)).PricingErrorsApplied.ShouldBe(1);
        return (world, id);
    }
}
