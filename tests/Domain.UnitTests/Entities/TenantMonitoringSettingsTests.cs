using MyWealthV2.Domain.AccountMonitoring;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Account-monitoring R30, R32: the monitoring settings of a Tenant.</summary>
public class TenantMonitoringSettingsTests
{
    private static readonly MonitoringRule[] FiveRules =
    [
        MonitoringRule.PayerName, MonitoringRule.ExpectedDeposits, MonitoringRule.InAndOut, MonitoringRule.NewPayee,
        MonitoringRule.OwnerChange
    ];

    private static Tenant NewTenant() => Tenant.Create("Acme", "acme", Currency.Create("NZD", "New Zealand dollar", 2));

    private static MonitoringSettings Settings(
        IReadOnlyCollection<MonitoringRule>? rules = null,
        BandNumbers? percent = null,
        BandNumbers? inAndOutDays = null,
        int inAndOutPercent = 50,
        BandNumbers? newPayeeDays = null) =>
        MonitoringSettings.Create(
            rules ?? FiveRules,
            percent ?? new BandNumbers(200, 150, 100),
            inAndOutDays ?? new BandNumbers(7, 14, 30),
            inAndOutPercent,
            newPayeeDays ?? new BandNumbers(7, 14, 30));

    [Test]
    public void ANewTenant_RunsTheFiveRules_WithTheStartingNumbers()
    {
        var monitoring = NewTenant().Monitoring;

        monitoring.Rules.ShouldBe(FiveRules);
        monitoring.ExpectedDepositsPercent.ShouldBe(new BandNumbers(200, 150, 100));
        monitoring.InAndOutDays.ShouldBe(new BandNumbers(7, 14, 30));
        monitoring.InAndOutPercent.ShouldBe(50);
        monitoring.NewPayeeDays.ShouldBe(new BandNumbers(7, 14, 30));
        monitoring.ShouldBe(MonitoringSettings.Starting);
    }

    private static IEnumerable<TestCaseData> ListsOfRules()
    {
        yield return new TestCaseData(new MonitoringRule[] { }).SetName("NoRule");
        yield return new TestCaseData(new[] { MonitoringRule.PayerName }).SetName("ThePayerName");
        yield return new TestCaseData(new[] { MonitoringRule.OwnerChange, MonitoringRule.InAndOut }).SetName("TwoInAnotherOrder");
        yield return new TestCaseData(new[]
        {
            MonitoringRule.NewPayee, MonitoringRule.OwnerChange, MonitoringRule.PayerName, MonitoringRule.ExpectedDeposits,
            MonitoringRule.InAndOut
        }).SetName("AllFiveInAnotherOrder");
    }

    [TestCaseSource(nameof(ListsOfRules))]
    public void EachListOfRules_IsKept_InTheOrderOfTheRules(MonitoringRule[] rules)
    {
        var tenant = NewTenant();

        tenant.SetMonitoring(Settings(rules));

        tenant.Monitoring.Rules.ShouldBe(rules.Order().ToList());
        foreach (var rule in FiveRules)
        {
            tenant.Monitoring.Runs(rule).ShouldBe(rules.Contains(rule));
        }
    }

    [Test]
    public void TheSettingsOfATenant_AreReplacedTogether()
    {
        var tenant = NewTenant();

        tenant.SetMonitoring(Settings([MonitoringRule.NewPayee], new BandNumbers(1000, 500, 100), new BandNumbers(90, 1, 2), 100,
            new BandNumbers(1, 90, 3)));
        tenant.SetMonitoring(Settings([MonitoringRule.InAndOut], inAndOutPercent: 1));

        tenant.Monitoring.Rules.ShouldBe([MonitoringRule.InAndOut]);
        tenant.Monitoring.ExpectedDepositsPercent.ShouldBe(new BandNumbers(200, 150, 100));
        tenant.Monitoring.InAndOutPercent.ShouldBe(1);
    }

    [Test]
    public void ARuleNamedTwice_IsRefused()
    {
        Should.Throw<DomainException>(() => Settings([MonitoringRule.PayerName, MonitoringRule.PayerName]))
            .Message.ShouldBe(MonitoringSettings.ShapeMessage);
    }

    [Test]
    public void TheRuleOfAPerson_IsNotARuleTheCheckRuns()
    {
        Should.Throw<DomainException>(() => Settings([MonitoringRule.RaisedByPerson]))
            .Message.ShouldBe(MonitoringSettings.ShapeMessage);
    }

    [TestCase(100)]
    [TestCase(1000)]
    public void APercentOfTheExpectedDeposits_AtItsBounds_IsKept(int percent)
    {
        Settings(percent: new BandNumbers(percent, percent, percent)).ExpectedDepositsPercent.Low.ShouldBe(percent);
    }

    [TestCase(99)]
    [TestCase(1001)]
    public void APercentOfTheExpectedDeposits_OutsideItsBounds_IsRefused(int percent)
    {
        Should.Throw<DomainException>(() => Settings(percent: new BandNumbers(200, percent, 100)))
            .Message.ShouldBe(MonitoringSettings.ShapeMessage);
    }

    [TestCase(1)]
    [TestCase(90)]
    public void DaysAtTheirBounds_AreKept(int days)
    {
        var settings = Settings(inAndOutDays: new BandNumbers(days, days, days), newPayeeDays: new BandNumbers(days, days, days));

        settings.InAndOutDays.High.ShouldBe(days);
        settings.NewPayeeDays.Medium.ShouldBe(days);
    }

    [TestCase(0)]
    [TestCase(91)]
    public void DaysOfInAndOut_OutsideTheirBounds_AreRefused(int days)
    {
        Should.Throw<DomainException>(() => Settings(inAndOutDays: new BandNumbers(7, 14, days)))
            .Message.ShouldBe(MonitoringSettings.ShapeMessage);
    }

    [TestCase(0)]
    [TestCase(91)]
    public void DaysOfNewPayee_OutsideTheirBounds_AreRefused(int days)
    {
        Should.Throw<DomainException>(() => Settings(newPayeeDays: new BandNumbers(days, 14, 30)))
            .Message.ShouldBe(MonitoringSettings.ShapeMessage);
    }

    [TestCase(1)]
    [TestCase(100)]
    public void ThePercentOfInAndOut_AtItsBounds_IsKept(int percent)
    {
        Settings(inAndOutPercent: percent).InAndOutPercent.ShouldBe(percent);
    }

    [TestCase(0)]
    [TestCase(101)]
    public void ThePercentOfInAndOut_OutsideItsBounds_IsRefused(int percent)
    {
        Should.Throw<DomainException>(() => Settings(inAndOutPercent: percent)).Message.ShouldBe(MonitoringSettings.ShapeMessage);
    }

    [TestCase(RiskBand.Low, 200, 7, 7)]
    [TestCase(RiskBand.Medium, 150, 14, 14)]
    [TestCase(RiskBand.High, 100, 30, 30)]
    public void TheNumbersOfEachBand_AreThoseOfItsBand(RiskBand band, int percent, int inAndOutDays, int newPayeeDays)
    {
        var settings = MonitoringSettings.Starting;

        settings.ExpectedDepositsPercent.For(band).ShouldBe(percent);
        settings.InAndOutDays.For(band).ShouldBe(inAndOutDays);
        settings.NewPayeeDays.For(band).ShouldBe(newPayeeDays);
    }
}
