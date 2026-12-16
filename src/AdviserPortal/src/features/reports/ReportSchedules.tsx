import { type FormEvent, useState } from "react";
import { CheckField, FilterBar, FormActions, Messages, Muted, SelectField, StatusBadge, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAdvisersQuery } from "@/features/advisers/advisersApi";
import { ClientMoneyAccountField } from "@/features/reports/BankReconciliationGenerate";
import {
  CustodianReportParameters,
  namesSafekeepingAccount,
  SafekeepingAccountField,
} from "@/features/reports/CustodianReconciliationGenerate";
import {
  fromCron,
  fromPeriodCron,
  humaniseCron,
  isSchedulePeriod,
  schedulePeriods,
  schedulePeriodUnits,
  toCron,
  toPeriodCron,
  type CronPreset,
  type SchedulePeriod,
} from "@/features/reports/cron";
import { hasFirmReport, takesBatch } from "@/features/reports/reportCatalog";
import {
  balancesAtEndOf,
  dueDiligenceRegisterCode,
  reportFor,
  reportForItem,
  reportScheduleStatus,
  scheduleParametersSummary,
  schedulePeriodLabels,
} from "@/features/reports/reportLabels";
import {
  useCreateReportScheduleMutation,
  useDisableReportScheduleMutation,
  useGetReportSchedulesQuery,
  useUpdateReportScheduleMutation,
  type ReportCatalogItem,
  type ReportParameters,
  type ReportSchedule,
  type ReportScope,
} from "@/features/reports/reportsApi";
import { roles } from "@/features/session/roles";
import { problemMessages } from "@/features/statementLines/statementLineLabels";

function isStatus(error: unknown, status: number) {
  return typeof error === "object" && error !== null && "status" in error && error.status === status;
}

function allowsScheduled(report: ReportCatalogItem | undefined) {
  return report?.allowedTriggers.includes("scheduled") ?? false;
}

/** D119: the reports of a Customer whose schedule names a schedule period and no dates. */
const periodReportCodes = ["customer-transactions", "customer-performance", "customer-statement"];

/** D129, D130: the reports of the firm whose schedule sends `{ period }` and no other parameter. */
const firmPeriodReportCodes = ["funds-under-management", "fee-income"];

/** D119, D120: the reports whose schedule sends `{ customerId, period }` and no other parameter. */
const periodOnlyReportCodes = ["customer-performance", "customer-statement"];

/** D120: the period a new schedule of the report opens with. */
function openingPeriod(report: ReportCatalogItem | undefined): SchedulePeriod {
  return report?.code === "customer-statement" ? "LastQuarter" : "LastMonth";
}

/** D131: a new schedule of the Custodian Reconciliation Report opens after the daily reconciliation of 17:10 UTC;
 * D132: one of the Due Diligence Register at 02:00. */
function openingTime(report: ReportCatalogItem | undefined): string {
  return report?.code === "custodian-reconciliation" ? "17:30" : report?.code === dueDiligenceRegisterCode ? "02:00" : "09:00";
}

/** D132: a new schedule of the Due Diligence Register opens with "Yearly, on 1 July". */
function openingPreset(report: ReportCatalogItem | undefined): CronPreset {
  return report?.code === dueDiligenceRegisterCode ? "yearly" : "daily";
}

/** D119: the days of the month a schedule period may run on; on the 3rd the last day of a period has final prices. */
const runDays = Array.from({ length: 26 }, (_, index) => index + 3);

/** D119: "At the time it runs" in the select Balances, which sends no period. */
const balancesNow = "now";

/** The form that is open under the table: a new schedule, or the schedule of a row. */
type OpenForm = { kind: "new" } | { kind: "edit"; schedule: ReportSchedule };

/**
 * adviser-portal-page-structure PS21: the schedules as a table, Report, Frequency, Parameters, Status and the actions
 * of a row. The select Report filters the table and does nothing else. "New schedule" opens the form under the table,
 * and Edit opens it for its row.
 */
