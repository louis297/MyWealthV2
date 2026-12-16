using MyWealthV2.Domain.Entities;
using MyWealthV2.Domain.Enums;
using MyWealthV2.Domain.Exceptions;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Domain.UnitTests.Entities;

/// <summary>Compliance-role R2: the role <c>ComplianceOfficer</c>, a person of one Tenant with no Adviser.</summary>
public class UserComplianceOfficerTests
{
    [Test]
    public void Create_HasATenantAndNoAdviser()
    {
        var user = Officer();

        ((int)UserRole.ComplianceOfficer).ShouldBe(5);
        user.Role.ShouldBe(UserRole.ComplianceOfficer);
        user.TenantId.ShouldBe(10);
        user.AdviserId.ShouldBeNull();
        user.Status.ShouldBe(UserStatus.Active);
    }

    [Test]
    public void Create_WithoutTenant_IsRejected()
    {
        Should.Throw<DomainException>(() => User.Create(
            UserRole.ComplianceOfficer,
            name: "Morgan",
            email: "morgan@firm",
            identityUserId: "id-officer"));
    }

    [Test]
    public void Create_WithAdviser_IsRejected()
    {
        Should.Throw<DomainException>(() => User.Create(
            UserRole.ComplianceOfficer,
            name: "Morgan",
            email: "morgan@firm",
            identityUserId: "id-officer",
            tenantId: 10,
            adviserId: 2));
    }

    internal static User Officer() => User.Create(
        UserRole.ComplianceOfficer,
        name: "Morgan",
        email: "morgan@firm",
        identityUserId: "id-officer",
        tenantId: 10,
        withPassword: true);
}
