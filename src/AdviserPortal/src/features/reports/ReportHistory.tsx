import { useState } from "react";
import { FilterBar, Muted, SelectField, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Button } from "@/components/ui/button";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  useGetReportExecutionsQuery,
  useGetReportsQuery,
  type ReportScope,
} from "@/features/reports/reportsApi";
import { FundOfReturn, namesFundOfReturn } from "@/features/reports/FundTaxReturnGenerate";
import { FundOfUpdate, fundUpdateCode } from "@/features/reports/FundUpdateGenerate";
import { FundOfLimitBreaches, limitBreachCode } from "@/features/reports/LimitBreachGenerate";
import { namesReconciledAccount, ReconciledAccountParameters } from "@/features/reports/reconciledAccounts";
import { downloadExecution } from "@/features/reports/reportDownload";
import { hasFirmReport, runsByPerson } from "@/features/reports/reportCatalog";
import {
  dueDiligenceRegisterCode,
  parametersSummary,
  registerParametersSummary,
  reportExecutionStatusTone,
  reportFor,
} from "@/features/reports/reportLabels";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

export function ReportHistory({
  scope,
  customerId,
  withFirm = false,
}: {
  scope: ReportScope;
  /** The runs of this Customer only (reports R18; adviser-portal-page-structure PS24). */
  customerId?: string;
  withFirm?: boolean;
}) {
  const [page, setPage] = useState(1);
  const [reportId, setReportId] = useState("");
  const [shown, setShown] = useState<ReportScope>(scope);
  const [downloadError, setDownloadError] = useState(false);
  const firm = useGetReportsQuery({ scope: "Tenant" }, { skip: !withFirm });
  // PS25: the runs are read by scope and are paged, so a TenantAdmin of a firm with a report of its own chooses one.
  const forFilter = withFirm && hasFirmReport(firm.data);
  const catalog = useGetReportsQuery({ scope: shown });
  const history = useGetReportExecutionsQuery({ scope: shown, page, reportId: reportId || undefined, customerId });
  const rows = history.data?.items ?? [];
  const codeOf = (id: string) => catalog.data?.find((report) => report.id === id)?.code;

  async function onDownload(id: string) {
    setDownloadError(false);
    setDownloadError(!(await downloadExecution(id)));
  }

  return (
    <section id="report-history" className="flex w-full flex-col gap-3 text-sm">
      <h2 className="text-base font-medium">History</h2>
      <FilterBar>
        {forFilter ? (
          <SelectField
            id="history-for"
            label="For"
            value={shown}
            onChange={(event) => {
              setShown(event.target.value as ReportScope);
              setReportId("");
              setPage(1);
            }}
          >
            <SelectItem value={scope}>{reportFor(scope)}</SelectItem>
            <SelectItem value="Tenant">{reportFor("Tenant")}</SelectItem>
          </SelectField>
        ) : null}
        <SelectField
          id={`history-report-${scope}`}
          label="Report"
          value={reportId}
          onChange={(event) => {
            setReportId(event.target.value);
            setPage(1);
          }}
        >
          <SelectItem value="">All</SelectItem>
          {catalog.data?.filter(runsByPerson).map((item) => (
            <SelectItem key={item.id} value={item.id}>
              {item.name}
            </SelectItem>
          ))}
        </SelectField>
      </FilterBar>
      {history.isLoading ? <Muted>Loading history…</Muted> : null}
      {history.isError ? (
        <div className="flex flex-col items-start gap-2">
          <p>History could not be loaded.</p>
          <Button type="button" variant="outline" size="sm" onClick={() => void history.refetch()}>
            Retry
          </Button>
        </div>
      ) : null}
      {!history.isLoading && !history.isError && rows.length === 0 ? <Muted>No runs yet.</Muted> : null}
      {downloadError ? <p>Download not available.</p> : null}
      {rows.length > 0 ? (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="History">
              <TableHeader>
                <TableRow>
                  <TableHead>Report</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead>Trigger</TableHead>
                  <TableHead>Created</TableHead>
                  <TableHead>Parameters</TableHead>
                  <TableHead>As of</TableHead>
                  <TableHead />
                </TableRow>
              </TableHeader>
              <TableBody>
                {rows.map((item) => (
                  <TableRow key={item.id}>
                    <TableCell>{item.reportName}</TableCell>
                    <TableCell>
                      <StatusBadge status={item.status} tone={reportExecutionStatusTone(item.status)} />
                    </TableCell>
                    <TableCell>{item.triggerKind}</TableCell>
                    <TableCell>{item.created.slice(0, 10)}</TableCell>
                    <TableCell>
                      {namesReconciledAccount(item.parameters) ? (
                        <ReconciledAccountParameters parameters={item.parameters} />
                      ) : namesFundOfReturn(item.parameters) ? (
                        // adviser-portal-fund-tax-statements TS37.
                        <FundOfReturn parameters={item.parameters} />
                      ) : codeOf(item.reportId) === fundUpdateCode ? (
                        // adviser-portal-fund-update UP34.
                        <FundOfUpdate parameters={item.parameters} />
                      ) : codeOf(item.reportId) === limitBreachCode ? (
                        // adviser-portal-fund-limits FL29.
                        <FundOfLimitBreaches parameters={item.parameters} />
                      ) : codeOf(item.reportId) === dueDiligenceRegisterCode ? (
                        // D132: the year of a run of the Due Diligence Register.
                        registerParametersSummary(item.parameters)
                      ) : (
                        (parametersSummary(item.parameters) ?? "")
                      )}
                    </TableCell>
                    <TableCell>{item.asOf ? formatInstant(item.asOf) : ""}</TableCell>
                    <TableCell className="text-right">
                      {item.status === "Succeeded" ? (
                        <Button type="button" variant="outline" size="sm" onClick={() => void onDownload(item.id)}>
                          Download
                        </Button>
                      ) : null}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      ) : null}
      {history.data ? (
        <Pager page={page} pageSize={20} totalCount={history.data.totalCount} onPage={setPage} />
      ) : null}
    </section>
  );
}
