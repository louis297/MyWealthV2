import { createBrowserRouter, Navigate, type RouteObject } from "react-router";
import { AdviserDetailPage } from "@/features/advisers/AdviserDetailPage";
import { AdvisersListPage } from "@/features/advisers/AdvisersListPage";
import { CreateAdviserPage } from "@/features/advisers/CreateAdviserPage";
import { EditAdviserPage } from "@/features/advisers/EditAdviserPage";
import {
  AccountActivityTab,
  AccountDetailPage,
  AccountHoldingsTab,
  AccountOverviewTab,
  AccountSettingsTab,
} from "@/features/accounts/AccountDetailPage";
import { AccountFundTaxPage } from "@/features/accounts/AccountFundTax";
import { AccountsListPage } from "@/features/accounts/AccountsListPage";
import { CreateAccountPage } from "@/features/accounts/CreateAccountPage";
import { CreateCustomerPage } from "@/features/customers/CreateCustomerPage";
import { CustomerDetailPage } from "@/features/customers/CustomerDetailPage";
import { customerPageRoutes } from "@/features/customers/customerPageRoutes";
import { CustomersListPage } from "@/features/customers/CustomersListPage";
import { EditCustomerPage } from "@/features/customers/EditCustomerPage";
import { DashboardPage } from "@/features/dashboard/DashboardPage";
import { CreateTradeSchedulePage } from "@/features/fees/CreateTradeSchedulePage";
import { EditTradeSchedulePage } from "@/features/fees/EditTradeSchedulePage";
import { FeesTradePage } from "@/features/fees/FeesTradePage";
import { FeesAdvisoryPage } from "@/features/advisoryFees/FeesAdvisoryPage";
import { AdvisoryFeeRunPage } from "@/features/advisoryFees/AdvisoryFeeRunPage";
import { AccountAdvisoryFeePage } from "@/features/advisoryFees/AccountAdvisoryFeePage";
import { AdvisoryFeeChargePage } from "@/features/advisoryFees/AdvisoryFeeChargePage";
import { AdvisoryFeeRunsPage } from "@/features/advisoryFees/AdvisoryFeeRunsPage";
import { AdvisoryScheduleDetailPage } from "@/features/advisoryFees/AdvisoryScheduleDetailPage";
import { CreateAdvisorySchedulePage } from "@/features/advisoryFees/CreateAdvisorySchedulePage";
import { EditAdvisorySchedulePage } from "@/features/advisoryFees/EditAdvisorySchedulePage";
import { TradeScheduleDetailPage } from "@/features/fees/TradeScheduleDetailPage";
import { InterestRateFormPage } from "@/features/interest/InterestRateFormPage";
import { InterestRatesPage } from "@/features/interest/InterestRatesPage";
import { CorporateActionFormPage } from "@/features/corporateActions/CorporateActionFormPage";
import { CorporateActionPage } from "@/features/corporateActions/CorporateActionPage";
import { CorporateActionsPage } from "@/features/corporateActions/CorporateActionsPage";
import { InterestRunPage } from "@/features/interest/InterestRunPage";
import { InterestRunsPage } from "@/features/interest/InterestRunsPage";
import { CreatePortfolioPage } from "@/features/portfolios/CreatePortfolioPage";
import { PortfolioDetailPage } from "@/features/portfolios/PortfolioDetailPage";
import { PortfolioPurposePage } from "@/features/portfolios/PortfolioPurposePage";
import { PortfolioEditPage } from "@/features/portfolios/PortfolioEditPage";
import { AdviceRecordsPage } from "@/features/advice/AdviceRecordsPage";
import { AdviceReviewsPage } from "@/features/adviceReview/AdviceReviewsPage";
import { PortfoliosListPage } from "@/features/portfolios/PortfoliosListPage";
import { ReportBatchPage, ReportsBatchesTab } from "@/features/reports/ReportBatches";
import { ReportsHistoryTab, ReportsPage, ReportsRunTab, ReportsSchedulesTab } from "@/features/reports/ReportsPage";
import { CreateAdjustmentPage } from "@/features/transactions/CreateAdjustmentPage";
import { CreateFxConversionPage } from "@/features/transactions/CreateFxConversionPage";
import { CreateInternalTransferPage } from "@/features/transactions/CreateInternalTransferPage";
import { CreateTransactionPage } from "@/features/transactions/CreateTransactionPage";
import { TransactionDetailPage } from "@/features/transactions/TransactionDetailPage";
import { TransactionsListPage } from "@/features/transactions/TransactionsListPage";
import { adviserStatementRoutes, disclosureStatementRoute } from "@/features/disclosure/disclosureRoutes";
import { ProfilePage } from "@/features/profile/ProfilePage";
import { ForbiddenPage } from "@/features/session/ForbiddenPage";
import { HomePage } from "@/features/session/HomePage";
import { RequireSession } from "@/features/session/RequireSession";
import { AlertPage } from "@/features/monitoring/AlertPage";
import { AlertsPage } from "@/features/monitoring/AlertsPage";
import { SuspicionRecordForm } from "@/features/monitoring/SuspicionRecordForm";
import { SuspicionRecordPage } from "@/features/monitoring/SuspicionRecordPage";
import { SuspicionRecordsPage } from "@/features/monitoring/SuspicionRecordsPage";
import { ComplianceGate } from "@/features/session/ComplianceGate";
import { RelianceArrangementForm } from "@/features/reliance/RelianceArrangementForm";
import { RelianceArrangementPage } from "@/features/reliance/RelianceArrangementPage";
import { RelianceArrangementsPage } from "@/features/reliance/RelianceArrangementsPage";
import { RoleGate } from "@/features/session/RoleGate";
import { ReviewReasonsPage } from "@/features/review/ReviewReasonsPage";
import { ScreeningHitsPage } from "@/features/screening/ScreeningHitsPage";
import { roles } from "@/features/session/roles";
import { SessionProbePage } from "@/features/session/SessionProbePage";
import { AddBankAccountPage } from "@/features/nominatedBankAccounts/AddBankAccountPage";
import { BankAccountChecksPage } from "@/features/nominatedBankAccounts/BankAccountChecksPage";
import { OrderDetailPage } from "@/features/orders/OrderDetailPage";
import { OrdersListPage } from "@/features/orders/OrdersListPage";
import { PlaceOrderPage } from "@/features/orders/PlaceOrderPage";
import { RebalanceDetailPage } from "@/features/rebalances/RebalanceDetailPage";
import { RebalancesListPage } from "@/features/rebalances/RebalancesListPage";
import { TradeSettlementDetailPage } from "@/features/tradeSettlements/TradeSettlementDetailPage";
import { TradeSettlementsListPage } from "@/features/tradeSettlements/TradeSettlementsListPage";
import { MigrationBatchDetailPage } from "@/features/migrationBatches/MigrationBatchDetailPage";
import { MigrationBatchEditPage } from "@/features/migrationBatches/MigrationBatchEditPage";
import { MigrationBatchesListPage } from "@/features/migrationBatches/MigrationBatchesListPage";
import { WithdrawalDetailPage } from "@/features/withdrawals/WithdrawalDetailPage";
import { WithdrawalsListPage } from "@/features/withdrawals/WithdrawalsListPage";
import { CloseAccountPage } from "@/features/accountClosures/CloseAccountPage";
import { WithdrawPage } from "@/features/withdrawals/WithdrawPage";
import { AdjustmentDetailPage } from "@/features/adjustmentRequests/AdjustmentDetailPage";
import { AdjustmentsListPage } from "@/features/adjustmentRequests/AdjustmentsListPage";
import { TransferDetailPage } from "@/features/inKindTransfers/TransferDetailPage";
import { TransferSecuritiesPage } from "@/features/inKindTransfers/TransferSecuritiesPage";
import { TransfersListPage } from "@/features/inKindTransfers/TransfersListPage";
import { CustodyMovementsPage } from "@/features/custodyMovements/CustodyMovementsPage";
import { CustodianReconciliationDetailPage } from "@/features/custodianReconciliations/CustodianReconciliationDetailPage";
import { CustodianReconciliationHistoryPage } from "@/features/custodianReconciliations/CustodianReconciliationHistoryPage";
import { CustodianReconciliationOverviewPage } from "@/features/custodianReconciliations/CustodianReconciliationOverviewPage";
import { MatchStatementLinePage } from "@/features/statementLines/MatchStatementLinePage";
import { BankReconciliationDetailPage } from "@/features/bankReconciliations/BankReconciliationDetailPage";
import { BankReconciliationHistoryPage } from "@/features/bankReconciliations/BankReconciliationHistoryPage";
import { BankReconciliationOverviewPage } from "@/features/bankReconciliations/BankReconciliationOverviewPage";
import { StatementLineDetailPage } from "@/features/statementLines/StatementLineDetailPage";
import { StatementLinesListPage } from "@/features/statementLines/StatementLinesListPage";
import { AccountValuationPage } from "@/features/accountValuation/AccountValuationPage";
import { PeriodClosePage } from "@/features/periodClose/PeriodClosePage";
import { LedgerCheckPage } from "@/features/ledgerCheck/LedgerCheckPage";
import { LedgerReplayPage } from "@/features/ledgerCheck/LedgerReplayPage";
import { LedgerReplaysPage } from "@/features/ledgerCheck/LedgerReplaysPage";
import { accountDealingRoutes, dealingInstructionRoutes } from "@/features/unitDealing/unitDealingRoutes";
import { fundLimitsRoute } from "@/features/fundLimits/fundLimitRoutes";
import { fundTaxListRoute } from "@/features/fundTax/fundTaxRoutes";
import { fundUpdatesRoute } from "@/features/fundUpdates/fundUpdateRoutes";
import { managedFundRoutes } from "@/features/managedFunds/managedFundRoutes";
import { ShellLayout } from "@/layouts/ShellLayout";

