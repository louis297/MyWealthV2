using MyWealthV2.Application.Common.Security;
using MyWealthV2.Domain.Enums;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Common.Security;

public class RolePermissionsTests
{
    [TestCase(UserRole.SystemAdmin, Policies.TenantsManage, true)]
    [TestCase(UserRole.SystemAdmin, Policies.TenantAdminsManage, true)]
    [TestCase(UserRole.SystemAdmin, Policies.AdvisersManage, false)]
    [TestCase(UserRole.SystemAdmin, Policies.CustomersManage, false)]
    [TestCase(UserRole.SystemAdmin, Policies.CustomersManageOwn, false)]
    [TestCase(UserRole.SystemAdmin, Policies.UsersMe, true)]
    [TestCase(UserRole.SystemAdmin, Policies.TenantsRead, true)]
    [TestCase(UserRole.TenantAdmin, Policies.TenantsManage, false)]
    [TestCase(UserRole.TenantAdmin, Policies.TenantAdminsManage, false)]
    [TestCase(UserRole.TenantAdmin, Policies.AdvisersManage, true)]
    [TestCase(UserRole.TenantAdmin, Policies.CustomersManage, true)]
    [TestCase(UserRole.TenantAdmin, Policies.CustomersManageOwn, false)]
    [TestCase(UserRole.TenantAdmin, Policies.UsersMe, true)]
    [TestCase(UserRole.TenantAdmin, Policies.TenantsRead, true)]
    [TestCase(UserRole.Adviser, Policies.TenantsManage, false)]
    [TestCase(UserRole.Adviser, Policies.TenantAdminsManage, false)]
    [TestCase(UserRole.Adviser, Policies.AdvisersManage, false)]
    [TestCase(UserRole.Adviser, Policies.CustomersManage, false)]
    [TestCase(UserRole.Adviser, Policies.CustomersManageOwn, true)]
    [TestCase(UserRole.Adviser, Policies.UsersMe, true)]
    [TestCase(UserRole.Adviser, Policies.TenantsRead, true)]
    [TestCase(UserRole.Customer, Policies.TenantsManage, false)]
    [TestCase(UserRole.Customer, Policies.TenantAdminsManage, false)]
    [TestCase(UserRole.Customer, Policies.AdvisersManage, false)]
    [TestCase(UserRole.Customer, Policies.CustomersManage, false)]
    [TestCase(UserRole.Customer, Policies.CustomersManageOwn, false)]
    [TestCase(UserRole.Customer, Policies.UsersMe, true)]
    [TestCase(UserRole.Customer, Policies.TenantsRead, false)]
    public void Has_MatchesPhase1Map(UserRole role, string policy, bool expected)
    {
        RolePermissions.Has(role, policy, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, false)]
    [TestCase(UserRole.TenantAdmin, true)]
    [TestCase(UserRole.Adviser, false)]
    [TestCase(UserRole.Customer, false)]
    [TestCase(UserRole.SimulatorOperator, false)]
    public void DueDiligenceApprove_IsTheTenantAdminsOnly(UserRole role, bool expected)
    {
        RolePermissions.Has(role, Policies.DueDiligenceApprove, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, false)]
    [TestCase(UserRole.TenantAdmin, true)]
    [TestCase(UserRole.Adviser, false)]
    [TestCase(UserRole.Customer, false)]
    [TestCase(UserRole.SimulatorOperator, false)]
    public void DueDiligenceApproveEnhanced_IsTheTenantAdminsOnly(UserRole role, bool expected)
    {
        Policies.DueDiligenceApproveEnhanced.ShouldBe("due-diligence.approve-enhanced");
        RolePermissions.Has(role, Policies.DueDiligenceApproveEnhanced, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, false)]
    [TestCase(UserRole.TenantAdmin, true)]
    [TestCase(UserRole.Adviser, false)]
    [TestCase(UserRole.Customer, false)]
    [TestCase(UserRole.SimulatorOperator, false)]
    public void DueDiligenceScreen_IsTheTenantAdminsOnly(UserRole role, bool expected)
    {
        Policies.DueDiligenceScreen.ShouldBe("due-diligence.screen");
        RolePermissions.Has(role, Policies.DueDiligenceScreen, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, false)]
    [TestCase(UserRole.TenantAdmin, true)]
    [TestCase(UserRole.Adviser, false)]
    [TestCase(UserRole.Customer, false)]
    [TestCase(UserRole.SimulatorOperator, false)]
    public void CustomersRestrict_IsTheTenantAdminsOnly(UserRole role, bool expected)
    {
        RolePermissions.Has(role, Policies.CustomersRestrict, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, false)]
    [TestCase(UserRole.TenantAdmin, true)]
    [TestCase(UserRole.Adviser, false)]
    [TestCase(UserRole.Customer, false)]
    [TestCase(UserRole.SimulatorOperator, false)]
    public void MonitoringAlertsManage_AndSuspicionRecordsManage_AreTheTenantAdminsOnly(UserRole role, bool expected)
    {
        Policies.MonitoringAlertsManage.ShouldBe("monitoring-alerts.manage");
        Policies.SuspicionRecordsManage.ShouldBe("suspicion-records.manage");
        RolePermissions.Has(role, Policies.MonitoringAlertsManage, complianceReserved: false).ShouldBe(expected);
        RolePermissions.Has(role, Policies.SuspicionRecordsManage, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, false)]
    [TestCase(UserRole.TenantAdmin, true)]
    [TestCase(UserRole.Adviser, false)]
    [TestCase(UserRole.Customer, false)]
    [TestCase(UserRole.SimulatorOperator, false)]
    public void DueDiligenceFile_IsTheTenantAdminsOnly(UserRole role, bool expected)
    {
        Policies.DueDiligenceFile.ShouldBe("due-diligence.file");
        RolePermissions.Has(role, Policies.DueDiligenceFile, complianceReserved: false).ShouldBe(expected);
    }

