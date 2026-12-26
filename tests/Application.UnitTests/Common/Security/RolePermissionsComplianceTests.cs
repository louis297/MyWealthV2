using System.Reflection;
using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Common.Security;

/// <summary>Compliance-role R1, R8, R9, R15 and due-diligence-reliance R2: the compliance permissions as one set of nine,
/// what a ComplianceOfficer holds, and what a TenantAdmin holds in a Tenant that reserves compliance.</summary>
public class RolePermissionsComplianceTests
{
    private static readonly string[] TheNine =
    [
        Policies.DueDiligenceApprove, Policies.DueDiligenceApproveEnhanced, Policies.DueDiligenceScreen,
        Policies.CustomersRestrict, Policies.MonitoringAlertsManage, Policies.SuspicionRecordsManage,
        Policies.DueDiligenceFile, Policies.DueDiligenceRegister, Policies.RelianceArrangementsManage
    ];

    private static IEnumerable<string> AllPolicies() =>
        typeof(Policies).GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field is { IsLiteral: true } && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!);

    [Test]
    public void TheNewNames_AreWrittenAsTheSpecSays()
    {
        Policies.ComplianceOfficersManage.ShouldBe("compliance-officers.manage");
        Policies.DueDiligenceManage.ShouldBe("due-diligence.manage");
        Policies.DueDiligenceRegister.ShouldBe("due-diligence.register");
        Policies.RelianceArrangementsManage.ShouldBe("reliance-arrangements.manage");
    }

    [Test]
    public void CompliancePermissions_AreTheNine()
    {
        RolePermissions.CompliancePermissions.OrderBy(name => name, StringComparer.Ordinal)
            .ShouldBe(TheNine.OrderBy(name => name, StringComparer.Ordinal));
    }

    [Test]
    public void EveryRole_HoldsTheNineTogetherOrNone_UnderEitherSetting(
        [Values] UserRole role, [Values] bool reserved)
    {
        var held = TheNine.Count(policy => RolePermissions.Has(role, policy, reserved));

        held.ShouldBeOneOf(0, TheNine.Length);
    }

    [Test]
    public void AComplianceOfficer_HoldsTheTwenty_AndNoOther([Values] bool reserved)
    {
        string[] twenty =
        [
            .. TheNine, Policies.DueDiligenceManage, Policies.TenantsRead, Policies.UsersMe,
            Policies.AccountsRead, Policies.TransactionsRead, Policies.WithdrawalsRead,
            Policies.NominatedBankAccountsRead, Policies.InKindTransfersRead,
            // Advice-records R2: the eighteenth.
            Policies.AdviceRead,
            // Managed-funds R1: the nineteenth.
            Policies.ManagedFundsRead,
            // Fund-dealing R2: the twentieth.
            Policies.DealingInstructionsRead
        ];

        var held = AllPolicies().Where(policy => RolePermissions.Has(UserRole.ComplianceOfficer, policy, reserved));

        held.OrderBy(name => name, StringComparer.Ordinal)
            .ShouldBe(twenty.OrderBy(name => name, StringComparer.Ordinal));
    }

    [Test]
    public void ATenantAdmin_HoldsTheNine_OnlyWhileComplianceIsNotReserved()
    {
        foreach (var policy in TheNine)
        {
            RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBeTrue(policy);
            RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: true).ShouldBeFalse(policy);
        }
    }

    [Test]
    public void ATenantAdmin_HoldsEveryOtherPermission_AsBefore_UnderBothSettings()
    {
        foreach (var policy in AllPolicies().Except(TheNine))
        {
            RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: true)
                .ShouldBe(RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false), policy);
        }
    }

    [Test]
    public void NoOtherRole_ChangesWithTheSetting([Values] UserRole role)
    {
        if (role == UserRole.TenantAdmin)
        {
            Assert.Ignore("The TenantAdmin is the role the setting changes.");
        }

        foreach (var policy in AllPolicies())
        {
            RolePermissions.Has(role, policy, complianceReserved: true)
                .ShouldBe(RolePermissions.Has(role, policy, complianceReserved: false), $"{role} {policy}");
        }
    }

    [TestCase(Policies.ComplianceOfficersManage, UserRole.SystemAdmin)]
    [TestCase(Policies.DueDiligenceManage, UserRole.ComplianceOfficer)]
    public void ANewPermission_IsHeldByOneRoleOnly(string policy, UserRole holder)
    {
        foreach (var role in Enum.GetValues<UserRole>())
        {
            RolePermissions.Has(role, policy, complianceReserved: false).ShouldBe(role == holder, role.ToString());
            RolePermissions.Has(role, policy, complianceReserved: true).ShouldBe(role == holder, role.ToString());
        }
    }

    [Test]
    public void AHolderOfTheFile_HoldsTheFourItReadsThrough_UnderBothSettings([Values] bool reserved)
    {
        foreach (var role in Enum.GetValues<UserRole>().Where(role => RolePermissions.Has(role, Policies.DueDiligenceFile, reserved)))
        {
            RolePermissions.Has(role, Policies.DueDiligenceApprove, reserved).ShouldBeTrue(role.ToString());
            RolePermissions.Has(role, Policies.DueDiligenceScreen, reserved).ShouldBeTrue(role.ToString());
            RolePermissions.Has(role, Policies.CustomersRestrict, reserved).ShouldBeTrue(role.ToString());
            RolePermissions.Has(role, Policies.MonitoringAlertsManage, reserved).ShouldBeTrue(role.ToString());
        }
    }
}