export const appRoutes: RouteObject[] = [
  {
    element: <RequireSession />,
    children: [
      {
        element: <ShellLayout />,
        children: [
          { path: "/", element: <HomePage /> },
          {
            path: "/dashboard",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [{ index: true, element: <DashboardPage /> }],
          },
          {
            path: "/reports",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [
              {
                element: <ReportsPage />,
                children: [
                  { index: true, element: <ReportsRunTab /> },
                  { path: "schedules", element: <ReportsSchedulesTab /> },
                  { path: "history", element: <ReportsHistoryTab /> },
                  {
                    path: "batches",
                    element: <RoleGate allow={[roles.tenantAdmin]} />,
                    children: [{ index: true, element: <ReportsBatchesTab /> }],
                  },
                ],
              },
              {
                path: "batches/:id",
                element: <RoleGate allow={[roles.tenantAdmin]} />,
                children: [{ index: true, element: <ReportBatchPage /> }],
              },
            ],
          },
          {
            path: "/portfolios",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [
              { index: true, element: <PortfoliosListPage /> },
              { path: "new", element: <CreatePortfolioPage /> },
              { path: ":id", element: <PortfolioDetailPage /> },
              { path: ":id/edit", element: <PortfolioEditPage /> },
              { path: ":id/purpose", element: <PortfolioPurposePage /> },
            ],
          },
          {
            path: "/fees",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [
              { index: true, element: <Navigate to="/fees/trade" replace /> },
              { path: "trade", element: <FeesTradePage /> },
              { path: "trade/:id", element: <TradeScheduleDetailPage /> },
              { path: "advisory", element: <FeesAdvisoryPage /> },
              { path: "advisory/:id", element: <AdvisoryScheduleDetailPage /> },
              // FA15, FA17: an Adviser reaches the routes and gets the 403 of webapi.
              { path: "advisory-runs", element: <AdvisoryFeeRunsPage /> },
              { path: "advisory-runs/:id", element: <AdvisoryFeeRunPage /> },
              {
                element: <RoleGate allow={[roles.tenantAdmin]} />,
                children: [
                  { path: "trade/new", element: <CreateTradeSchedulePage /> },
                  { path: "trade/:id/edit", element: <EditTradeSchedulePage /> },
                  { path: "advisory/new", element: <CreateAdvisorySchedulePage /> },
                  { path: "advisory/:id/edit", element: <EditAdvisorySchedulePage /> },
                ],
              },
            ],
          },
          {
            // interest-run D59, D60: an Adviser reads rates; the forms and the runs are a TenantAdmin's.
            path: "/interest",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [
              { index: true, element: <Navigate to="/interest/rates" replace /> },
              { path: "rates", element: <InterestRatesPage /> },
              { path: "runs", element: <InterestRunsPage /> },
              { path: "runs/:id", element: <InterestRunPage /> },
              {
                element: <RoleGate allow={[roles.tenantAdmin]} />,
                children: [
                  { path: "rates/new", element: <InterestRateFormPage /> },
                  { path: "rates/:id/edit", element: <InterestRateFormPage /> },
                ],
              },
            ],
          },
          {
            // corporate-actions D64–D67: an Adviser reads; the form is a TenantAdmin's.
            path: "/corporate-actions",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [
              { index: true, element: <CorporateActionsPage /> },
              {
                element: <RoleGate allow={[roles.tenantAdmin]} />,
                children: [
                  { path: "new", element: <CorporateActionFormPage /> },
                  { path: ":id/edit", element: <CorporateActionFormPage /> },
                ],
              },
              { path: ":id", element: <CorporateActionPage /> },
            ],
          },
          managedFundRoutes,
          fundTaxListRoute,
          fundUpdatesRoute,
          fundLimitsRoute,
          dealingInstructionRoutes,
          { path: "/session", element: <SessionProbePage /> },
          { path: "/forbidden", element: <ForbiddenPage /> },
          {
            path: "/profile",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [{ index: true, element: <ProfilePage /> }],
          },
          {
            // adviser-portal-compliance-officer-accounts CO3: a ComplianceOfficer opens the page of an account with the
            // tabs Overview, Holdings, Activity and Valuation, read only; the list, the forms and the tabs Advisory fee
            // and Settings are the TenantAdmin's and the Adviser's.
            path: "/accounts",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [
              {
                path: ":id",
                element: <AccountDetailPage />,
                children: [
                  { index: true, element: <AccountOverviewTab /> },
                  { path: "holdings", element: <AccountHoldingsTab /> },
                  // adviser-portal-fund-tax FT31: a page under the tab Holdings.
                  { path: "fund-tax", element: <AccountFundTaxPage /> },
                  { path: "activity", element: <AccountActivityTab /> },
                  { path: "valuation", element: <AccountValuationPage /> },
                  {
                    element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
                    children: [
                      { path: "advisory-fee", element: <AccountAdvisoryFeePage /> },
                      { path: "settings", element: <AccountSettingsTab /> },
                    ],
                  },
                  ...accountDealingRoutes,
                ],
              },
              {
                element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
                children: [
                  { index: true, element: <AccountsListPage /> },
                  { path: ":id/transactions/new", element: <CreateTransactionPage /> },
                  { path: ":id/transfer", element: <CreateInternalTransferPage /> },
                  { path: ":id/convert", element: <CreateFxConversionPage /> },
                  { path: ":id/withdraw", element: <WithdrawPage /> },
                  { path: ":id/transfer-securities", element: <TransferSecuritiesPage /> },
                  { path: ":id/order", element: <PlaceOrderPage /> },
                  { path: ":id/close", element: <CloseAccountPage /> },
                  // adviser-portal-advisory-fees FA23–FA25: one charge, a page under the tab Advisory fee (page structure PS14).
                  { path: ":id/advisory-fee/charges/:chargeId", element: <AdvisoryFeeChargePage /> },
                  {
                    element: <RoleGate allow={[roles.tenantAdmin]} />,
                    children: [{ path: ":id/adjust", element: <CreateAdjustmentPage /> }],
                  },
                ],
              },
            ],
          },
          {
            // adviser-portal-compliance-officer-accounts CO5: a ComplianceOfficer opens one Transaction, read only, and
            // not the list.
            path: "/transactions",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [
              {
                element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
                children: [{ index: true, element: <TransactionsListPage /> }],
              },
              { path: ":id", element: <TransactionDetailPage /> },
            ],
          },
          {
            // adviser-portal-period-close CL1: TenantAdmin only.
            path: "/period-close",
            element: <RoleGate allow={[roles.tenantAdmin]} />,
            children: [{ index: true, element: <PeriodClosePage /> }],
          },
          {
            // adviser-portal-ledger-check LC1: TenantAdmin only.
            path: "/ledger-check",
            element: <RoleGate allow={[roles.tenantAdmin]} />,
            children: [{ index: true, element: <LedgerCheckPage /> }],
          },
          {
            // adviser-portal-ledger-check LC1: TenantAdmin only; reached from the Ledger check page.
            path: "/ledger-replays",
            element: <RoleGate allow={[roles.tenantAdmin]} />,
            children: [
              { index: true, element: <LedgerReplaysPage /> },
              { path: ":id", element: <LedgerReplayPage /> },
            ],
          },
          {
            // D34: an Adviser who opens the route gets the firm administrator sentence from the 403.
            path: "/statement-lines",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [
              { index: true, element: <StatementLinesListPage /> },
              { path: ":id", element: <StatementLineDetailPage /> },
              { path: ":id/match", element: <MatchStatementLinePage /> },
            ],
          },
          {
            // D51: an Adviser who opens the route gets the firm administrator sentence from the 403.
            path: "/bank-reconciliations",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [
              { index: true, element: <BankReconciliationOverviewPage /> },
              { path: "history", element: <BankReconciliationHistoryPage /> },
              { path: ":id", element: <BankReconciliationDetailPage /> },
            ],
          },
          {
            path: "/orders",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [
              { index: true, element: <OrdersListPage /> },
              { path: ":id", element: <OrderDetailPage /> },
            ],
          },
          {
            // rebalances P15–P19.
            path: "/rebalances",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [
              { index: true, element: <RebalancesListPage /> },
              { path: ":id", element: <RebalanceDetailPage /> },
            ],
          },
          {
            // trade-settlement D76: TenantAdmin only.
            path: "/trade-settlements",
            element: <RoleGate allow={[roles.tenantAdmin]} />,
            children: [
              { index: true, element: <TradeSettlementsListPage /> },
              { path: ":id", element: <TradeSettlementDetailPage /> },
            ],
          },
          {
            // migration-batches D80–D83: TenantAdmin only.
            path: "/migration-batches",
            element: <RoleGate allow={[roles.tenantAdmin]} />,
            children: [
              { index: true, element: <MigrationBatchesListPage /> },
              { path: "new", element: <MigrationBatchEditPage /> },
              { path: ":id", element: <MigrationBatchDetailPage /> },
              { path: ":id/edit", element: <MigrationBatchEditPage /> },
            ],
          },
          {
            // in-kind-transfers D88, D89.
            // adviser-portal-compliance-officer-accounts CO5: a ComplianceOfficer opens one transfer, read only.
            path: "/transfers",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [
              {
                element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
                children: [{ index: true, element: <TransfersListPage /> }],
              },
              { path: ":id", element: <TransferDetailPage /> },
            ],
          },
          {
            // adjustment-review D103, D104: an Adviser who opens the route gets the firm administrator sentence from the 403.
            path: "/adjustments",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [
              { index: true, element: <AdjustmentsListPage /> },
              { path: ":id", element: <AdjustmentDetailPage /> },
            ],
          },
          {
            // in-kind-transfers D90: an Adviser who opens the route gets the firm administrator sentence from the 403.
            path: "/custody-movements",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [{ index: true, element: <CustodyMovementsPage /> }],
          },
          {
            // in-kind-transfers D91, D92.
            path: "/custodian-reconciliations",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [
              { index: true, element: <CustodianReconciliationOverviewPage /> },
              { path: "history", element: <CustodianReconciliationHistoryPage /> },
              { path: ":id", element: <CustodianReconciliationDetailPage /> },
            ],
          },
          {
            // adviser-portal-compliance-officer-accounts CO5: a ComplianceOfficer opens one withdrawal, read only.
            path: "/withdrawals",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [
              {
                element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
                children: [{ index: true, element: <WithdrawalsListPage /> }],
              },
              { path: ":id", element: <WithdrawalDetailPage /> },
            ],
          },
          {
            // D42: an Adviser who opens the route gets the firm administrator sentence from the 403.
            path: "/nominated-bank-accounts",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
            children: [{ index: true, element: <BankAccountChecksPage /> }],
          },
          {
            // adviser-portal-due-diligence-screening "Routes": the hits of the firm, for a holder of the compliance
            // permissions, whatever the role (compliance-role R24).
            path: "/screening-hits",
            element: <ComplianceGate />,
            children: [{ index: true, element: <ScreeningHitsPage /> }],
          },
          {
            // adviser-portal-account-monitoring "Routes": the alerts and the suspicion records of the firm, for a holder of
            // the compliance permissions, whatever the role (compliance-role R24).
            element: <ComplianceGate />,
            children: [
              { path: "/monitoring-alerts", element: <AlertsPage /> },
              { path: "/monitoring-alerts/:id", element: <AlertPage /> },
              { path: "/suspicion-records", element: <SuspicionRecordsPage /> },
              { path: "/suspicion-records/new", element: <SuspicionRecordForm /> },
              { path: "/suspicion-records/:id", element: <SuspicionRecordPage /> },
            ],
          },
          {
            // adviser-portal-due-diligence-reliance "Routes": the arrangements of the firm, read by everyone who prepares
            // records (due-diligence-reliance R11); the writes are for a holder of the compliance permissions.
            path: "/reliance-arrangements",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [
              { index: true, element: <RelianceArrangementsPage /> },
              { path: "new", element: <RelianceArrangementForm /> },
              { path: ":id", element: <RelianceArrangementPage /> },
              { path: ":id/edit", element: <RelianceArrangementForm /> },
            ],
          },
          {
            // adviser-portal-advice-records "Routes": the records in the caller's scope (advice-records R39).
            path: "/advice-records",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [{ index: true, element: <AdviceRecordsPage /> }],
          },
          {
            // adviser-portal-advice-records "Routes": the advice review reasons in the caller's scope (advice-review R40).
            path: "/advice-reviews",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [{ index: true, element: <AdviceReviewsPage /> }],
          },
          {
            // adviser-portal-due-diligence-review "Routes": the reasons in the caller's scope (due-diligence-review R39).
            path: "/review-reasons",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [{ index: true, element: <ReviewReasonsPage /> }],
          },
          {
            // compliance-role R23: a ComplianceOfficer opens the list and the customer page with its tab Due diligence;
            // the forms that write a Customer or an account are the TenantAdmin's and the Adviser's.
            path: "/customers",
            element: <RoleGate allow={[roles.tenantAdmin, roles.adviser, roles.complianceOfficer]} />,
            children: [
              { index: true, element: <CustomersListPage /> },
              {
                path: ":id",
                element: <CustomerDetailPage />,
                children: customerPageRoutes,
              },
              {
                element: <RoleGate allow={[roles.tenantAdmin, roles.adviser]} />,
                children: [
                  { path: "new", element: <CreateCustomerPage /> },
                  { path: ":id/accounts/new", element: <CreateAccountPage /> },
                  { path: ":id/bank-accounts/new", element: <AddBankAccountPage /> },
                  { path: ":id/edit", element: <EditCustomerPage /> },
                ],
              },
            ],
          },
          disclosureStatementRoute,
          {
            path: "/advisers",
            element: <RoleGate allow={[roles.tenantAdmin]} />,
            children: [
              { index: true, element: <AdvisersListPage /> },
              { path: "new", element: <CreateAdviserPage /> },
              { path: ":id", element: <AdviserDetailPage /> },
              { path: ":id/edit", element: <EditAdviserPage /> },
              ...adviserStatementRoutes,
            ],
          },
        ],
      },
    ],
  },
];

export const router = createBrowserRouter(appRoutes);
