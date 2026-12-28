using System.Net;
using System.Text.Json;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.ManagedFunds;
using MyWealthV2.Domain.Tax;
using static MyWealthV2.Application.FunctionalTests.ManagedFunds.FundTaxWorld;

namespace MyWealthV2.Application.FunctionalTests.ManagedFunds;

/// <summary>Fund tax R13 to R18 (docs/features/fund-tax.md): the valuation run works out the tax of a quarter once every day of it is
/// attributed, and holds it while a day is not complete.</summary>
[Parallelizable]
public class FundTaxQuarterTests : TestBase
{
    private static FundTaxLine LineOf(FundTaxQuarter quarter, TaxHolder holder) =>
        quarter.Lines.Where(line => line.AccountId == holder.Account).ShouldHaveSingleItem();

    private static async Task<FundTaxQuarter> OnlyQuarterAsync(FundTaxWorld world) => (await world.QuartersAsync()).ShouldHaveSingleItem();

    [Test]
    public async Task TheQuarterOfTheExample_IsWorkedOut_LineByLine()
    {
        var world = await FundTaxWorld.CreateAsync();

        var run = await world.RunAsync(Sunday);

        var quarter = await OnlyQuarterAsync(world);
        (quarter.TenantId, quarter.TaxYear, quarter.Quarter, quarter.From, quarter.To)
            .ShouldBe((world.Fund.Tenant.Id, 2022, 3, Wednesday, Friday));
        (quarter.Status, quarter.Complete, quarter.AttributedAmount, quarter.WorkedOutRunId)
            .ShouldBe((FundTaxQuarterStatus.Ready, true, 4_500m, run.Id));
        (quarter.TaxPayable, quarter.AppliedDay, quarter.PaymentStatus).ShouldBe((null, null, FundTaxPaymentStatus.None));
        quarter.CreatedBy.ShouldBe("system");
        world.Holders.Select(holder => LineOf(quarter, holder)).Select(line => (line.AttributedAmount, line.RatePercent, line.RateBasis, line.Tax))
            .ShouldBe(
            [
                (1_830m, 28m, InvestorRateBasis.Notified, 512.40m), (915m, 17.5m, InvestorRateBasis.Notified, 160.13m),
                (549m, 10.5m, InvestorRateBasis.Notified, 57.65m), (366m, 0m, InvestorRateBasis.Notified, 0m),
                (840m, 28m, InvestorRateBasis.NotNotified, 235.20m)
            ]);
        world.Holders.Select(holder => LineOf(quarter, holder))
            .Select(line => (line.ForeignTaxCredits, line.ForeignTaxCreditsUsed, line.ForeignTaxCreditsCarriedForward, line.ImputationCredits,
                line.ImputationCreditsUsed, line.NetTax))
            .ShouldBe(
            [
                (200m, 200m, 0m, 140m, 140m, 172.40m), (100m, 100m, 0m, 70m, 70m, -9.87m), (60m, 57.65m, 2.35m, 42m, 42m, -42m),
                (40m, 0m, 0m, 28m, 0m, 0m), (0m, 0m, 0m, 70m, 70m, 165.20m)
            ]);
        quarter.Lines.ShouldAllBe(line => line.Outcome == null && line.AppliedAt == null);
        quarter.Lines.Where(line => line.InvestorRateNoticeId == null).ShouldHaveSingleItem().AccountId.ShouldBe(world.E.Account);
        LineOf(quarter, world.C).CustomerUserId.ShouldBe(world.C.Customer.Id);
        (run.FundAttributionDays, run.FundTaxQuartersWorkedOut, run.FundTaxQuartersHeld, run.FundsFailed).ShouldBe((5, 1, 0, 0));
    }

