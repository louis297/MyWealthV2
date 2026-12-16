using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Compliance-role R14, R16: reserved compliance on a Tenant and the guard of reserving.</summary>
public class TenantComplianceTests
{
    [Test]
    public void ANewTenant_DoesNotReserveCompliance()
    {
        Firm().ComplianceReserved.ShouldBeFalse();
    }

    [Test]
    public void Reserve_WithAnActiveOfficer_IsTaken()
    {
        var tenant = Firm();

        tenant.ReserveCompliance(hasActiveOfficer: true);

        tenant.ComplianceReserved.ShouldBeTrue();
    }

    [Test]
    public void Reserve_WithoutAnActiveOfficer_IsRefused()
    {
        var tenant = Firm();

        Should.Throw<DomainException>(() => tenant.ReserveCompliance(hasActiveOfficer: false))
            .Message.ShouldBe("Compliance can be reserved once the tenant has an active compliance officer.");
        tenant.ComplianceReserved.ShouldBeFalse();
    }

    [Test]
    public void Release_IsAlwaysTaken()
    {
        var tenant = Firm();
        tenant.ReleaseCompliance();
        tenant.ComplianceReserved.ShouldBeFalse();

        tenant.ReserveCompliance(hasActiveOfficer: true);
        tenant.ReleaseCompliance();

        tenant.ComplianceReserved.ShouldBeFalse();
    }

    private static Tenant Firm() => Tenant.Create("North Advisory", "north-advisory", Currency.Create("NZD", "New Zealand Dollar", 2));
}
