import { useState } from "react";
import { Outlet, useOutletContext } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Page, PageHeading, PageTabs } from "@/components/portal";
import { AdviserBalancesGenerate } from "@/features/reports/AdviserBalancesGenerate";
import { FirmReportsSection } from "@/features/reports/FirmReportsSection";
import type { QueuedReport } from "@/features/reports/QueuedRun";
import { ReportCatalog, ReportParametersUnavailable } from "@/features/reports/ReportCatalog";
import { ReportHistory } from "@/features/reports/ReportHistory";
import { ReportSchedules } from "@/features/reports/ReportSchedules";
import { useGetReportsQuery } from "@/features/reports/reportsApi";
import { canManageBankReconciliations, roles } from "@/features/session/roles";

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
      <PageHeading title="Reports" description="These run for an adviser's book." />
      <PageTabs
        label="Reports pages"
        tabs={[
          { to: "/reports", label: "Reports", end: true },
          { to: "/reports/schedules", label: "Schedules" },
          { to: "/reports/history", label: "History" },
        ]}
      />
      <Outlet context={state} />
      {canManageBankReconciliations(role) && role ? <FirmReportsSection role={role} /> : null}
    </Page>
  );
}

/** adviser-portal-page-structure PS19: the tab Reports of `/reports`. */
export function ReportsRunTab() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { selectedId, setSelectedId, queued, setQueued } = useOutletContext<ReportsState>();
  const canGenerate = role === roles.adviser || role === roles.tenantAdmin;

  return (
    <ReportCatalog
      scope="Book"
      emptyMessage="No reports available."
      selectedId={selectedId}
      onSelectedId={setSelectedId}
      queued={queued}
      historyTo="/reports/history"
      renderSelected={(item) =>
        item.code === "adviser-balances" && canGenerate && role ? (
          <AdviserBalancesGenerate reportId={item.id} role={role} onQueued={(id) => setQueued({ id, reportId: item.id })} />
        ) : (
          <ReportParametersUnavailable />
        )
      }
    />
  );
}

/** PS19: the tab Schedules of `/reports`. */
export function ReportsSchedulesTab() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { data: reports = [] } = useGetReportsQuery({ scope: "Book" });
  return <ReportSchedules reports={reports} scope="Book" selected={null} role={role ?? ""} />;
}

/** PS19: the tab History of `/reports`. */
export function ReportsHistoryTab() {
  return <ReportHistory scope="Book" />;
}
