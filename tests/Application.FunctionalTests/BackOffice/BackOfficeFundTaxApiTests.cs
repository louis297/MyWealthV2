extern alias BackOfficeHost;

using System.Net;
using BackOfficeHost::MyWealthV2.BackOffice;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

/// <summary>The calls about the pricing errors, the tax and the limits of a managed fund (docs/backoffice/back-office-fund-tax.md).</summary>
public partial class BackOfficeApiTests
{
    /// <summary>BO-T1, BO-T2: the members of <c>ValuationRunDto</c> that MF7 to MF12 added. A run without them counts 0.</summary>
    [Test]
    public async Task ValuationRuns_CarryTheCountsOfThePricingErrorsTheTaxAndTheLimits()
    {
        const string before =
            """{"id":"acacacac-0000-0000-0000-0000000000f3","throughDate":"2028-04-05","trigger":"Scheduled","accountsProcessed":5,"accountsFailed":0,"daysValued":5,"daysIncomplete":0""";
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"items":[{{before}},"pricingErrorsApplied":21,"fundIncomeDays":22,"fundIncomeDaysIncomplete":23,"fundsIncomeWaiting":24,"fundAttributionDays":25,"fundTaxQuartersWorkedOut":26,"fundTaxQuartersHeld":27,"fundTaxLinesApplied":28,"fundLimitChecks":29,"fundLimitBreachesOpened":30,"fundLimitBreachesEnded":31},{{before}}}],"page":1,"pageSize":10,"totalCount":2}
            """);

        var runs = await Create(api).ListValuationRunsAsync(TenantId);

        Calls(api).ShouldBe([$"GET /valuation-runs?tenantId={TenantId}&pageSize=10"]);
        int[] Counts(ValuationRunItem run) =>
        [
            run.PricingErrorsApplied, run.FundIncomeDays, run.FundIncomeDaysIncomplete, run.FundsIncomeWaiting, run.FundAttributionDays,
            run.FundTaxQuartersWorkedOut, run.FundTaxQuartersHeld, run.FundTaxLinesApplied, run.FundLimitChecks, run.FundLimitBreachesOpened,
            run.FundLimitBreachesEnded
        ];
        Counts(runs[0]).ShouldBe([21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31]);
        Counts(runs[1]).ShouldAllBe(count => count == 0);
    }

    /// <summary>BO-T4: the members of <c>ManagedFundDto</c> that MF7 to MF12 added, and a fund for which they are <c>null</c>.</summary>
    [Test]
    public async Task ManagedFund_CarriesHowFarItsStepsHaveCome()
    {
        const string rowVersion = "\"rowVersion\"";
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, ManagedFundJson(unit: true)
            .Replace("\"waitingInstructions\":2", "\"waitingInstructions\":2,\"openPricingErrors\":4")
            .Replace(rowVersion,
                """ "multiRatePieFrom":"2027-04-01","multiRatePieTo":"2028-06-30","incomeThrough":"2028-03-31","attributedThrough":"2028-03-30","openFundTaxQuarters":2,"targetInvestmentMix":null,"latestFundUpdate":"2027-12-31","limitsCheckedThrough":"2028-04-04","openLimitBreaches":3,"unassessedLimitBreaches":1,"rowVersion" """));
        api.Enqueue(HttpStatusCode.OK, ManagedFundJson(unit: false).Replace(rowVersion,
            """ "multiRatePieFrom":null,"multiRatePieTo":null,"incomeThrough":null,"attributedThrough":null,"openFundTaxQuarters":0,"latestFundUpdate":null,"limitsCheckedThrough":null,"openLimitBreaches":0,"unassessedLimitBreaches":0,"rowVersion" """));
        var platform = Create(api);

        var fund = await platform.GetManagedFundAsync(ManagedFundId);
        var bare = await platform.GetManagedFundAsync(ManagedFundId);

        fund.Unit.ShouldNotBeNull().OpenPricingErrors.ShouldBe(4);
        (fund.MultiRatePieFrom, fund.MultiRatePieTo).ShouldBe((new DateOnly(2027, 4, 1), new DateOnly(2028, 6, 30)));
        (fund.IncomeThrough, fund.AttributedThrough, fund.OpenFundTaxQuarters).ShouldBe((new DateOnly(2028, 3, 31), new DateOnly(2028, 3, 30), 2));
        (fund.LatestFundUpdate, fund.LimitsCheckedThrough).ShouldBe((new DateOnly(2027, 12, 31), new DateOnly(2028, 4, 4)));
        (fund.OpenLimitBreaches, fund.UnassessedLimitBreaches).ShouldBe((3, 1));
        (bare.MultiRatePieFrom, bare.IncomeThrough, bare.AttributedThrough, bare.LatestFundUpdate, bare.LimitsCheckedThrough)
            .ShouldBe((null, null, null, null, null));
    }

    /// <summary>BO-T5, BO-T9: the members of <c>FundTaxSettingsDto</c>. The Back Office keeps three, and the IRD number is not one.</summary>
    [Test]
    public async Task FundTaxSettings_AreReadByTheIdOfTheFund_WithoutItsIrdNumber()
    {
        var instrument = Guid.Parse("33333333-3333-3333-3333-333333333333");
        var api = new ScriptedHandler();
        api.Enqueue(HttpStatusCode.OK, $$"""
            {"id":"{{ReportId}}","multiRatePieFrom":"2027-04-01","state":"InEffect","attributionPeriod":"Day","calculationOption":"Quarterly","incomeThrough":"2028-03-31","attributedThrough":"2028-03-31",
             "waitingFor":{"date":"2028-04-01","instruments":[{"instrumentId":"{{instrument}}","symbol":"CBA","name":"Commonwealth Bank of Australia"}]},
             "statedBy":{"id":"{{PersonId}}","name":"Alex"},"statedAt":"2027-03-20T00:00:00+00:00","multiRatePieTo":null,"lastDayStatedBy":null,"lastDayStatedAt":null,"ended":true,"irdNumber":"049091850","rowVersion":"rv1"}
            """);

        var settings = await Create(api).GetFundTaxSettingsAsync(ManagedFundId);

        Calls(api).ShouldBe([$"GET /managed-funds/{ManagedFundId}/tax-settings"]);
        (settings.State, settings.Ended).ShouldBe(("InEffect", true));
        var waiting = settings.WaitingFor.ShouldNotBeNull();
        waiting.Date.ShouldBe(new DateOnly(2028, 4, 1));
        waiting.Instruments.ShouldHaveSingleItem().ShouldBe(new FundIncomeInstrumentItem(instrument, "CBA", "Commonwealth Bank of Australia"));
        typeof(FundTaxSettingsItem).GetProperties().Select(property => property.Name).ShouldBe(["State", "Ended", "WaitingFor"]);
    }

    /// <summary>BO-T7: a fund with no tax settings, and a failure, each with its status and its body.</summary>
    [Test]
    public async Task FundTaxSettings_ThatAreRefused_CarryTheStatusAndTheBody()
    {
        foreach (var status in new[] { HttpStatusCode.NotFound, HttpStatusCode.InternalServerError })
        {
            var api = new ScriptedHandler();
            api.Enqueue(status, """{"title":"The sentence of the server."}""");

            var refusal = await Should.ThrowAsync<PlatformApiException>(() => Create(api).GetFundTaxSettingsAsync(ManagedFundId));

            refusal.Status.ShouldBe((int)status);
            refusal.Message.ShouldContain("The sentence of the server.");
        }
    }
}
