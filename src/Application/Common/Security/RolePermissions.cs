using MyWealthV2.Domain.Enums;

namespace MyWealthV2.Application.Common.Security;

public static class RolePermissions
{
    private static readonly HashSet<string> Compliance =
    [
        Policies.DueDiligenceApprove, Policies.DueDiligenceApproveEnhanced, Policies.DueDiligenceScreen,
        Policies.CustomersRestrict, Policies.MonitoringAlertsManage, Policies.SuspicionRecordsManage,
        Policies.DueDiligenceFile, Policies.DueDiligenceRegister,
        // Due-diligence-reliance R2: the ninth.
        Policies.RelianceArrangementsManage
    ];

    private static readonly Dictionary<UserRole, HashSet<string>> Map = new()
    {
        [UserRole.SystemAdmin] =
        [
            Policies.TenantsManage, Policies.TenantsRead, Policies.TenantAdminsManage, Policies.UsersMe,
            Policies.ComplianceOfficersManage,
            Policies.InstrumentsRead, Policies.InstrumentsCreate, Policies.InstrumentsManage,
            Policies.AccountsRead, Policies.AccountsCreate, Policies.AccountsManage,
            Policies.TransactionsRead, Policies.TransactionsCreate,
            Policies.PortfoliosRead, Policies.PortfoliosManage,
            Policies.FeesRead, Policies.FeesManage,
            Policies.InterestRunsRead, Policies.InterestRunsStart,
            Policies.ValuationRunsRead, Policies.ValuationRunsStart,
            Policies.AdvisoryFeeRunsRead, Policies.AdvisoryFeeRunsStart,
            Policies.LedgerCheckRead, Policies.LedgerReplaysRead,
            Policies.ManagedFundsRead
        ],
        [UserRole.TenantAdmin] =
        [
            Policies.TenantsRead, Policies.AdvisersManage, Policies.CustomersManage, Policies.UsersMe,
            Policies.InstrumentsRead, Policies.InstrumentsCreate, Policies.InstrumentsManage,
            Policies.AccountsRead, Policies.AccountsCreate, Policies.AccountsManage,
            Policies.TransactionsRead, Policies.TransactionsCreate, Policies.TransactionsAdjust,
            Policies.StatementLinesManage, Policies.BankReconciliationsManage,
            Policies.NominatedBankAccountsRead, Policies.NominatedBankAccountsManage, Policies.NominatedBankAccountsVerify,
            Policies.WithdrawalsRead, Policies.WithdrawalsRequest, Policies.WithdrawalsApprove,
            Policies.AccountClosuresRead, Policies.AccountClosuresRequest,
            Policies.PortfoliosRead, Policies.PortfoliosManage,
            Policies.FeesRead, Policies.FeesManage,
            Policies.InterestRatesRead, Policies.InterestRatesManage, Policies.InterestRunsRead,
            Policies.ValuationRunsRead,
            Policies.AdvisoryFeeRunsRead, Policies.AdvisoryFeeChargesWaive,
            Policies.LedgerCheckRead, Policies.LedgerReplaysRead,
            Policies.CorporateActionsRead, Policies.CorporateActionsManage,
            Policies.OrdersRead, Policies.OrdersPlace,
            Policies.TradeSettlementsManage,
            Policies.RebalancesRead, Policies.RebalancesConfirm,
            Policies.MigrationBatchesManage,
            Policies.PeriodCloseManage,
            Policies.InKindTransfersRead, Policies.InKindTransfersRequest, Policies.InKindTransfersApprove,
            Policies.CustodyMovementsManage, Policies.CustodianReconciliationsManage,
            Policies.ReportsCustomerRead, Policies.ReportsCustomerCreate,
            Policies.ReportsBookRead, Policies.ReportsBookCreate,
            Policies.ReportsTenantRead, Policies.ReportsTenantCreate,
            Policies.AdviceRead, Policies.AdviceManage,
            Policies.ManagedFundsRead, Policies.ManagedFundsManage,
            Policies.DealingInstructionsRead, Policies.DealingInstructionsPlace,
            .. Compliance
        ],
        [UserRole.Adviser] =
        [
            Policies.TenantsRead, Policies.CustomersManageOwn, Policies.UsersMe,
            Policies.InstrumentsRead, Policies.InstrumentsCreate,
            Policies.AccountsRead, Policies.AccountsCreate, Policies.AccountsManage,
            Policies.TransactionsRead, Policies.TransactionsCreate,
            Policies.NominatedBankAccountsRead, Policies.NominatedBankAccountsManage,
            Policies.WithdrawalsRead, Policies.WithdrawalsRequest,
            Policies.AccountClosuresRead, Policies.AccountClosuresRequest,
            Policies.PortfoliosRead, Policies.PortfoliosManage,
            Policies.FeesRead,
            Policies.InterestRatesRead,
            Policies.CorporateActionsRead,
            Policies.OrdersRead, Policies.OrdersPlace,
            Policies.DealingInstructionsRead, Policies.DealingInstructionsPlace,
            Policies.RebalancesRead, Policies.RebalancesConfirm,
            Policies.InKindTransfersRead, Policies.InKindTransfersRequest,
            Policies.ReportsCustomerRead, Policies.ReportsCustomerCreate,
            Policies.ReportsBookRead, Policies.ReportsBookCreate,
            Policies.AdviceRead, Policies.AdviceManage
        ],
        // Compliance-role R9: the compliance permissions, the Customers of the whole Tenant with their records, and five
        // reads of accounts and of what moves on them. No write of a Customer, an Account or the money.
        [UserRole.ComplianceOfficer] =
        [
            .. Compliance,
            Policies.DueDiligenceManage,
            Policies.TenantsRead, Policies.UsersMe,
            Policies.AccountsRead, Policies.TransactionsRead, Policies.WithdrawalsRead,
            Policies.NominatedBankAccountsRead, Policies.InKindTransfersRead,
            // Advice-records R2: it reads the advice of a Customer and writes none.
            Policies.AdviceRead,
            // Managed-funds R2: it reads a fund, its accounts and their Transactions, and writes nothing on one.
            Policies.ManagedFundsRead,
            // Fund-dealing R2: it reads the applications and redemptions, and enters none.
            Policies.DealingInstructionsRead
        ],
        [UserRole.Customer] =
        [
            Policies.UsersMe,
            Policies.AccountsRead,
            Policies.TransactionsRead,
            Policies.NominatedBankAccountsRead,
            Policies.WithdrawalsRead,
            Policies.AccountClosuresRead,
            Policies.OrdersRead,
            Policies.DealingInstructionsRead,
            Policies.InKindTransfersRead,
            Policies.ReportsCustomerRead,
            Policies.ReportsCustomerCreate
        ]
    };

    /// <summary>Compliance-role R8: the compliance permissions, held all together or not at all.</summary>
    public static IReadOnlyList<string> CompliancePermissions { get; } = [.. Compliance];

    /// <summary>Compliance-role R18: what <paramref name="role"/> holds in a Tenant whose <c>ComplianceReserved</c> is
    /// <paramref name="complianceReserved"/>. A request asks through <c>ICurrentUser.Holds</c>.</summary>
    public static bool Has(UserRole role, string policy, bool complianceReserved) =>
        Map.TryGetValue(role, out var policies)
        && policies.Contains(policy)
        // R15: while the Tenant reserves compliance, a TenantAdmin holds none of the eight.
        && !(role == UserRole.TenantAdmin && complianceReserved && Compliance.Contains(policy));
}
