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
}