    // Due-diligence-file-and-register R18: a file reads through four permissions, so every role that holds it holds them.
    [Test]
    public void EveryRoleThatHoldsDueDiligenceFile_HoldsTheFourItReadsThrough()
    {
        var holders = Enum.GetValues<UserRole>().Where(role => RolePermissions.Has(role, Policies.DueDiligenceFile, complianceReserved: false)).ToList();

        holders.ShouldNotBeEmpty();
        foreach (var role in holders)
        {
            RolePermissions.Has(role, Policies.DueDiligenceApprove, complianceReserved: false).ShouldBeTrue(role.ToString());
            RolePermissions.Has(role, Policies.DueDiligenceScreen, complianceReserved: false).ShouldBeTrue(role.ToString());
            RolePermissions.Has(role, Policies.CustomersRestrict, complianceReserved: false).ShouldBeTrue(role.ToString());
            RolePermissions.Has(role, Policies.MonitoringAlertsManage, complianceReserved: false).ShouldBeTrue(role.ToString());
        }
    }

    [TestCase(UserRole.SystemAdmin, Policies.InstrumentsRead, true)]
    [TestCase(UserRole.SystemAdmin, Policies.InstrumentsCreate, true)]
    [TestCase(UserRole.SystemAdmin, Policies.InstrumentsManage, true)]
    [TestCase(UserRole.TenantAdmin, Policies.InstrumentsRead, true)]
    [TestCase(UserRole.TenantAdmin, Policies.InstrumentsCreate, true)]
    [TestCase(UserRole.TenantAdmin, Policies.InstrumentsManage, true)]
    [TestCase(UserRole.Adviser, Policies.InstrumentsRead, true)]
    [TestCase(UserRole.Adviser, Policies.InstrumentsCreate, true)]
    [TestCase(UserRole.Adviser, Policies.InstrumentsManage, false)]
    [TestCase(UserRole.Customer, Policies.InstrumentsRead, false)]
    [TestCase(UserRole.Customer, Policies.InstrumentsCreate, false)]
    [TestCase(UserRole.Customer, Policies.InstrumentsManage, false)]
    public void Has_MatchesInstrumentsMap(UserRole role, string policy, bool expected)
    {
        RolePermissions.Has(role, policy, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, Policies.AccountsRead, true)]
    [TestCase(UserRole.SystemAdmin, Policies.AccountsCreate, true)]
    [TestCase(UserRole.SystemAdmin, Policies.AccountsManage, true)]
    [TestCase(UserRole.TenantAdmin, Policies.AccountsRead, true)]
    [TestCase(UserRole.TenantAdmin, Policies.AccountsCreate, true)]
    [TestCase(UserRole.TenantAdmin, Policies.AccountsManage, true)]
    [TestCase(UserRole.Adviser, Policies.AccountsRead, true)]
    [TestCase(UserRole.Adviser, Policies.AccountsCreate, true)]
    [TestCase(UserRole.Adviser, Policies.AccountsManage, true)]
    [TestCase(UserRole.Customer, Policies.AccountsRead, true)]
    [TestCase(UserRole.Customer, Policies.AccountsCreate, false)]
    [TestCase(UserRole.Customer, Policies.AccountsManage, false)]
    public void Has_MatchesAccountsMap(UserRole role, string policy, bool expected)
    {
        RolePermissions.Has(role, policy, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, Policies.TransactionsRead, true)]
    [TestCase(UserRole.SystemAdmin, Policies.TransactionsCreate, true)]
    [TestCase(UserRole.TenantAdmin, Policies.TransactionsRead, true)]
    [TestCase(UserRole.TenantAdmin, Policies.TransactionsCreate, true)]
    [TestCase(UserRole.Adviser, Policies.TransactionsRead, true)]
    [TestCase(UserRole.Adviser, Policies.TransactionsCreate, true)]
    [TestCase(UserRole.Customer, Policies.TransactionsRead, true)]
    [TestCase(UserRole.Customer, Policies.TransactionsCreate, false)]
    [TestCase(UserRole.SystemAdmin, Policies.TransactionsAdjust, false)]
    [TestCase(UserRole.TenantAdmin, Policies.TransactionsAdjust, true)]
    [TestCase(UserRole.Adviser, Policies.TransactionsAdjust, false)]
    [TestCase(UserRole.Customer, Policies.TransactionsAdjust, false)]
    public void Has_MatchesTransactionsMap(UserRole role, string policy, bool expected)
    {
        RolePermissions.Has(role, policy, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, Policies.ReportsCustomerRead, false)]
    [TestCase(UserRole.SystemAdmin, Policies.ReportsCustomerCreate, false)]
    [TestCase(UserRole.SystemAdmin, Policies.ReportsBookRead, false)]
    [TestCase(UserRole.SystemAdmin, Policies.ReportsBookCreate, false)]
    [TestCase(UserRole.TenantAdmin, Policies.ReportsCustomerRead, true)]
    [TestCase(UserRole.TenantAdmin, Policies.ReportsCustomerCreate, true)]
    [TestCase(UserRole.TenantAdmin, Policies.ReportsBookRead, true)]
    [TestCase(UserRole.TenantAdmin, Policies.ReportsBookCreate, true)]
    [TestCase(UserRole.Adviser, Policies.ReportsCustomerRead, true)]
    [TestCase(UserRole.Adviser, Policies.ReportsCustomerCreate, true)]
    [TestCase(UserRole.Adviser, Policies.ReportsBookRead, true)]
    [TestCase(UserRole.Adviser, Policies.ReportsBookCreate, true)]
    [TestCase(UserRole.Customer, Policies.ReportsCustomerRead, true)]
    [TestCase(UserRole.Customer, Policies.ReportsCustomerCreate, true)]
    [TestCase(UserRole.Customer, Policies.ReportsBookRead, false)]
    [TestCase(UserRole.Customer, Policies.ReportsBookCreate, false)]
    [TestCase(UserRole.TenantAdmin, Policies.ReportsTenantRead, true)]
    [TestCase(UserRole.TenantAdmin, Policies.ReportsTenantCreate, true)]
    [TestCase(UserRole.SystemAdmin, Policies.ReportsTenantRead, false)]
    [TestCase(UserRole.SystemAdmin, Policies.ReportsTenantCreate, false)]
    [TestCase(UserRole.Adviser, Policies.ReportsTenantRead, false)]
    [TestCase(UserRole.Adviser, Policies.ReportsTenantCreate, false)]
    [TestCase(UserRole.Customer, Policies.ReportsTenantRead, false)]
    [TestCase(UserRole.Customer, Policies.ReportsTenantCreate, false)]
    public void Has_MatchesReportsMap(UserRole role, string policy, bool expected)
    {
        RolePermissions.Has(role, policy, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.SystemAdmin, Policies.PortfoliosRead, true)]
    [TestCase(UserRole.SystemAdmin, Policies.PortfoliosManage, true)]
    [TestCase(UserRole.TenantAdmin, Policies.PortfoliosRead, true)]
    [TestCase(UserRole.TenantAdmin, Policies.PortfoliosManage, true)]
    [TestCase(UserRole.Adviser, Policies.PortfoliosRead, true)]
    [TestCase(UserRole.Adviser, Policies.PortfoliosManage, true)]
    [TestCase(UserRole.Customer, Policies.PortfoliosRead, false)]
    [TestCase(UserRole.Customer, Policies.PortfoliosManage, false)]
    public void Has_MatchesPortfoliosMap(UserRole role, string policy, bool expected)
    {
        RolePermissions.Has(role, policy, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.TenantAdmin, true)]
    [TestCase(UserRole.SystemAdmin, false)]
    [TestCase(UserRole.Adviser, false)]
    [TestCase(UserRole.Customer, false)]
    [TestCase(UserRole.SimulatorOperator, false)]
    public void StatementLinesManage_IsTenantAdminOnly(UserRole role, bool expected)
    {
        RolePermissions.Has(role, Policies.StatementLinesManage, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(UserRole.TenantAdmin, true)]
    [TestCase(UserRole.SystemAdmin, false)]
    [TestCase(UserRole.Adviser, false)]
    [TestCase(UserRole.Customer, false)]
    [TestCase(UserRole.SimulatorOperator, false)]
    public void BankReconciliationsManage_IsTenantAdminOnly(UserRole role, bool expected)
    {
        RolePermissions.Has(role, Policies.BankReconciliationsManage, complianceReserved: false).ShouldBe(expected);
    }

    [TestCase(Policies.NominatedBankAccountsRead, true, true, true)]
    [TestCase(Policies.NominatedBankAccountsManage, true, true, false)]
    [TestCase(Policies.NominatedBankAccountsVerify, true, false, false)]
    public void NominatedBankAccounts_MatchTheWithdrawalsGrants(string policy, bool tenantAdmin, bool adviser, bool customer)
    {
        RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBe(tenantAdmin);
        RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false).ShouldBe(adviser);
        RolePermissions.Has(UserRole.Customer, policy, complianceReserved: false).ShouldBe(customer);
        RolePermissions.Has(UserRole.SystemAdmin, policy, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SimulatorOperator, policy, complianceReserved: false).ShouldBeFalse();
    }

