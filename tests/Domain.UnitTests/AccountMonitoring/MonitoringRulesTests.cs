using MyWealthV2.Domain.AccountMonitoring;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.AccountMonitoring;

/// <summary>Account-monitoring R10 to R13: the arithmetic of the monitoring rules.</summary>
public class MonitoringRulesTests
{
    private static readonly DateOnly RequestedOn = new(2027, 3, 4);

    [TestCase(0, true)]
    [TestCase(1, true)]
    [TestCase(6, true)]
    [TestCase(7, false)]
    [TestCase(30, false)]
    public void NewPayee_ABankAccountVerifiedFewerDaysBeforeThanTheLine_RaisesTheRule(int daysBefore, bool raises)
    {
        MonitoringRules.NewPayee(RequestedOn, RequestedOn.AddDays(-daysBefore), 7).ShouldBe(raises);
    }

    [Test]
    public void NewPayee_ADayIsAUtcDay_SoTheDayBeforeIsOneDayWhateverTheHour()
    {
        MonitoringRules.NewPayee(new DateOnly(2027, 3, 4), new DateOnly(2027, 3, 3), 1).ShouldBeFalse();
        MonitoringRules.NewPayee(new DateOnly(2027, 3, 4), new DateOnly(2027, 3, 3), 2).ShouldBeTrue();
    }
}
