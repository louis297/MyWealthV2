using MyWealthV2.Application.Common.Security;
using MyWealthV2.Application.Reports;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Reports;

/// <summary>Compliance-role R13: the Due Diligence Register and the Advice Document name a permission of their own; every
/// other report the two of its scope.</summary>
public class ReportPermissionsTests
{
    [TestCase(ReportScopes.Tenant)]
    [TestCase(ReportScopes.Customer)]
    public void TheRegister_NamesDueDiligenceRegister(string scope)
    {
        ReportPermissions.ReadPolicy("due-diligence-register", scope).ShouldBe(Policies.DueDiligenceRegister);
        ReportPermissions.CreatePolicy("due-diligence-register", scope).ShouldBe(Policies.DueDiligenceRegister);
    }

    // Advice-document R2.
    [Test]
    public void TheAdviceDocument_NamesAdviceRead()
    {
        ReportPermissions.ReadPolicy("customer-advice-document", ReportScopes.Customer).ShouldBe(Policies.AdviceRead);
        ReportPermissions.ReadsSomeOf(ReportScopes.Customer, policy => policy == Policies.AdviceRead).ShouldBeTrue();
        ReportPermissions.ReadsSomeOf(ReportScopes.Tenant, policy => policy == Policies.AdviceRead).ShouldBeFalse();
        ReportPermissions.HidesRowsOf("customer-advice-document", policy => policy == Policies.ReportsCustomerRead).ShouldBeTrue();
    }

    [TestCase("bank-reconciliation", ReportScopes.Tenant, Policies.ReportsTenantRead, Policies.ReportsTenantCreate)]
    [TestCase("fee-income", ReportScopes.Tenant, Policies.ReportsTenantRead, Policies.ReportsTenantCreate)]
    [TestCase("adviser-balances", ReportScopes.Book, Policies.ReportsBookRead, Policies.ReportsBookCreate)]
    [TestCase("customer-statement", ReportScopes.Customer, Policies.ReportsCustomerRead, Policies.ReportsCustomerCreate)]
    public void EveryOtherReport_TakesThePoliciesOfItsScope(string code, string scope, string read, string create)
    {
        ReportPermissions.ReadPolicy(code, scope).ShouldBe(read);
        ReportPermissions.CreatePolicy(code, scope).ShouldBe(create);
    }

    [Test]
    public void AScope_IsReadByAHolderOfItsPolicy_OrOfThePermissionOfAReportInIt()
    {
        ReportPermissions.ReadsSomeOf(ReportScopes.Tenant, policy => policy == Policies.DueDiligenceRegister).ShouldBeTrue();
        ReportPermissions.ReadsSomeOf(ReportScopes.Tenant, policy => policy == Policies.ReportsTenantRead).ShouldBeTrue();
        ReportPermissions.ReadsSomeOf(ReportScopes.Customer, policy => policy == Policies.DueDiligenceRegister).ShouldBeFalse();
        ReportPermissions.CreatesSomeOf(ReportScopes.Tenant, policy => policy == Policies.DueDiligenceRegister).ShouldBeTrue();
        ReportPermissions.CreatesSomeOf(ReportScopes.Book, policy => policy == Policies.DueDiligenceRegister).ShouldBeFalse();
    }
}
