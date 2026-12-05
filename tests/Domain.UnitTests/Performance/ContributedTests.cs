using MyWealthV2.Domain.Performance;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Performance;

/// <summary>Performance-report R4: the contributed value of each day, the value at the start plus the money in less the
/// money out up to the day.</summary>
public class ContributedTests
{
    private static DateOnly Jun(int day) => CustomerExample.Jun(day);

    private static DateOnly Jul(int day) => CustomerExample.Jul(day);

    private static DateOnly Apr(int day) => PerformanceExample.Apr(day);

    private static DateOnly May(int day) => PerformanceExample.May(day);

    [Test]
    public void TheCustomerExample_HasTheThreeStepsOfTheSpec()
    {
        var result = CustomerExample.Compute(Jun(15), Jul(5));

        result.Days.Select(day => day.Contributed).ShouldBe(
            Enumerable.Repeat<decimal?>(60_000.00m, 7)
                .Concat(Enumerable.Repeat<decimal?>(63_460.00m, 7))
                .Concat(Enumerable.Repeat<decimal?>(58_460.00m, 7)));
    }

    [Test]
    public void APeriodWithAnOpeningValue_StartsFromIt()
    {
        var result = CustomerExample.Compute(Jul(2), Jul(5));

        result.StartValue.ShouldBe(59_824.00m);
        result.Days.Select(day => day.Contributed).ShouldAllBe(contributed => contributed == 59_824.00m);
    }

    [Test]
    public void WithholdingTaxLowersIt_AndAnAdvisoryFeeDoesNot()
    {
        var result = PerformanceExample.Compute(Apr(3), May(5));

        Contributed(result, Apr(20)).ShouldBe(115_500.00m);
        Contributed(result, Apr(22)).ShouldBe(115_500.00m);
        Contributed(result, Apr(23)).ShouldBe(115_368.00m);
        Contributed(result, May(1)).ShouldBe(115_368.00m);
        Contributed(result, May(2)).ShouldBe(115_368.00m);
    }

    [Test]
    public void ADayWithNoMoney_MakesItNone_FromThatDayOn()
    {
        var flows = CustomerExample.Flows
            .Select(flow => flow.TransactionId == CustomerExample.T5 ? flow with { Amount = null } : flow)
            .ToList();

        var result = CustomerExample.Compute(Jun(15), Jul(5), flows);

        Contributed(result, Jun(21)).ShouldBe(60_000.00m);
        result.Days.Where(day => day.Date >= Jun(22)).ShouldAllBe(day => day.Contributed == null);
    }

    [Test]
    public void NoStartValue_MakesItNoneOnEveryDay()
    {
        var result = CustomerExample.Compute(Jul(1), Jul(5));

        result.StartValue.ShouldBeNull();
        result.Days.Count.ShouldBe(5);
        result.Days.ShouldAllBe(day => day.Contributed == null);
    }

    [TestCase("customer")]
    [TestCase("account")]
    [TestCase("opening")]
    public void OnTheLastDay_TheValueLessTheContributedValue_IsTheGain(string example)
    {
        var result = example switch
        {
            "customer" => CustomerExample.Compute(Jun(15), Jul(5)),
            "account" => PerformanceExample.Compute(Apr(3), May(5)),
            _ => CustomerExample.Compute(Jul(2), Jul(5))
        };

        var last = result.Days[^1];
        last.Contributed.ShouldNotBeNull();
        (last.Value - last.Contributed).ShouldBe(result.Amounts.Gain);
    }

    private static decimal? Contributed(AccountReturn result, DateOnly date) => result.Days.Single(day => day.Date == date).Contributed;
}