    /// <summary>R14: there is no record while a day of the quarter is not attributed, and the quarter is stored once.</summary>
    [Test]
    public async Task TheQuarter_WaitsForItsLastDay_AndIsStoredOnce()
    {
        var world = await FundTaxWorld.LaunchAsync();
        await world.RunAsync(Thursday);
        await FundIncomeDb.StateAsync(world.FundId, Wednesday);

        (await world.RunAsync(Thursday)).FundTaxQuartersWorkedOut.ShouldBe(0);
        (await FundTaxDb.AttributedThroughAsync(world.FundId)).ShouldBe(Thursday);
        (await world.QuartersAsync()).ShouldBeEmpty();

        (await world.RunAsync(Friday)).FundTaxQuartersWorkedOut.ShouldBe(1);
        var stored = await OnlyQuarterAsync(world);
        (await world.RunAsync(Sunday)).FundTaxQuartersWorkedOut.ShouldBe(0);

        (await OnlyQuarterAsync(world)).WorkedOutAt.ShouldBe(stored.WorkedOutAt);
    }

    /// <summary>R13: a fund that has no unit has no pricing day to apply a quarter on. Its quarters follow once the unit is set
    /// up.</summary>
    [Test]
    public async Task AFundWithNoUnit_HasNoQuarter_UntilItHasOne()
    {
        var fund = await FundWorld.ForAsync("North Advisory", "north-advisory", "NZD");
        await FundValuationDb.StartOnAsync(fund.FundId, Tuesday);
        await FundValuationDb.AddAccountAsync(fund.FundId, "NZD", Tuesday, 1_000m);
        await FundIncomeDb.StateAsync(fund.FundId, Wednesday);
        await Valuations.ValuationRunDb.RunAsync(fund.Tenant.Id, Sunday);
        (await FundTaxDb.AttributionsAsync(fund.FundId)).Count.ShouldBe(5);
        (await FundTaxDb.QuartersAsync(fund.FundId)).ShouldBeEmpty();

        await FundUnitHttp.SetUpAsync(fund.Admin, fund.FundId);
        await Valuations.ValuationRunDb.RunAsync(fund.Tenant.Id, Sunday);

        var quarter = (await FundTaxDb.QuartersAsync(fund.FundId)).ShouldHaveSingleItem();
        (quarter.Status, quarter.Lines.Count, quarter.AttributedAmount).ShouldBe((FundTaxQuarterStatus.Ready, 0, 0m));
    }

    /// <summary>R6, R14: the line reads the profile and the notices as they are when the quarter is worked out, and nothing that is
    /// recorded later reaches it.</summary>
    [Test]
    public async Task TheRate_IsThatOfTheLastDay_ReadOnce()
    {
        var world = await FundTaxWorld.CreateAsync();
        await FundTaxDb.NotifyAsync(world.A.Customer, 10.5m, Friday);
        await FundTaxDb.NotifyAsync(world.B.Customer, 28m, Saturday);
        await FundTaxDb.SaveProfileAsync(world.C.Customer, TaxResidency.Overseas);
        await FundTaxDb.SaveProfileAsync(world.D.Customer, irdNumberHeld: false);
        await world.RunAsync(Sunday);
        await FundTaxDb.NotifyAsync(world.A.Customer, 17.5m, Friday);
        await FundTaxDb.SaveProfileAsync(world.C.Customer);

        await world.RunAsync(Sunday);

        var quarter = await OnlyQuarterAsync(world);
        world.Holders.Select(holder => LineOf(quarter, holder)).Select(line => (line.RatePercent, line.RateBasis)).ShouldBe(
        [
            (10.5m, InvestorRateBasis.Notified), (17.5m, InvestorRateBasis.Notified), (28m, InvestorRateBasis.NonResident),
            (28m, InvestorRateBasis.NoIrdNumber), (28m, InvestorRateBasis.NotNotified)
        ]);
    }

