import { useState } from "react";
import { Messages, Muted, Section, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isNotFound } from "@/features/dueDiligence/problems";
import type { FundUpdateQuarter } from "@/features/fundUpdates/fundUpdatesApi";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { ReleaseDialog, releaseAction, type Releasing } from "@/features/fundUpdates/FundUpdateRelease";
import { stateOfDocument } from "@/features/fundUpdates/fundUpdateText";
import { TableCard } from "@/features/fundUpdates/QuarterEndReturns";
import { notAvailable, useDocumentDownload } from "@/features/fundUpdates/releasedFundUpdate";
import { fundUpdateCode } from "@/features/reports/FundUpdateGenerate";
import { QueuedRun } from "@/features/reports/QueuedRun";
import { reportExecutionStatusTone } from "@/features/reports/reportLabels";
import { problemMessages } from "@/features/reports/reportProblems";
import {
  type ReportCatalogItem,
  type ReportExecution,
  useGetReportExecutionsQuery,
  useGetReportsQuery,
  useRequestReportMutation,
} from "@/features/reports/reportsApi";
import { formatInstant } from "@/shared/time/instant";

/** "Make the Fund Update" (UP17): the document that was asked for is followed under the button as on the Reports page. */
function MakeDocument({ report, quarterEnd }: { report: ReportCatalogItem; quarterEnd: string }) {
  const { fund } = useFundUpdatesPage();
  const [queued, setQueued] = useState<string | null>(null);
  const [messages, setMessages] = useState<string[]>([]);
  const [request, { isLoading }] = useRequestReportMutation();

  async function onMake() {
    setMessages([]);
    setQueued(null);
    try {
      setQueued((await request({ reportId: report.id, parameters: { managedFundId: fund.id, quarterEnd } }).unwrap()).id);
    } catch (error: unknown) {
      const refused = isNotFound(error) ? ["Report is not available."] : problemMessages(error);
      setMessages(refused.length > 0 ? refused : ["The report could not be queued."]);
    }
  }

  return (
    <>
      <div>
        <Button type="button" size="sm" disabled={isLoading} onClick={() => void onMake()}>Make the Fund Update</Button>
      </div>
      <Messages messages={messages} />
      {queued ? <QueuedRun key={queued} executionId={queued} reportName={report.name} historyTo="/reports/history" /> : null}
    </>
  );
}

function DocumentsMade({ documents, quarter }: { documents: ReportExecution[]; quarter: FundUpdateQuarter }) {
  const { refused, download } = useDocumentDownload();
  const [releasing, setReleasing] = useState<Releasing | null>(null);
  const current = quarter.releases.find((release) => release.current);
  return (
    <>
      {refused ? <p className="text-sm">{notAvailable}</p> : null}
      <TableCard>
        <Table aria-label="Documents made">
          <TableHeader>
            <TableRow>
              <TableHead>Made</TableHead>
              <TableHead>Status</TableHead>
              <TableHead>Release</TableHead>
              <TableHead />
            </TableRow>
          </TableHeader>
          <TableBody>
            {documents.map(({ id, created, status }) => (
              <TableRow key={id}>
                <TableCell>{formatInstant(created)}</TableCell>
                <TableCell>
                  <StatusBadge status={status} tone={reportExecutionStatusTone(status)} />
                </TableCell>
                <TableCell className="min-w-28 whitespace-normal">{stateOfDocument(id, quarter.releases)}</TableCell>
                <TableCell>
                  {status === "Succeeded" ? (
                    <div className="flex flex-wrap gap-2">
                      <Button type="button" size="sm" variant="outline" onClick={() => void download(id)}>Download</Button>
                      {id === current?.executionId ? null : (
                        <Button type="button" size="sm" variant="outline" onClick={() => setReleasing({ executionId: id, replaced: current })}>
                          {releaseAction(current)}
                        </Button>
                      )}
                    </div>
                  ) : null}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableCard>
      {releasing ? <ReleaseDialog releasing={releasing} quarter={quarter} onClose={() => setReleasing(null)} /> : null}
    </>
  );
}

/** The documents of this fund and this quarter end among those of the firm (UP18): the server filters by the report only. */
function Documents({ reportId, quarter }: { reportId: string; quarter: FundUpdateQuarter }) {
  const { fund } = useFundUpdatesPage();
  const { data, isError } = useGetReportExecutionsQuery({ scope: "Tenant", page: 1, pageSize: 100, reportId }, { refetchOnMountOrArgChange: true });
  const documents = data?.items.filter(({ parameters }) => parameters.managedFundId === fund.id && parameters.quarterEnd === quarter.quarterEnd);
  return (
    <Section title="Documents made">
      {!documents ? (
        <Muted>{isError ? "The documents could not be read." : "Loading…"}</Muted>
      ) : documents.length === 0 ? (
        <Muted>No document of this quarter end is made yet.</Muted>
      ) : (
        <DocumentsMade documents={documents} quarter={quarter} />
      )}
      <Muted>From the newest 100 documents of the Fund Update that your firm made, for all its funds.</Muted>
    </Section>
  );
}

/** adviser-portal-fund-update "The document" (UP17, UP18), for a TenantAdmin of an Open or a Closed fund. */
export function FundUpdateDocuments({ quarter }: { quarter: FundUpdateQuarter }) {
  const { data: reports, isError } = useGetReportsQuery({ scope: "Tenant" }, { refetchOnMountOrArgChange: true });
  const report = reports?.find((item) => item.code === fundUpdateCode);
  return (
    <>
      <Section title="The document">
        {!reports ? (
          <Muted>{isError ? "The reports of your firm could not be read." : "Loading…"}</Muted>
        ) : !report ? (
          <Muted>The Fund Update is not among the reports of your firm. The platform team grants a report.</Muted>
        ) : (
          <>
            <Muted>
              The Fund Update is one PDF of this fund and this quarter end. It can be made any number of times; each prints the figures and
              the texts as they are then. Read a document before you release it: the platform checks nothing in it.
            </Muted>
            {quarter.ready ? <MakeDocument report={report} quarterEnd={quarter.quarterEnd} /> : null}
          </>
        )}
      </Section>
      {report ? <Documents reportId={report.id} quarter={quarter} /> : null}
    </>
  );
}
