import { useState } from "react";
import type { QueuedReport } from "@/features/reports/QueuedRun";
import { BankReconciliationGenerate } from "@/features/reports/BankReconciliationGenerate";
import { ReportCatalog, ReportParametersUnavailable } from "@/features/reports/ReportCatalog";
import { ReportHistory } from "@/features/reports/ReportHistory";
import { ReportSchedules } from "@/features/reports/ReportSchedules";
import { useGetReportsQuery } from "@/features/reports/reportsApi";

/** D52: the Tenant-scoped reports of a TenantAdmin, under "Firm reports". Shown only when the firm has one. */
export function FirmReportsSection({ role }: { role: string }) {
  const [selectedId, setSelectedId] = useState("");
  const [queued, setQueued] = useState<QueuedReport | null>(null);
  const { data = [] } = useGetReportsQuery({ scope: "Tenant" });
  const reports = data.filter((item) => item.scope === "Tenant");
  const selected = reports.find((item) => item.id === selectedId) ?? null;

  if (reports.length === 0) {
    return null;
  }

  return (
    <section className="flex flex-col gap-3">
      <h2 className="text-base font-medium">Firm reports</h2>
      <ReportCatalog
        scope="Tenant"
        label="Firm reports"
        emptyMessage="No firm reports available."
        selectedId={selectedId}
        onSelectedId={setSelectedId}
        queued={queued}
        historyTo="#report-history"
        renderSelected={(item) =>
          item.code === "bank-reconciliation" ? (
            <BankReconciliationGenerate reportId={item.id} onQueued={(id) => setQueued({ id, reportId: item.id })} />
          ) : (
            <ReportParametersUnavailable />
          )
        }
      />
      <ReportSchedules reports={reports} scope="Tenant" selected={selected} role={role} />
      <ReportHistory scope="Tenant" />
    </section>
  );
}
