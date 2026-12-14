using MyWealthV2.Domain.DueDiligence;
using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Due-diligence-screening R6: the screening settings of a Tenant.</summary>
public class TenantScreeningSettingsTests
{
    private static Tenant NewTenant() => Tenant.Create("Acme", "acme", Currency.Create("NZD", "New Zealand dollar", 2));

    [Test]
    public void ANewTenant_HasNoConnection_WaitsForAnAnswer_AndRepeatsEvery30Days()
    {
        NewTenant().Screening.ShouldBe(new ScreeningSettings(null, true, 30));
        ScreeningSettings.Starting.ShouldBe(new ScreeningSettings(null, true, 30));
    }

    [TestCase(1)]
    [TestCase(366)]
    [TestCase(null)]
    public void RepeatDays_FromOneTo366_OrNone_IsKept(int? repeatDays)
    {
        var tenant = NewTenant();

        tenant.SetScreening(ScreeningSettings.Create("simulator", false, repeatDays));

        tenant.Screening.ShouldBe(new ScreeningSettings("simulator", false, repeatDays));
    }

    [TestCase(0)]
    [TestCase(367)]
    [TestCase(-1)]
    public void RepeatDays_OutsideItsRange_IsRefused(int repeatDays)
    {
        Should.Throw<DomainException>(() => ScreeningSettings.Create(null, true, repeatDays))
            .Message.ShouldBe(ScreeningSettings.ShapeMessage);
    }

    [TestCase("Simulator")]
    [TestCase("bad name")]
    [TestCase("")]
    public void AConnectionThatIsNotAName_IsRefused(string connection)
    {
        Should.Throw<DomainException>(() => ScreeningSettings.Create(connection, true, 30))
            .Message.ShouldBe(ScreeningSettings.ShapeMessage);
    }

    [Test]
    public void TheSettings_ReplaceAllThree_AndMayClearTheConnection()
    {
        var tenant = NewTenant();
        tenant.SetScreening(ScreeningSettings.Create("simulator", true, 30));

        tenant.SetScreening(ScreeningSettings.Create(null, false, null));

        tenant.Screening.ShouldBe(new ScreeningSettings(null, false, null));
    }
}