export function ReportSchedules({
  reports,
  scope,
  customerId,
  role,
  withFirm = false,
  withBatches = false,
}: {
  reports: ReportCatalogItem[];
  scope: ReportScope;
  customerId?: string;
  role: string;
  /** The schedules of the firm too, with the column For (PS25). */
  withFirm?: boolean;
  /** The schedules for every Customer too, with the column For (D122). */
  withBatches?: boolean;
}) {
  const own = useGetReportSchedulesQuery({ scope, customerId });
  const firm = useGetReportSchedulesQuery({ scope: "Tenant" }, { skip: !withFirm });
  const everyCustomer = useGetReportSchedulesQuery({ scope: "Customer", everyCustomer: true }, { skip: !withBatches });
  const schedules = {
    data: own.data
      ? [...own.data, ...(withFirm ? (firm.data ?? []) : []), ...(withBatches ? (everyCustomer.data ?? []) : [])]
      : undefined,
    isLoading: own.isLoading,
    isError: own.isError,
    refetch: own.refetch,
  };
  const forColumn = (withFirm || withBatches) && hasFirmReport(reports);
  const [filterId, setFilterId] = useState("");
  const [open, setOpen] = useState<OpenForm | null>(null);
  const [saved, setSaved] = useState(false);
  const [disableSchedule] = useDisableReportScheduleMutation();
  const schedulable = reports.filter((item) => allowsScheduled(item));
  const rows = (schedules.data ?? []).filter((item) => {
    if (!item.parameters || typeof item.cron !== "string") {
      return false;
    }
    return !filterId || item.reportId === filterId;
  });

  function openForm(form: OpenForm) {
    setSaved(false);
    setOpen(form);
  }

  return (
    <section className="flex w-full flex-col gap-3">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-base font-medium">Schedules</h2>
        {schedulable.length > 0 ? (
          <Button type="button" size="sm" onClick={() => openForm({ kind: "new" })}>
            New schedule
          </Button>
        ) : null}
      </div>
      <FilterBar>
        <SelectField
          id={`schedule-report-${scope}`}
          label="Report"
          value={filterId}
          onChange={(event) => setFilterId(event.target.value)}
        >
          <SelectItem value="">All</SelectItem>
          {reports.map((item) => (
            <SelectItem key={item.id} value={item.id}>
              {item.name}
            </SelectItem>
          ))}
        </SelectField>
      </FilterBar>
      {schedules.isLoading ? <Muted>Loading schedules…</Muted> : null}
      {schedules.isError ? (
        <div className="flex flex-col items-start gap-2 text-sm">
          <p>Schedules could not be loaded.</p>
          <Button type="button" variant="outline" size="sm" onClick={() => void schedules.refetch()}>
            Retry
          </Button>
        </div>
      ) : null}
      {saved ? <p className="text-sm">Schedule saved</p> : null}
      {!schedules.isLoading && !schedules.isError && rows.length === 0 ? <Muted>No schedules.</Muted> : null}
      {rows.length > 0 ? (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Schedules">
              <TableHeader>
                <TableRow>
                  <TableHead>Report</TableHead>
                  {forColumn ? <TableHead>For</TableHead> : null}
                  <TableHead>Frequency</TableHead>
                  <TableHead>Parameters</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead />
                </TableRow>
              </TableHeader>
              <TableBody>
                {rows.map((item) => {
                  const status = reportScheduleStatus(item.isActive);
                  return (
                    <TableRow key={item.id}>
                      <TableCell>{item.reportName}</TableCell>
                      {forColumn ? (
                        <TableCell>
                          {item.everyCustomer
                            ? reportForItem({ scope: "Customer", everyCustomer: true })
                            : reportFor(reports.find((report) => report.id === item.reportId)?.scope ?? scope)}
                        </TableCell>
                      ) : null}
                      <TableCell>{humaniseCron(item.cron)}</TableCell>
                      <TableCell>
                        {namesSafekeepingAccount(item.parameters) ? (
                          <CustodianReportParameters parameters={item.parameters} />
                        ) : (
                          (scheduleParametersSummary(
                            reports.find((report) => report.id === item.reportId)?.code,
                            item.parameters,
                          ) ?? "")
                        )}
                      </TableCell>
                      <TableCell>
                        <StatusBadge status={status.status} tone={status.tone} />
                      </TableCell>
                      <TableCell>
                        {item.isActive ? (
                          <div className="flex justify-end gap-2">
                            {allowsScheduled(reports.find((report) => report.id === item.reportId)) ? (
                              <Button
                                type="button"
                                variant="outline"
                                size="sm"
                                onClick={() => openForm({ kind: "edit", schedule: item })}
                              >
                                Edit
                              </Button>
                            ) : null}
                            <Button
                              type="button"
                              variant="destructive"
                              size="sm"
                              onClick={() => void disableSchedule(item.id).unwrap()}
                            >
                              Disable schedule
                            </Button>
                          </div>
                        ) : null}
                      </TableCell>
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      ) : null}
      {open ? (
        <ScheduleForm
          key={open.kind === "edit" ? open.schedule.id : "new"}
          reports={open.kind === "edit" ? reports : schedulable}
          scope={scope}
          editing={open.kind === "edit" ? open.schedule : null}
          customerId={customerId}
          role={role}
          onSaved={() => {
            setOpen(null);
            setSaved(true);
          }}
          onCancel={() => setOpen(null)}
        />
      ) : null}
    </section>
  );
}

/**
 * The form of a schedule: the report (chosen for a new schedule, named for a row), its fields, the frequency. A report
 * that takes a schedule period has the period and the day it runs on in place of dates and frequency (D119).
 */
function ScheduleForm({
  reports,
  scope,
  editing,
  customerId,
  role,
  onSaved,
  onCancel,
}: {
  reports: ReportCatalogItem[];
  scope: ReportScope;
  editing: ReportSchedule | null;
  customerId?: string;
  role: string;
  onSaved: () => void;
  onCancel: () => void;
}) {
  const parameters = editing?.parameters ?? {};
  const parsed = editing ? fromCron(editing.cron) : null;
  const parsedPeriod = editing ? fromPeriodCron(editing.cron) : null;
  const storedPeriod = isSchedulePeriod(parameters.period) ? parameters.period : null;
  const [reportId, setReportId] = useState(editing?.reportId ?? (reports.length === 1 ? reports[0].id : ""));
  const [period, setPeriod] = useState<SchedulePeriod>(
    storedPeriod ?? openingPeriod(reports.find((item) => item.id === (editing?.reportId ?? (reports.length === 1 ? reports[0].id : "")))),
  );
  const [balances, setBalances] = useState<string>(storedPeriod ?? balancesNow);
  const [day, setDay] = useState(
    parsedPeriod && parsedPeriod.day >= runDays[0] && parsedPeriod.day <= runDays[runDays.length - 1] ? parsedPeriod.day : runDays[0],
  );
  const [includeClosedAccounts, setIncludeClosedAccounts] = useState(parameters.includeClosedAccounts === true);
  const [adviserId, setAdviserId] = useState(typeof parameters.adviserId === "string" ? parameters.adviserId : "");
  const [clientMoneyAccountId, setClientMoneyAccountId] = useState(
    typeof parameters.clientMoneyAccountId === "string" ? parameters.clientMoneyAccountId : "",
  );
  const [preset, setPreset] = useState<CronPreset>(
    parsed?.preset ?? openingPreset(reports.find((item) => item.id === (editing?.reportId ?? (reports.length === 1 ? reports[0].id : "")))),
  );
  const [safekeepingAccountId, setSafekeepingAccountId] = useState(
    typeof parameters.safekeepingAccountId === "string" ? parameters.safekeepingAccountId : "",
  );
  const [time, setTime] = useState(
    parsed?.time ??
      parsedPeriod?.time ??
      openingTime(reports.find((item) => item.id === (editing?.reportId ?? (reports.length === 1 ? reports[0].id : "")))),
  );
  const [isActive, setIsActive] = useState(editing?.isActive ?? true);
  const [messages, setMessages] = useState<string[]>([]);
  const [createSchedule, { isLoading: isCreating }] = useCreateReportScheduleMutation();
  const [updateSchedule, { isLoading: isUpdating }] = useUpdateReportScheduleMutation();
  const report = reports.find((item) => item.id === reportId);
  // D122: a report for the customers who have it on is scheduled for every Customer, with its period and no Customer.
  const forEveryCustomer = editing ? editing.everyCustomer === true : report !== undefined && takesBatch(report);
  const firmPeriodReport = firmPeriodReportCodes.includes(report?.code ?? "");
  const periodReport = forEveryCustomer || firmPeriodReport || periodReportCodes.includes(report?.code ?? "");
  const bankReport = report?.code === "bank-reconciliation";
  const custodianReport = report?.code === "custodian-reconciliation";
  // D132: the register's schedule has no parameter; each run counts the year to the day before it.
  const registerReport = report?.code === dueDiligenceRegisterCode;
  const periodOnlyReport = forEveryCustomer || firmPeriodReport || periodOnlyReportCodes.includes(report?.code ?? "");
  const balancesReport = report?.code === "adviser-balances";
  const needsAdviser = balancesReport && role === roles.tenantAdmin;
  // D119: the period of the schedule, if it names one; "At the time it runs" of the balances names none.
  const chosenPeriod: SchedulePeriod | null = periodReport ? period : isSchedulePeriod(balances) && balancesReport ? balances : null;
  const pastBalances = balancesReport && chosenPeriod !== null;
  // D119: a Customer Transactions schedule with two dates is saved with the period of the form.
  const storedDates =
    editing && typeof parameters.from === "string" && typeof parameters.to === "string" && !storedPeriod
      ? { from: parameters.from, to: parameters.to }
      : null;
  const { data: advisers } = useGetAdvisersQuery({ page: 1, pageSize: 100, enabledOnly: true }, { skip: !needsAdviser });
  const blocked =
    !report || (needsAdviser && adviserId === "" && editing === null) || (bankReport && clientMoneyAccountId === "") ||
    (custodianReport && safekeepingAccountId === "");
  const fieldId = (name: string) => `schedule-${name}-${scope}`;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!report || blocked) {
      return;
    }

    // D52: the bank reconciliation report asks for the client money account and sends no reconciliationId.
    // D119: a Customer report sends its period and no dates; the balances at the end of a period send it too.
    const closedAccounts = pastBalances ? false : includeClosedAccounts;
    // D131: the custodian reconciliation report asks for the safekeeping account and never sends a run.
    const sent: ReportParameters = bankReport
      ? { clientMoneyAccountId }
      : custodianReport
        ? { safekeepingAccountId }
        : registerReport
        ? {}
        : forEveryCustomer || firmPeriodReport
        ? { period }
        : periodOnlyReport
        ? { customerId, period }
        : periodReport
          ? { customerId, period, includeClosedAccounts }
          : {
              ...(needsAdviser ? { adviserId } : {}),
              includeClosedAccounts: closedAccounts,
              ...(chosenPeriod ? { period: chosenPeriod } : {}),
            };
    const cron = chosenPeriod ? toPeriodCron(chosenPeriod, day, time) : toCron(preset, time);

    try {
      if (editing) {
        await updateSchedule({
          id: editing.id,
          reportId: report.id,
          parameters: sent,
          cron,
          isActive,
          rowVersion: editing.rowVersion,
        }).unwrap();
      } else {
        await createSchedule({
          reportId: report.id,
          ...(forEveryCustomer ? { everyCustomer: true } : {}),
          parameters: sent,
          cron,
          isActive,
        }).unwrap();
      }
      onSaved();
    } catch (error: unknown) {
      if (isStatus(error, 409)) {
        setMessages(["This row changed. Reload and try again."]);
        return;
      }
      // R30: a 400 is shown with the server's message.
      const problems = problemMessages(error);
      const serverMessages = [...Object.values(problems.fields).flat(), ...problems.messages];
      setMessages(
        serverMessages.length > 0
          ? serverMessages
          : error instanceof Error
            ? [error.message]
            : ["Schedules could not be loaded."],
      );
    }
  }

  return (
    <form className="flex w-full flex-col gap-3 rounded-lg bg-muted/40 p-3" onSubmit={(event) => void onSubmit(event)}>
      <p className="text-sm text-muted-foreground">Times are sent as chosen. The server interprets the schedule in UTC.</p>
      <Messages messages={messages} />
      {editing ? (
        <p className="text-sm font-medium">{editing.reportName}</p>
      ) : (
        <SelectField
          id={fieldId("form-report")}
          width="long"
          label="Report"
          value={reportId}
          onChange={(event) => {
            setReportId(event.target.value);
            // D120: a new schedule of the statement opens with "Last quarter".
            if (!editing) {
              setPeriod(openingPeriod(reports.find((item) => item.id === event.target.value)));
              setTime(openingTime(reports.find((item) => item.id === event.target.value)));
              setPreset(openingPreset(reports.find((item) => item.id === event.target.value)));
            }
          }}
          required
        >
          <SelectItem value="">Select a report</SelectItem>
          {reports.map((item) => (
            <SelectItem key={item.id} value={item.id}>
              {takesBatch(item) ? `${item.name}, for the customers who have it on` : item.name}
            </SelectItem>
          ))}
        </SelectField>
      )}
      {periodReport ? (
        <>
          <SelectField
            id={fieldId("period")}
            label="Period"
            value={period}
            onChange={(event) => setPeriod(event.target.value as SchedulePeriod)}
          >
            {schedulePeriods.map((item) => (
              <SelectItem key={item} value={item}>
                {schedulePeriodLabels[item]}
              </SelectItem>
            ))}
          </SelectField>
          <Muted>
            Each run covers the calendar {schedulePeriodUnits[period]} before the day it runs. Days are UTC days.
          </Muted>
          {storedDates ? (
            <Muted>
              This schedule reports {storedDates.from} to {storedDates.to} on every run. Saving replaces the dates with the
              period.
            </Muted>
          ) : null}
        </>
      ) : null}
      {needsAdviser ? (
        <SelectField
          id={fieldId("adviser")}
          width="long"
          label="Adviser"
          value={adviserId}
          onChange={(event) => setAdviserId(event.target.value)}
          required
        >
          <SelectItem value="">Select an adviser</SelectItem>
          {advisers?.items.map((adviser) => (
            <SelectItem key={adviser.id} value={adviser.id}>
              {adviser.name}
            </SelectItem>
          ))}
        </SelectField>
      ) : null}
      {balancesReport ? (
        <SelectField
          id={fieldId("balances")}
          label="Balances"
          value={balances}
          onChange={(event) => setBalances(event.target.value)}
        >
          <SelectItem value={balancesNow}>At the time it runs</SelectItem>
          {schedulePeriods.map((item) => (
            <SelectItem key={item} value={item}>
              {balancesAtEndOf(item)}
            </SelectItem>
          ))}
        </SelectField>
      ) : null}
      {report ? (
        bankReport ? (
          <ClientMoneyAccountField
            id={fieldId("client-money-account")}
            value={clientMoneyAccountId}
            onChange={setClientMoneyAccountId}
          />
        ) : custodianReport ? (
          <SafekeepingAccountField
            id={fieldId("safekeeping-account")}
            value={safekeepingAccountId}
            onChange={setSafekeepingAccountId}
            activeOnly
            keep={typeof parameters.safekeepingAccountId === "string" ? parameters.safekeepingAccountId : undefined}
          />
        ) : periodOnlyReport || registerReport ? null : (
          <>
            <CheckField
              checked={pastBalances ? false : includeClosedAccounts}
              disabled={pastBalances}
              onChange={(event) => setIncludeClosedAccounts(event.target.checked)}
            >
              Include closed accounts
            </CheckField>
            {pastBalances ? (
              <Muted>A report for a past date includes every account that held cash or holdings that day.</Muted>
            ) : null}
          </>
        )
      ) : null}
      {chosenPeriod ? (
        <>
          <SelectField
            id={fieldId("run-day")}
            label="Run on day"
            value={String(day)}
            onChange={(event) => setDay(Number(event.target.value))}
          >
            {runDays.map((item) => (
              <SelectItem key={item} value={String(item)}>
                {String(item)}
              </SelectItem>
            ))}
          </SelectField>
          <Muted>The day of the month after the period ends. A period can be reported from the 3rd day, when its prices are final.</Muted>
        </>
      ) : (
        <SelectField
          id={fieldId("frequency")}
          label="Frequency"
          value={preset}
          onChange={(event) => setPreset(event.target.value as CronPreset)}
        >
          <SelectItem value="daily">Daily</SelectItem>
          <SelectItem value="weekly">Weekly</SelectItem>
          <SelectItem value="monthly">Monthly</SelectItem>
          {registerReport ? <SelectItem value="yearly">Yearly, on 1 July</SelectItem> : null}
        </SelectField>
      )}
      <TextField
        id={fieldId("time")}
        width="short"
        label="Time"
        type="time"
        value={time}
        onChange={(event) => setTime(event.target.value)}
        required
      />
      {custodianReport ? <Muted>The daily reconciliation runs at 17:10 UTC. A later time prints the run of the same day.</Muted> : null}
      {registerReport ? <Muted>Each run counts the year that ends on the day before it.</Muted> : null}
      <CheckField checked={isActive} onChange={(event) => setIsActive(event.target.checked)}>
        Active
      </CheckField>
      <FormActions>
        <Button type="submit" size="sm" disabled={isCreating || isUpdating || blocked}>
          {editing ? "Save schedule" : "Create schedule"}
        </Button>
        <Button type="button" variant="ghost" size="sm" onClick={onCancel}>
          Cancel
        </Button>
      </FormActions>
    </form>
  );
}