    /// <summary>R18: a quarter with a day that is not complete is held, until a TenantAdmin releases it with a reason.</summary>
    [Test]
    public async Task AQuarterWithAnIncompleteDay_IsHeld_AndReleased()
    {
        var world = await FundTaxWorld.CreateAsync(complete: false);
        var run = await world.RunAsync(Sunday);
        (run.FundTaxQuartersWorkedOut, run.FundTaxQuartersHeld).ShouldBe((1, 1));
        var quarter = await OnlyQuarterAsync(world);
        (quarter.Status, quarter.Complete).ShouldBe((FundTaxQuarterStatus.Held, false));
        var item = await FundTaxHttp.QuarterAsync(world.Admin, world.FundId, quarter.PublicId);
        item.GetProperty("incompleteDays").EnumerateArray().Select(day => day.GetString()).ShouldBe(["2021-12-30"]);
        item.GetProperty("release").ValueKind.ShouldBe(JsonValueKind.Null);
        item.GetProperty("allowed").EnumerateArray().Select(step => step.GetString()).ShouldBe(["Release"]);

        var response = await FundTaxHttp.ReleaseAsync(
            world.Admin, world.FundId, quarter.PublicId,
            new { reason = "  The tax adviser has it. ", rowVersion = FundHttp.Text(item, "rowVersion") });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        item = await FundTaxHttp.QuarterAsync(world.Admin, world.FundId, quarter.PublicId);
        (FundHttp.Text(item, "status"), item.GetProperty("complete").GetBoolean()).ShouldBe(("Ready", false));
        item.GetProperty("allowed").GetArrayLength().ShouldBe(0);
        var release = item.GetProperty("release");
        (FundHttp.Text(release, "reason"), FundHttp.Text(release.GetProperty("by"), "name")).ShouldBe(("The tax adviser has it.", "Tess Admin"));
        release.GetProperty("at").GetDateTimeOffset().ShouldBeGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-5));
        (await OnlyQuarterAsync(world)).Lines.ShouldAllBe(line => line.Outcome == null);
    }

    [Test]
    public async Task ARelease_IsRefused_WhenTheQuarterIsNotHeld_OrTheBodyIsNotValid()
    {
        var world = await FundTaxWorld.WorkedOutAsync(complete: false);
        var quarter = await OnlyQuarterAsync(world);
        var rowVersion = Convert.ToBase64String(quarter.RowVersion);

        async Task ShouldBeAsync(object body, HttpStatusCode status, string? field = null, string? message = null)
        {
            var response = await FundTaxHttp.ReleaseAsync(world.Admin, world.FundId, quarter.PublicId, body);
            response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync());
            if (field is not null)
            {
                (await Custody.CustodialHttp.ErrorsAsync(response))[field].ShouldBe([message!]);
            }
        }

        await ShouldBeAsync(new { reason = " ", rowVersion }, HttpStatusCode.BadRequest, "Reason", "Reason must be 1 to 500 characters.");
        await ShouldBeAsync(new { reason = new string('x', 501), rowVersion }, HttpStatusCode.BadRequest, "Reason", "Reason must be 1 to 500 characters.");
        await ShouldBeAsync(new { reason = "Why" }, HttpStatusCode.BadRequest);
        await ShouldBeAsync(new { reason = "Why", rowVersion = "AAAAAAAAAAE=" }, HttpStatusCode.Conflict);
        await ShouldBeAsync(new { reason = "Why", rowVersion }, HttpStatusCode.NoContent);
        await ShouldBeAsync(
            new { reason = "Why", rowVersion = Convert.ToBase64String((await OnlyQuarterAsync(world)).RowVersion) }, HttpStatusCode.BadRequest,
            string.Empty, "This quarter is not held.");
    }

    /// <summary>R26: a failure rolls the quarter back and counts the fund as processed and failed. Its days stay attributed.</summary>
    [Test]
    public async Task AFailure_StoresNoQuarter_AndTheNextRunWorksItOut()
    {
        var world = await FundTaxWorld.CreateAsync();

        var failed = await FundTaxDb.RunFailingAsync(world.Fund.Tenant.Id, Friday, entity => entity is FundTaxQuarter);

        (failed.FundAttributionDays, failed.FundTaxQuartersWorkedOut, failed.FundsProcessed, failed.FundsFailed).ShouldBe((3, 0, 1, 1));
        (await world.QuartersAsync()).ShouldBeEmpty();
        var next = await world.RunAsync(Friday);
        (next.FundTaxQuartersWorkedOut, next.FundsFailed).ShouldBe((1, 0));
    }
}
