import { type FormEvent, useEffect, useRef, useState } from "react";
import { useAppSelector } from "@/app/hooks";
import { CheckField, Messages, Muted, Page, PageHeading, Section, SelectField, StatusBadge, type StatusTone, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { NoticesPanel } from "@/features/reports/NoticesPanel";
import { type PeriodChoice, type PeriodDates, periodChoices, periodDates, periodLine } from "@/features/reports/performancePeriod";
import { downloadExecution, runsByPerson } from "@/features/reports/reportDownload";
import { type StatementChoice, statementChoices, statementDates } from "@/features/reports/statementPeriod";
import {
  useGetCustomerTaxYearQuery,
  useGetExecutionQuery,
  useGetExecutionsQuery,
  useGetReportsQuery,
  useRequestReportMutation,
} from "@/features/reports/reportsApi";
import { lastFinalDay } from "@/shared/time/days";
import { isTaxYearClosed, reportableTaxYears, taxYearLabel } from "@/shared/time/taxYears";

const customerTransactions = "customer-transactions";
/** The reports whose form is one tax year: the FIF Report (C50) and the Tax Year Income Summary (C52). */
const taxYearReports = ["customer-fif", "customer-income-summary"];
/** The report whose form is a tax year with no mark of a closed one (customer-portal-fund-tax C172): a quarter whose tax was applied
 * never changes, so the close of a tax year says nothing about it. */
const fundTaxStatement = "customer-fund-tax-statement";
/** The report whose form is the period form (C88). */
const performanceReport = "customer-performance";
/** The report whose form is the statement form (C99). */
const statementReport = "customer-statement";

/** C88, C99: the period of a Performance Report or a Customer Statement run, as D116 writes it. */
function periodSummary(parameters: Record<string, unknown> | undefined): string | null {
  if (!parameters) {
    return null;
  }
  const dates: PeriodDates = {
    from: typeof parameters.from === "string" ? parameters.from : undefined,
    to: typeof parameters.to === "string" ? parameters.to : undefined,
  };
  if (dates.from && dates.to) {
    return `${dates.from} to ${dates.to}`;
  }
  return dates.from ? `From ${dates.from}` : dates.to ? null : "Since the first day";
}

/** customer-portal-fund-tax C174: the tax year of a run of the Fund Tax Statement. */
function taxYearSummary(parameters: Record<string, unknown> | undefined): string | null {
  return typeof parameters?.taxYear === "number" ? `Tax year ${parameters.taxYear}` : null;
}

/** The messages of a 400 problem body, or none. */
function problemMessages(error: unknown): string[] {
  if (typeof error !== "object" || error === null || !("data" in error)) {
    return [];
  }
  const data = (error as { data?: { errors?: Record<string, string[]> } }).data;
  return data?.errors ? Object.values(data.errors).flat() : [];
}

/** customer-portal-look C84: what the status of a report run asks of the Customer. */
function runTone(status: string): StatusTone {
  switch (status) {
    case "Queued":
    case "Running":
      return "progress";
    case "Succeeded":
      return "done";
    case "Failed":
      return "failed";
    default:
      return "neutral";
  }
}

export function ReportsPage() {
  const me = useAppSelector((state) => state.session.currentUser);
  const reports = useGetReportsQuery();
  // C7, C100: a report made by an event is in neither the dropdown nor the report select of History.
  const listed = reports.data?.filter(runsByPerson);
  const [selectedId, setSelectedId] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [includeClosedAccounts, setIncludeClosedAccounts] = useState(false);
  const [taxYears] = useState(() => reportableTaxYears());
  const [taxYear, setTaxYear] = useState(taxYears.length > 0 ? String(taxYears[0]) : "");
  const [lastFinal] = useState(() => lastFinalDay());
  const [period, setPeriod] = useState<PeriodChoice>("last-12-months");
  const [periodFrom, setPeriodFrom] = useState("");
  const [periodTo, setPeriodTo] = useState("");
  const [statementPeriod, setStatementPeriod] = useState<StatementChoice>("last-quarter");
  const [statementFrom, setStatementFrom] = useState("");
  const [statementTo, setStatementTo] = useState("");
  const [messages, setMessages] = useState<string[]>([]);
  const [queuedId, setQueuedId] = useState<string | null>(null);
  const [historyReportId, setHistoryReportId] = useState("");
  const [page, setPage] = useState(1);
  const [requestReport, requestState] = useRequestReportMutation();
  const history = useGetExecutionsQuery({ page, reportId: historyReportId || undefined });
  const polled = useGetExecutionQuery(queuedId ?? "", { skip: !queuedId });
  // C60: the close date is read once, when a tax year report is first selected after the page opened, from the tax
  // year read of the latest tax year of the form. While it has not answered, or when it failed, nothing is marked.
  const [closeDateAsked, setCloseDateAsked] = useState(false);
  const closeDate = useGetCustomerTaxYearQuery(
    { customerId: me?.id ?? "", taxYear: taxYears[0] ?? 0 },
    { skip: !closeDateAsked || !me || taxYears.length === 0 },
  );
  const selected = reports.data?.find((item) => item.id === selectedId);
  const transactions = selected?.code === customerTransactions;
  const fundTaxForm = selected?.code === fundTaxStatement;
  const markedForm = selected !== undefined && taxYearReports.includes(selected.code);
  const taxYearForm = markedForm || fundTaxForm;
  const closedThrough = !markedForm || closeDate.isError ? undefined : closeDate.currentData?.closedThrough;
  const periodForm = selected?.code === performanceReport;
  const statementForm = selected?.code === statementReport;
  const known = transactions || taxYearForm || periodForm || statementForm;
  const choosingStatementDates = statementPeriod === "choose-dates";
  const statementDays: PeriodDates = choosingStatementDates
    ? { from: statementFrom || undefined, to: statementTo || undefined }
    : statementDates(statementPeriod, lastFinal);
  const choosingDates = period === "choose-dates";
  const dates: PeriodDates = choosingDates
    ? { from: periodFrom || undefined, to: periodTo || undefined }
    : periodDates(period, lastFinal);
  const periodReportIds = new Set(
    reports.data?.filter((item) => item.code === performanceReport || item.code === statementReport).map((item) => item.id) ?? [],
  );
  const fundTaxStatementId = reports.data?.find((item) => item.code === fundTaxStatement)?.id;
  const attempts = useRef(0);
  const refetchExecution = polled.refetch;

  useEffect(() => {
    attempts.current = 0;
  }, [queuedId]);

  useEffect(() => {
    if (!queuedId || !polled.data) {
      return;
    }
    if (polled.data.status === "Succeeded" || polled.data.status === "Failed" || attempts.current >= 30) {
      return;
    }
    const timer = window.setTimeout(() => {
      attempts.current += 1;
      void refetchExecution();
    }, 2000);
    return () => window.clearTimeout(timer);
  }, [queuedId, polled.data, refetchExecution]);

  async function onGenerate(event: FormEvent) {
    event.preventDefault();
    if (!me || !selected) {
      return;
    }
    if (transactions && to < from) {
      setMessages(["To must be on or after from."]);
      return;
    }
    try {
      const created = await requestReport({
        reportId: selected.id,
        parameters: taxYearForm
          ? { customerId: me.id, taxYear: Number(taxYear) }
          : periodForm
            ? { customerId: me.id, ...dates }
            : statementForm
              ? { customerId: me.id, ...statementDays }
            : {
              customerId: me.id,
              from,
              to,
              includeClosedAccounts,
            },
      }).unwrap();
      setMessages([]);
      setQueuedId(created.id);
    } catch (error: unknown) {
      const status = typeof error === "object" && error !== null && "status" in error
        ? (error as { status?: number }).status
        : undefined;
      const problems = status === 400 ? problemMessages(error) : [];
      setMessages(problems.length > 0 ? problems : [status === 404 ? "Not found" : "Report is not available."]);
    }
  }

  async function onDownload(id: string) {
    if (!(await downloadExecution(id))) {
      setMessages(["Download not available."]);
    }
  }

  return (
    <Page>
      <PageHeading title="Reports" />
      {reports.isLoading ? <Muted>Loading session…</Muted> : null}
      {listed && listed.length === 0 ? <Muted>No reports available.</Muted> : null}
      {listed && listed.length > 0 ? (
        <SelectField
          id="report"
          label="Report"
          value={selectedId}
          onChange={(event) => {
            setSelectedId(event.target.value);
            const code = reports.data?.find((item) => item.id === event.target.value)?.code;
            if (code && taxYearReports.includes(code)) {
              setCloseDateAsked(true);
            }
          }}
        >
          <SelectItem value="">Select a report</SelectItem>
          {listed.map((item) => (
            <SelectItem key={item.id} value={item.id}>{item.name}</SelectItem>
          ))}
        </SelectField>
      ) : null}
      {selected && !known ? <p>parameters not available in this version</p> : null}
      {selected && known ? (
        <form className="flex w-full max-w-sm flex-col gap-3" onSubmit={(event) => void onGenerate(event)}>
          <Messages messages={messages} />
          {taxYearForm ? (
            <SelectField
              id="report-tax-year"
              label="Tax year"
              required
              value={taxYear}
              onChange={(event) => setTaxYear(event.target.value)}
            >
              {taxYears.map((year) => (
                <SelectItem key={year} value={String(year)}>
                  {closedThrough !== undefined && isTaxYearClosed(year, closedThrough)
                    ? `${taxYearLabel(year)}, closed`
                    : taxYearLabel(year)}
                </SelectItem>
              ))}
            </SelectField>
          ) : null}
          {fundTaxForm ? (
            <Muted>
              The statement can be made once each fund has applied its tax through the end of the tax year. It covers all your
              accounts.
            </Muted>
          ) : null}
          {closedThrough !== undefined && taxYear !== "" ? (
            <Muted>
              {isTaxYearClosed(Number(taxYear), closedThrough)
                ? "Closed: your adviser's firm has closed its records for this tax year. While they stay closed, no transaction of this tax year can be added, changed or removed."
                : "Not closed yet: your adviser's firm can still add or correct transactions of this tax year, so a report made later can differ."}
            </Muted>
          ) : null}
          {periodForm ? (
            <>
              <SelectField
                id="report-period"
                label="Period"
                required
                value={period}
                onChange={(event) => setPeriod(event.target.value as PeriodChoice)}
              >
                {periodChoices.map((choice) => (
                  <SelectItem key={choice.value} value={choice.value}>{choice.label}</SelectItem>
                ))}
              </SelectField>
              {choosingDates ? (
                <>
                  <TextField
                    id="report-period-from"
                    label="From"
                    type="date"
                    required
                    max={lastFinal}
                    value={periodFrom}
                    onChange={(event) => setPeriodFrom(event.target.value)}
                  />
                  <TextField
                    id="report-period-to"
                    label="To"
                    type="date"
                    required
                    max={lastFinal}
                    value={periodTo}
                    onChange={(event) => setPeriodTo(event.target.value)}
                  />
                </>
              ) : null}
              {!choosingDates || (periodFrom && periodTo) ? <Muted>{periodLine(dates)}</Muted> : null}
            </>
          ) : null}
          {statementForm ? (
            <>
              <SelectField
                id="report-statement-period"
                label="Period"
                required
                value={statementPeriod}
                onChange={(event) => setStatementPeriod(event.target.value as StatementChoice)}
              >
                {statementChoices.map((choice) => (
                  <SelectItem key={choice.value} value={choice.value}>{choice.label}</SelectItem>
                ))}
              </SelectField>
              {choosingStatementDates ? (
                <>
                  <TextField
                    id="report-statement-from"
                    label="From"
                    type="date"
                    required
                    max={lastFinal}
                    value={statementFrom}
                    onChange={(event) => setStatementFrom(event.target.value)}
                  />
                  <TextField
                    id="report-statement-to"
                    label="To"
                    type="date"
                    required
                    max={lastFinal}
                    value={statementTo}
                    onChange={(event) => setStatementTo(event.target.value)}
                  />
                </>
              ) : null}
              {statementDays.from && statementDays.to ? <Muted>{`${statementDays.from} to ${statementDays.to}`}</Muted> : null}
            </>
          ) : null}
          {transactions ? (
            <>
              <TextField
                id="report-from"
                label="From"
                type="date"
                required
                value={from}
                onChange={(event) => setFrom(event.target.value)}
              />
              <TextField
                id="report-to"
                label="To"
                type="date"
                required
                value={to}
                onChange={(event) => setTo(event.target.value)}
              />
              <CheckField
                checked={includeClosedAccounts}
                onChange={(event) => setIncludeClosedAccounts(event.target.checked)}
              >
                Include closed accounts
              </CheckField>
            </>
          ) : null}
          <Button type="submit" disabled={requestState.isLoading}>Generate</Button>
        </form>
      ) : null}
      {polled.data?.status === "Succeeded" && queuedId ? (
        <Button type="button" onClick={() => void onDownload(queuedId)}>Download</Button>
      ) : null}
      {polled.data?.status === "Failed" ? (
        <div>
          <StatusBadge status="Failed" tone="failed" />
        </div>
      ) : null}
      <Section title="History">
        <SelectField
          id="history-report"
          label="History report"
          value={historyReportId}
          onChange={(event) => {
            setHistoryReportId(event.target.value);
            setPage(1);
          }}
        >
          <SelectItem value="">All reports</SelectItem>
          {listed?.map((item) => (
            <SelectItem key={item.id} value={item.id}>{item.name}</SelectItem>
          ))}
        </SelectField>
        {history.data && history.data.items.length === 0 ? <Muted>No history.</Muted> : null}
        <ul className="flex flex-col gap-2">
          {history.data?.items.map((item) => (
            <li key={item.id} className="flex items-center gap-2 text-sm">
              <StatusBadge status={item.status} tone={runTone(item.status)} />
              {periodReportIds.has(item.reportId) ? <span>{periodSummary(item.parameters)}</span> : null}
              {item.reportId === fundTaxStatementId ? <span>{taxYearSummary(item.parameters)}</span> : null}
              {item.status === "Succeeded" ? (
                <Button type="button" size="sm" variant="outline" onClick={() => void onDownload(item.id)}>
                  Download
                </Button>
              ) : null}
            </li>
          ))}
        </ul>
        {history.data && history.data.totalCount > history.data.pageSize ? (
          <Button type="button" variant="outline" onClick={() => setPage((current) => current + 1)}>Next</Button>
        ) : null}
      </Section>
      <NoticesPanel reports={reports.data ?? []} />
    </Page>
  );
}
