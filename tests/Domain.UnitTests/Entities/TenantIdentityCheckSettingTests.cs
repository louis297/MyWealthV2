using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Exceptions;
using MyWealthV2.Domain.ValueObjects;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Due-diligence-identity-checks R6: the identity check setting of a Tenant.</summary>
public class TenantIdentityCheckSettingTests
{
    private static Tenant NewTenant() => Tenant.Create("Acme", "acme", Currency.Create("NZD", "New Zealand dollar", 2));

    [Test]
    public void ANewTenant_HasNoConnection()
    {
        NewTenant().IdentityCheckConnection.ShouldBeNull();
    }

    [Test]
    public void AConnection_IsKept_AndMayBeCleared()
    {
        var tenant = NewTenant();

        tenant.SetIdentityCheckConnection("simulator");
        tenant.IdentityCheckConnection.ShouldBe("simulator");

        tenant.SetIdentityCheckConnection(null);
        tenant.IdentityCheckConnection.ShouldBeNull();
    }

    [TestCase("Simulator")]
    [TestCase("bad name")]
    [TestCase("")]
    public void AConnectionThatIsNotAName_IsRefused(string connection)
    {
        var tenant = NewTenant();
        tenant.SetIdentityCheckConnection("simulator");

        Should.Throw<DomainException>(() => tenant.SetIdentityCheckConnection(connection))
            .Message.ShouldBe(Tenant.IdentityChecksShapeMessage);
        tenant.IdentityCheckConnection.ShouldBe("simulator");
    }
}
