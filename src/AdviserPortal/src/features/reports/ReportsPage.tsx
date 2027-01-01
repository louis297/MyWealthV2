import { useState } from "react";
import { Outlet, useOutletContext } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Page, PageHeading, PageTabs } from "@/components/portal";
import { AdviserBalancesGenerate } from "@/features/reports/AdviserBalancesGenerate";
import { BankReconciliationGenerate } from "@/features/reports/BankReconciliationGenerate";
import { CustodianReconciliationGenerate } from "@/features/reports/CustodianReconciliationGenerate";
import { DueDiligenceRegisterGenerate } from "@/features/reports/DueDiligenceRegisterGenerate";
import { FundsUnderManagementGenerate } from "@/features/reports/FundsUnderManagementGenerate";
import { FundTaxReturnGenerate } from "@/features/reports/FundTaxReturnGenerate";
import { FundUpdateGenerate, fundUpdateCode } from "@/features/reports/FundUpdateGenerate";
import { FundTaxStatementBatchGenerate } from "@/features/reports/FundTaxStatementBatchGenerate";
import { LimitBreachGenerate, limitBreachCode } from "@/features/reports/LimitBreachGenerate";
import { PricingErrorGenerate } from "@/features/reports/PricingErrorGenerate";
import type { QueuedReport } from "@/features/reports/QueuedRun";
import { ReportBatchGenerate } from "@/features/reports/ReportBatchGenerate";
import { ReportCatalog, ReportParametersUnavailable } from "@/features/reports/ReportCatalog";
import { ReportHistory } from "@/features/reports/ReportHistory";
import { ReportSchedules } from "@/features/reports/ReportSchedules";
import { takesBatch, takesTaxYearBatch, useReportCatalog } from "@/features/reports/reportCatalog";
import { canManageBankReconciliations, isComplianceOfficer, roles } from "@/features/session/roles";
import type { ReportScope } from "@/features/reports/reportsApi";

/**
 * compliance-role R13, R23: the scope `/reports` reads. A ComplianceOfficer holds no report of a book, and reads the
 * reports of the firm the server lists, which is the register; every other role reads the book and, with `withFirm`,
 * the firm's.
 */
function pageScope(role: string | null | undefined): ReportScope {
  return isComplianceOfficer(role) ? "Tenant" : "Book";
}

/** What the tabs of `/reports` keep while the user is on another tab (PS26): the report chosen and the run queued. */
type ReportsState = {
  selectedId: string;
  setSelectedId: (id: string) => void;
  queued: QueuedReport | null;
  setQueued: (queued: QueuedReport | null) => void;
};

/**
 * adviser-portal-reports "Reports page"; adviser-portal-page-structure PS19, PS26: the Reports page on the shared page
 * components, with the three views as page tabs, each a route. The header stays above the tabs.
 */
export function ReportsPage() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const [selectedId, setSelectedId] = useState("");
  const [queued, setQueued] = useState<QueuedReport | null>(null);
  const state: ReportsState = { selectedId, setSelectedId, queued, setQueued };

  return (
    <Page>
      <PageHeading
        title="Reports"
        description={isComplianceOfficer(role) ? "These run for the firm." : "These run for an adviser's book."}
      />
      <PageTabs
        label="Reports pages"
        tabs={[
          { to: "/reports", label: "Reports", end: true },
          { to: "/reports/schedules", label: "Schedules" },
          { to: "/reports/history", label: "History" },
          // D123: the batches are a TenantAdmin's.
          ...(role === roles.tenantAdmin ? [{ to: "/reports/batches", label: "Batches" }] : []),
        ]}
      />
      <Outlet context={state} />
    </Page>
  );
}

