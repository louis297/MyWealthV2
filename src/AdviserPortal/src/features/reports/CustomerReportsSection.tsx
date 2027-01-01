import { useState } from "react";
import { useAppSelector } from "@/app/hooks";
import type { QueuedReport } from "@/features/reports/QueuedRun";
import { CustomerAutomaticReports } from "@/features/reports/CustomerAutomaticReports";
import { CustomerFifGenerate } from "@/features/reports/CustomerFifGenerate";
import { CustomerPerformanceGenerate } from "@/features/reports/CustomerPerformanceGenerate";
import { CustomerStatementGenerate } from "@/features/reports/CustomerStatementGenerate";
import { CustomerTransactionsGenerate } from "@/features/reports/CustomerTransactionsGenerate";
import { FundTaxStatementGenerate } from "@/features/reports/FundTaxStatementGenerate";
import { ReportCatalog, ReportParametersUnavailable } from "@/features/reports/ReportCatalog";
import { ReportHistory } from "@/features/reports/ReportHistory";
import { ReportSchedules } from "@/features/reports/ReportSchedules";
import { fundTaxStatementCode } from "@/features/reports/reportCatalog";
import { useGetReportsQuery } from "@/features/reports/reportsApi";

/** The reports whose form is one tax year: the FIF Report (D114) and the Tax Year Income Summary (D115). */
const taxYearReportCodes = ["customer-fif", "customer-income-summary"];

export function CustomerReportsSection({ customerId }: { customerId: string }) {
  const role = useAppSelector((state) => state.session.currentUser?.role) ?? "";
  const [selectedId, setSelectedId] = useState("");
  const [queued, setQueued] = useState<QueuedReport | null>(null);
  const { data: reports = [] } = useGetReportsQuery({ scope: "Customer" });

  return (
    <ReportCatalog
      scope="Customer"
      title="h2"
      note="These run for this customer."
      emptyMessage="No reports available for this customer."
      selectedId={selectedId}
      onSelectedId={setSelectedId}
      queued={queued}
      historyTo="#report-history"
      renderSelected={(item) => {
        const onQueued = (id: string) => setQueued({ id, reportId: item.id });
        return item.code === "customer-transactions" ? (
          <CustomerTransactionsGenerate reportId={item.id} customerId={customerId} onQueued={onQueued} />
        ) : taxYearReportCodes.includes(item.code) ? (
          <CustomerFifGenerate key={item.id} reportId={item.id} customerId={customerId} onQueued={onQueued} />
        ) : item.code === fundTaxStatementCode ? (
          <FundTaxStatementGenerate key={item.id} reportId={item.id} customerId={customerId} onQueued={onQueued} />
        ) : item.code === "customer-performance" ? (
          <CustomerPerformanceGenerate key={item.id} reportId={item.id} customerId={customerId} onQueued={onQueued} />
        ) : item.code === "customer-statement" ? (
          <CustomerStatementGenerate key={item.id} reportId={item.id} customerId={customerId} onQueued={onQueued} />
        ) : (
          <ReportParametersUnavailable />
        );
      }}
    >
      <CustomerAutomaticReports customerId={customerId} role={role} />
      <ReportSchedules
        reports={reports}
        scope="Customer"
        customerId={customerId}
        role={role}
      />
      <ReportHistory scope="Customer" customerId={customerId} />
    </ReportCatalog>
  );
}
