import type { ReactNode } from "react";
import { Muted } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { QueuedRun, type QueuedReport } from "@/features/reports/QueuedRun";
import { hasFirmReport, useReportCatalog } from "@/features/reports/reportCatalog";
import { reportForItem } from "@/features/reports/reportLabels";
import type { ReportCatalogItem, ReportScope } from "@/features/reports/reportsApi";

export function ReportParametersUnavailable() {
  return (
    <div className="flex flex-col items-start gap-2">
      <p className="text-sm">parameters not available in this version</p>
      <Button type="button" size="sm" disabled>
        Generate now
      </Button>
    </div>
  );
}

/**
 * adviser-portal-page-structure PS20: the reports the user can run, as a list. Each row has the name of the report,
 * what it shows and "Run". "Run" shows the form of that report under the list, with the report named above it.
 */
export function ReportCatalog({
  scope,
  title,
  label,
  note,
  emptyMessage,
  selectedId,
  onSelectedId,
  renderSelected,
  queued,
  historyTo,
  withFirm,
  withBatches,
  children,
}: {
  scope: ReportScope;
  title?: "h1" | "h2";
  /** The name of the list; "Reports" unless a page shows more than one list. */
  label?: string;
  note?: string;
  emptyMessage: string;
  selectedId: string;
  onSelectedId: (id: string) => void;
  renderSelected?: (item: ReportCatalogItem) => ReactNode;
  /** The run queued from the form, shown under it while its report is the one chosen (PS23). */
  queued?: QueuedReport | null;
  /** Where the link of the run queued goes: the History of the place. */
  historyTo: string;
  /** The reports of the firm too, with the column For (PS25). */
  withFirm?: boolean;
  /** The reports that take a batch too, last, with the column For (D121). */
  withBatches?: boolean;
  children?: ReactNode;
}) {
  const { data, isLoading, isError, refetch } = useReportCatalog(scope, withFirm, withBatches);
  // The column is of `/reports` (PS25). On the page of a customer every report is for that customer.
  const forColumn = scope !== "Customer" && hasFirmReport(data);
  const Title = title ?? "h2";
  const titleClass = title === "h1" ? "text-lg font-semibold tracking-tight" : "text-base font-medium";
  // The report run is named one level under the title of the section, or as a section of the page.
  const Named = title ? "h3" : "h2";
  const selected = data?.find((item) => item.id === selectedId) ?? null;

  return (
    <section className="flex flex-col gap-3">
      {title ? (
        <div className="space-y-1">
          <Title className={titleClass}>Reports</Title>
          <p className="text-sm text-muted-foreground">{note}</p>
        </div>
      ) : null}
      {isLoading ? <Muted>Loading reports…</Muted> : null}
      {isError ? (
        <div className="flex flex-col items-start gap-2 text-sm">
          <p>Reports could not be loaded.</p>
          <Button type="button" variant="outline" size="sm" onClick={() => void refetch()}>
            Retry
          </Button>
        </div>
      ) : null}
      {!isLoading && !isError && data && data.length === 0 ? <Muted>{emptyMessage}</Muted> : null}
      {data && data.length > 0 ? (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table aria-label={label ?? "Reports"}>
                <TableHeader>
                  <TableRow>
                    <TableHead>Report</TableHead>
                    <TableHead>What it shows</TableHead>
                    {forColumn ? <TableHead>For</TableHead> : null}
                    <TableHead />
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {data.map((item) => (
                    <TableRow key={item.id} data-state={item.id === selectedId ? "selected" : undefined}>
                      <TableCell className="font-medium">{item.name}</TableCell>
                      <TableCell className="whitespace-normal text-muted-foreground">{item.function}</TableCell>
                      {forColumn ? <TableCell>{reportForItem(item)}</TableCell> : null}
                      <TableCell className="text-right">
                        <Button type="button" variant="outline" size="sm" onClick={() => onSelectedId(item.id)}>
                          Run
                        </Button>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          {selected ? (
            <section className="flex flex-col gap-2">
              <Named className="text-sm font-semibold">{selected.name}</Named>
              {renderSelected ? renderSelected(selected) : null}
              {queued && queued.reportId === selected.id ? (
                <QueuedRun key={queued.id} executionId={queued.id} reportName={selected.name} historyTo={historyTo} />
              ) : null}
            </section>
          ) : null}
        </>
      ) : null}
      {children}
    </section>
  );
}