/** adviser-portal-page-structure PS19: the tab Reports of `/reports`. */
export function ReportsRunTab() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { selectedId, setSelectedId, queued, setQueued } = useOutletContext<ReportsState>();
  const canGenerate = role === roles.adviser || role === roles.tenantAdmin;
  const withFirm = canManageBankReconciliations(role);

  return (
    <ReportCatalog
      scope={pageScope(role)}
      emptyMessage="No reports available."
      selectedId={selectedId}
      onSelectedId={setSelectedId}
      queued={queued}
      historyTo="/reports/history"
      withFirm={withFirm}
      withBatches={withFirm}
      renderSelected={(item) => {
        const onQueued = (id: string) => setQueued({ id, reportId: item.id });
        // D121: a report for the customers who have it on is made by a batch.
        if (takesBatch(item)) {
          return <ReportBatchGenerate key={item.id} reportId={item.id} reportName={item.name} />;
        }
        // adviser-portal-fund-tax-statements TS35: a batch too, of a tax year.
        if (takesTaxYearBatch(item)) {
          return <FundTaxStatementBatchGenerate key={item.id} reportId={item.id} reportName={item.name} />;
        }

        // D52: the bank reconciliation report of the firm asks for the client money account.
        return item.code === "adviser-balances" && canGenerate && role ? (
          <AdviserBalancesGenerate reportId={item.id} role={role} onQueued={onQueued} />
        ) : item.code === "bank-reconciliation" && item.scope === "Tenant" ? (
          <BankReconciliationGenerate reportId={item.id} onQueued={onQueued} />
        ) : item.code === "custodian-reconciliation" && item.scope === "Tenant" ? (
          // D131: the custodian reconciliation report of a safekeeping account, the newest run or one chosen.
          <CustodianReconciliationGenerate key={item.id} reportId={item.id} onQueued={onQueued} />
        ) : item.code === "pricing-error-report" && item.scope === "Tenant" ? (
          // adviser-portal-fund-pricing-errors PE37: one pricing error of a managed fund.
          <PricingErrorGenerate key={item.id} reportId={item.id} onQueued={onQueued} />
        ) : item.code === "fund-tax-return-report" && item.scope === "Tenant" ? (
          // adviser-portal-fund-tax-statements TS37: the return figures of one fund for one tax year.
          <FundTaxReturnGenerate key={item.id} reportId={item.id} onQueued={onQueued} />
        ) : item.code === fundUpdateCode && item.scope === "Tenant" ? (
          // adviser-portal-fund-update UP34: one quarter end of a managed fund.
          <FundUpdateGenerate key={item.id} reportId={item.id} onQueued={onQueued} />
        ) : item.code === limitBreachCode && item.scope === "Tenant" ? (
          // adviser-portal-fund-limits FL28: the breaches of one fund in one quarter.
          <LimitBreachGenerate key={item.id} reportId={item.id} onQueued={onQueued} />
        ) : item.code === "due-diligence-register" && item.scope === "Tenant" ? (
          // D132: the register of the firm, for the year that ends on a day.
          <DueDiligenceRegisterGenerate key={item.id} reportId={item.id} onQueued={onQueued} />
        ) : (item.code === "funds-under-management" || item.code === "fee-income") && item.scope === "Tenant" ? (
          // D129, D130: the funds under management or the fee income of the firm, for a period.
          <FundsUnderManagementGenerate key={item.id} reportId={item.id} onQueued={onQueued} />
        ) : (
          <ReportParametersUnavailable />
        );
      }}
    />
  );
}

/** PS19: the tab Schedules of `/reports`. */
export function ReportsSchedulesTab() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const withFirm = canManageBankReconciliations(role);
  const scope = pageScope(role);
  const { data: reports = [] } = useReportCatalog(scope, withFirm, withFirm);
  return <ReportSchedules reports={reports} scope={scope} role={role ?? ""} withFirm={withFirm} withBatches={withFirm} />;
}

/** PS19: the tab History of `/reports`. */
export function ReportsHistoryTab() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return <ReportHistory scope={pageScope(role)} withFirm={canManageBankReconciliations(role)} />;
}
