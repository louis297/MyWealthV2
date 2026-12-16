using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Common.Security;

public class ClientRoleAllowListTests
{
    [TestCase(UserRole.SystemAdmin, false)]
    [TestCase(UserRole.TenantAdmin, true)]
    [TestCase(UserRole.Adviser, true)]
    [TestCase(UserRole.Customer, false)]
    [TestCase(UserRole.ComplianceOfficer, true)]
    public void AdviserPortal_AllowsFirmStaffOnly(UserRole role, bool expected)
    {
        ClientRoleAllowList.Allows("adviser-portal", role).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, true)]
    [TestCase(UserRole.TenantAdmin, false)]
    [TestCase(UserRole.Adviser, false)]
    [TestCase(UserRole.Customer, false)]
    public void BackOffice_AllowsSystemAdminOnly(UserRole role, bool expected)
    {
        ClientRoleAllowList.Allows("back-office", role).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, false)]
    [TestCase(UserRole.TenantAdmin, false)]
    [TestCase(UserRole.Adviser, false)]
    [TestCase(UserRole.Customer, true)]
    public void CustomerPortal_AllowsCustomerOnly(UserRole role, bool expected)
    {
        ClientRoleAllowList.Allows("customer-portal", role).ShouldBe(expected);
    }

    // Compliance-role R4: the role signs in on adviser-portal and on no other client.
    [TestCase("back-office")]
    [TestCase("customer-portal")]
    [TestCase("simulator")]
    public void AComplianceOfficer_IsRefusedByEveryOtherClient(string clientId)
    {
        ClientRoleAllowList.Allows(clientId, UserRole.ComplianceOfficer).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("unknown-client")]
    public void UnknownClient_DeniesEveryRole(string? clientId)
    {
        foreach (var role in Enum.GetValues<UserRole>())
        {
            ClientRoleAllowList.Allows(clientId, role).ShouldBeFalse();
        }
    }
}