    [TestCase(Policies.WithdrawalsRead, true, true, true)]
    [TestCase(Policies.WithdrawalsRequest, true, true, false)]
    [TestCase(Policies.WithdrawalsApprove, true, false, false)]
    public void Withdrawals_MatchTheWithdrawalsGrants(string policy, bool tenantAdmin, bool adviser, bool customer)
    {
        RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBe(tenantAdmin);
        RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false).ShouldBe(adviser);
        RolePermissions.Has(UserRole.Customer, policy, complianceReserved: false).ShouldBe(customer);
        RolePermissions.Has(UserRole.SystemAdmin, policy, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SimulatorOperator, policy, complianceReserved: false).ShouldBeFalse();
    }

    [TestCase(Policies.AccountClosuresRead, true, true, true)]
    [TestCase(Policies.AccountClosuresRequest, true, true, false)]
    public void AccountClosures_MatchTheAccountClosureGrants(string policy, bool tenantAdmin, bool adviser, bool customer)
    {
        RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBe(tenantAdmin);
        RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false).ShouldBe(adviser);
        RolePermissions.Has(UserRole.Customer, policy, complianceReserved: false).ShouldBe(customer);
        RolePermissions.Has(UserRole.SystemAdmin, policy, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SimulatorOperator, policy, complianceReserved: false).ShouldBeFalse();
    }

    [TestCase(Policies.InterestRatesRead, false, true, true, false)]
    [TestCase(Policies.InterestRatesManage, false, true, false, false)]
    [TestCase(Policies.InterestRunsRead, true, true, false, false)]
    [TestCase(Policies.InterestRunsStart, true, false, false, false)]
    public void Interest_MatchTheInterestRunGrants(string policy, bool systemAdmin, bool tenantAdmin, bool adviser, bool customer)
    {
        RolePermissions.Has(UserRole.SystemAdmin, policy, complianceReserved: false).ShouldBe(systemAdmin);
        RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBe(tenantAdmin);
        RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false).ShouldBe(adviser);
        RolePermissions.Has(UserRole.Customer, policy, complianceReserved: false).ShouldBe(customer);
        RolePermissions.Has(UserRole.SimulatorOperator, policy, complianceReserved: false).ShouldBeFalse();
    }

    [TestCase(Policies.ValuationRunsRead, true, true, false, false)]
    [TestCase(Policies.ValuationRunsStart, true, false, false, false)]
    public void Valuations_MatchTheValuationRunGrants(string policy, bool systemAdmin, bool tenantAdmin, bool adviser, bool customer)
    {
        RolePermissions.Has(UserRole.SystemAdmin, policy, complianceReserved: false).ShouldBe(systemAdmin);
        RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBe(tenantAdmin);
        RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false).ShouldBe(adviser);
        RolePermissions.Has(UserRole.Customer, policy, complianceReserved: false).ShouldBe(customer);
        RolePermissions.Has(UserRole.SimulatorOperator, policy, complianceReserved: false).ShouldBeFalse();
    }

    // advisory-fee-accrual R1: the runs are read by a SystemAdmin and a TenantAdmin and started by a SystemAdmin; the
    // schedules keep the grants of fees.read and fees.manage.
    [TestCase(Policies.AdvisoryFeeRunsRead, true, true, false, false)]
    [TestCase(Policies.AdvisoryFeeRunsStart, true, false, false, false)]
    [TestCase(Policies.FeesRead, true, true, true, false)]
    [TestCase(Policies.FeesManage, true, true, false, false)]
    // advisory-fee-collection R1: a TenantAdmin alone waives a charge; the firm gives up its own money.
    [TestCase(Policies.AdvisoryFeeChargesWaive, false, true, false, false)]
    public void AdvisoryFees_MatchTheAdvisoryFeeGrants(string policy, bool systemAdmin, bool tenantAdmin, bool adviser, bool customer)
    {
        RolePermissions.Has(UserRole.SystemAdmin, policy, complianceReserved: false).ShouldBe(systemAdmin);
        RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBe(tenantAdmin);
        RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false).ShouldBe(adviser);
        RolePermissions.Has(UserRole.Customer, policy, complianceReserved: false).ShouldBe(customer);
        RolePermissions.Has(UserRole.SimulatorOperator, policy, complianceReserved: false).ShouldBeFalse();
    }

    // tenant-admin-ledger-reads R1: the two reads are a SystemAdmin's and a TenantAdmin's; a repair stays tenants.manage.
    [TestCase(Policies.LedgerCheckRead, true, true, false, false)]
    [TestCase(Policies.LedgerReplaysRead, true, true, false, false)]
    [TestCase(Policies.TenantsManage, true, false, false, false)]
    public void Ledger_MatchTheLedgerReadGrants(string policy, bool systemAdmin, bool tenantAdmin, bool adviser, bool customer)
    {
        RolePermissions.Has(UserRole.SystemAdmin, policy, complianceReserved: false).ShouldBe(systemAdmin);
        RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBe(tenantAdmin);
        RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false).ShouldBe(adviser);
        RolePermissions.Has(UserRole.Customer, policy, complianceReserved: false).ShouldBe(customer);
        RolePermissions.Has(UserRole.SimulatorOperator, policy, complianceReserved: false).ShouldBeFalse();
    }

    [TestCase(Policies.OrdersRead, true, true, true)]
    [TestCase(Policies.OrdersPlace, true, true, false)]
    public void Orders_MatchTheOrderGrants(string policy, bool tenantAdmin, bool adviser, bool customer)
    {
        RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBe(tenantAdmin);
        RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false).ShouldBe(adviser);
        RolePermissions.Has(UserRole.Customer, policy, complianceReserved: false).ShouldBe(customer);
        RolePermissions.Has(UserRole.SystemAdmin, policy, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SimulatorOperator, policy, complianceReserved: false).ShouldBeFalse();
    }

    [Test]
    public void MigrationBatchesManage_IsTenantAdminOnly()
    {
        RolePermissions.Has(UserRole.TenantAdmin, Policies.MigrationBatchesManage, complianceReserved: false).ShouldBeTrue();
        RolePermissions.Has(UserRole.Adviser, Policies.MigrationBatchesManage, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.Customer, Policies.MigrationBatchesManage, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SystemAdmin, Policies.MigrationBatchesManage, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SimulatorOperator, Policies.MigrationBatchesManage, complianceReserved: false).ShouldBeFalse();
    }

    [Test]
    public void PeriodCloseManage_IsTenantAdminOnly()
    {
        // Period-close R1: a SystemAdmin reads the close date on the Tenant item and cannot change it.
        RolePermissions.Has(UserRole.TenantAdmin, Policies.PeriodCloseManage, complianceReserved: false).ShouldBeTrue();
        RolePermissions.Has(UserRole.Adviser, Policies.PeriodCloseManage, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.Customer, Policies.PeriodCloseManage, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SystemAdmin, Policies.PeriodCloseManage, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SimulatorOperator, Policies.PeriodCloseManage, complianceReserved: false).ShouldBeFalse();
    }

    [Test]
    public void InKindTransfersRead_IsTenantAdminAdviserAndCustomer()
    {
        RolePermissions.Has(UserRole.TenantAdmin, Policies.InKindTransfersRead, complianceReserved: false).ShouldBeTrue();
        RolePermissions.Has(UserRole.Adviser, Policies.InKindTransfersRead, complianceReserved: false).ShouldBeTrue();
        RolePermissions.Has(UserRole.Customer, Policies.InKindTransfersRead, complianceReserved: false).ShouldBeTrue();
        RolePermissions.Has(UserRole.SystemAdmin, Policies.InKindTransfersRead, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SimulatorOperator, Policies.InKindTransfersRead, complianceReserved: false).ShouldBeFalse();
    }

    [Test]
    public void InKindTransfersRequest_IsTenantAdminAndAdviser()
    {
        RolePermissions.Has(UserRole.TenantAdmin, Policies.InKindTransfersRequest, complianceReserved: false).ShouldBeTrue();
        RolePermissions.Has(UserRole.Adviser, Policies.InKindTransfersRequest, complianceReserved: false).ShouldBeTrue();
        RolePermissions.Has(UserRole.Customer, Policies.InKindTransfersRequest, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SystemAdmin, Policies.InKindTransfersRequest, complianceReserved: false).ShouldBeFalse();
    }

    [TestCase(Policies.InKindTransfersApprove)]
    [TestCase(Policies.CustodyMovementsManage)]
    [TestCase(Policies.CustodianReconciliationsManage)]
    public void InKindTransferAdminPermissions_AreTenantAdminOnly(string policy)
    {
        RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBeTrue();
        RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.Customer, policy, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SystemAdmin, policy, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SimulatorOperator, policy, complianceReserved: false).ShouldBeFalse();
    }

    [Test]
    public void TradeSettlementsManage_IsTenantAdminOnly()
    {
        RolePermissions.Has(UserRole.TenantAdmin, Policies.TradeSettlementsManage, complianceReserved: false).ShouldBeTrue();
        RolePermissions.Has(UserRole.Adviser, Policies.TradeSettlementsManage, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.Customer, Policies.TradeSettlementsManage, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SystemAdmin, Policies.TradeSettlementsManage, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SimulatorOperator, Policies.TradeSettlementsManage, complianceReserved: false).ShouldBeFalse();
    }

    [TestCase(Policies.CorporateActionsRead, true, true)]
    [TestCase(Policies.CorporateActionsManage, true, false)]
    public void CorporateActions_MatchTheCorporateActionGrants(string policy, bool tenantAdmin, bool adviser)
    {
        RolePermissions.Has(UserRole.TenantAdmin, policy, complianceReserved: false).ShouldBe(tenantAdmin);
        RolePermissions.Has(UserRole.Adviser, policy, complianceReserved: false).ShouldBe(adviser);
        RolePermissions.Has(UserRole.Customer, policy, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SystemAdmin, policy, complianceReserved: false).ShouldBeFalse();
        RolePermissions.Has(UserRole.SimulatorOperator, policy, complianceReserved: false).ShouldBeFalse();
    }

    [TestCase(UserRole.SystemAdmin, false, false)]
    [TestCase(UserRole.TenantAdmin, true, true)]
    [TestCase(UserRole.Adviser, true, true)]
    [TestCase(UserRole.ComplianceOfficer, true, false)]
    [TestCase(UserRole.Customer, false, false)]
    [TestCase(UserRole.SimulatorOperator, false, false)]
    public void Advice_MatchTheAdviceGrants(UserRole role, bool reads, bool manages)
    {
        Policies.AdviceRead.ShouldBe("advice.read");
        Policies.AdviceManage.ShouldBe("advice.manage");
        foreach (var reserved in new[] { false, true })
        {
            RolePermissions.Has(role, Policies.AdviceRead, reserved).ShouldBe(reads);
            RolePermissions.Has(role, Policies.AdviceManage, reserved).ShouldBe(manages);
        }
    }

    /// <summary>Advice-records R2: the scope of an advice read is the scope of the Customer routes, and the fact find carries
    /// the net worth (fact-finds R22), so a holder of <c>advice.read</c> holds one of the three Customer names and
    /// <c>accounts.read</c>.</summary>
    [Test]
    public void EveryRoleThatReadsAdvice_HoldsAccountsRead_AndOneOfTheCustomerNames([Values] bool complianceReserved)
    {
        var readers = Enum.GetValues<UserRole>()
            .Where(role => RolePermissions.Has(role, Policies.AdviceRead, complianceReserved))
            .ToList();

        readers.ShouldBe([UserRole.TenantAdmin, UserRole.Adviser, UserRole.ComplianceOfficer], ignoreOrder: true);
        readers.ShouldAllBe(role => RolePermissions.Has(role, Policies.AccountsRead, complianceReserved));
        readers.ShouldAllBe(role =>
            RolePermissions.Has(role, Policies.CustomersManage, complianceReserved)
            || RolePermissions.Has(role, Policies.CustomersManageOwn, complianceReserved)
            || RolePermissions.Has(role, Policies.DueDiligenceManage, complianceReserved));
        // Fact-finds R27: a Customer reads their own, with the net worth.
        RolePermissions.Has(UserRole.Customer, Policies.AccountsRead, complianceReserved).ShouldBeTrue();
    }

    /// <summary>Portfolio-purpose R1: the roles that state the asset categories of an Instrument and the purpose of a portfolio,
    /// and those that read them.</summary>
    [Test]
    public void ThePortfolioPurposeRoutes_AreOpenToTheRolesTheSpecNames([Values] bool complianceReserved)
    {
        Holders(Policies.InstrumentsManage).ShouldBe([UserRole.SystemAdmin, UserRole.TenantAdmin], ignoreOrder: true);
        foreach (var policy in new[] { Policies.PortfoliosManage, Policies.InstrumentsRead, Policies.PortfoliosRead })
        {
            Holders(policy).ShouldBe([UserRole.SystemAdmin, UserRole.TenantAdmin, UserRole.Adviser], ignoreOrder: true);
        }

        List<UserRole> Holders(string policy) => Enum.GetValues<UserRole>()
            .Where(role => RolePermissions.Has(role, policy, complianceReserved))
            .ToList();
    }

    /// <summary>Managed-funds R1, R2: who reads a fund and who works on one, whether or not the Tenant reserves
    /// compliance.</summary>
    [TestCase(UserRole.SystemAdmin, true, false)]
    [TestCase(UserRole.TenantAdmin, true, true)]
    [TestCase(UserRole.ComplianceOfficer, true, false)]
    [TestCase(UserRole.Adviser, false, false)]
    [TestCase(UserRole.Customer, false, false)]
    [TestCase(UserRole.SimulatorOperator, false, false)]
    public void ManagedFunds_AreReadByThreeRoles_AndManagedByTheTenantAdmin(UserRole role, bool reads, bool manages)
    {
        Policies.ManagedFundsRead.ShouldBe("managed-funds.read");
        Policies.ManagedFundsManage.ShouldBe("managed-funds.manage");
        foreach (var reserved in new[] { false, true })
        {
            RolePermissions.Has(role, Policies.ManagedFundsRead, reserved).ShouldBe(reads);
            RolePermissions.Has(role, Policies.ManagedFundsManage, reserved).ShouldBe(manages);
        }
    }

    /// <summary>Fund-dealing R1, R2: who reads a dealing instruction and who enters and cancels one. A SystemAdmin works on no
    /// instruction.</summary>
    [TestCase(UserRole.SystemAdmin, false, false)]
    [TestCase(UserRole.TenantAdmin, true, true)]
    [TestCase(UserRole.ComplianceOfficer, true, false)]
    [TestCase(UserRole.Adviser, true, true)]
    [TestCase(UserRole.Customer, true, false)]
    [TestCase(UserRole.SimulatorOperator, false, false)]
    public void DealingInstructions_AreReadByFourRoles_AndPlacedByTwo(UserRole role, bool reads, bool places)
    {
        Policies.DealingInstructionsRead.ShouldBe("dealing-instructions.read");
        Policies.DealingInstructionsPlace.ShouldBe("dealing-instructions.place");
        foreach (var reserved in new[] { false, true })
        {
            RolePermissions.Has(role, Policies.DealingInstructionsRead, reserved).ShouldBe(reads);
            RolePermissions.Has(role, Policies.DealingInstructionsPlace, reserved).ShouldBe(places);
        }
    }
}
