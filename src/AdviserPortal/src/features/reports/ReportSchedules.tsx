import { type FormEvent, useState } from "react";
import { CheckField, FilterBar, FormActions, Messages, Muted, SelectField, StatusBadge, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAdvisersQuery } from "@/features/advisers/advisersApi";
import { ClientMoneyAccountField } from "@/features/reports/BankReconciliationGenerate";
import { fromCron, humaniseCron, toCron, type CronPreset } from "@/features/reports/cron";
import { hasFirmReport } from "@/features/reports/reportCatalog";
import { parametersSummary, reportFor, reportScheduleStatus } from "@/features/reports/reportLabels";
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

function isStatus(error: unknown, status: number) {
  return typeof error === "object" && error !== null && "status" in error && error.status === status;
}

function allowsScheduled(report: ReportCatalogItem | undefined) {
  return report?.allowedTriggers.includes("scheduled") ?? false;
}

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
}: {
  reports: ReportCatalogItem[];
  scope: ReportScope;
  customerId?: string;
  role: string;
  /** The schedules of the firm too, with the column For (PS25). */
  withFirm?: boolean;
}) {
  const own = useGetReportSchedulesQuery({ scope });
  const firm = useGetReportSchedulesQuery({ scope: "Tenant" }, { skip: !withFirm });
  const schedules = {
    data: own.data ? [...own.data, ...(withFirm ? (firm.data ?? []) : [])] : undefined,
    isLoading: own.isLoading,
    isError: own.isError,
    refetch: own.refetch,
  };
  const forColumn = withFirm && hasFirmReport(reports);
  const [filterId, setFilterId] = useState("");
  const [open, setOpen] = useState<OpenForm | null>(null);
  const [saved, setSaved] = useState(false);
  const [disableSchedule] = useDisableReportScheduleMutation();
  const schedulable = reports.filter((item) => allowsScheduled(item));
  const rows = (schedules.data ?? []).filter((item) => {
    if (!item.parameters || typeof item.cron !== "string") {
      return false;
    }
    if (filterId && item.reportId !== filterId) {
      return false;
    }
    if (customerId && item.parameters.customerId !== customerId) {
      return false;
    }
    return true;
  });

  function reportName(id: string) {
    return reports.find((item) => item.id === id)?.name ?? id;
  }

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
                      <TableCell>{reportName(item.reportId)}</TableCell>
                      {forColumn ? (
                        <TableCell>{reportFor(reports.find((report) => report.id === item.reportId)?.scope ?? scope)}</TableCell>
                      ) : null}
                      <TableCell>{humaniseCron(item.cron)}</TableCell>
                      <TableCell>{parametersSummary(item.parameters) ?? ""}</TableCell>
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

/** The form of a schedule: the report (chosen for a new schedule, named for a row), its fields, the frequency. */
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
  const [reportId, setReportId] = useState(editing?.reportId ?? (reports.length === 1 ? reports[0].id : ""));
  const [from, setFrom] = useState(typeof parameters.from === "string" ? parameters.from : "");
  const [to, setTo] = useState(typeof parameters.to === "string" ? parameters.to : "");
  const [includeClosedAccounts, setIncludeClosedAccounts] = useState(parameters.includeClosedAccounts === true);
  const [adviserId, setAdviserId] = useState(typeof parameters.adviserId === "string" ? parameters.adviserId : "");
  const [clientMoneyAccountId, setClientMoneyAccountId] = useState(
    typeof parameters.clientMoneyAccountId === "string" ? parameters.clientMoneyAccountId : "",
  );
  const [preset, setPreset] = useState<CronPreset>(parsed?.preset ?? "daily");
  const [time, setTime] = useState(parsed?.time ?? "09:00");
  const [isActive, setIsActive] = useState(editing?.isActive ?? true);
  const [messages, setMessages] = useState<string[]>([]);
  const [createSchedule, { isLoading: isCreating }] = useCreateReportScheduleMutation();
  const [updateSchedule, { isLoading: isUpdating }] = useUpdateReportScheduleMutation();
  const report = reports.find((item) => item.id === reportId);
  const customerReport = report?.code === "customer-transactions";
  const bankReport = report?.code === "bank-reconciliation";
  const needsAdviser = report?.code === "adviser-balances" && role === roles.tenantAdmin;
  const { data: advisers } = useGetAdvisersQuery({ page: 1, pageSize: 100, enabledOnly: true }, { skip: !needsAdviser });
  const blocked =
    !report || (needsAdviser && adviserId === "" && editing === null) || (bankReport && clientMoneyAccountId === "");
  const fieldId = (name: string) => `schedule-${name}-${scope}`;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!report || blocked) {
      return;
    }
    if (customerReport && to < from) {
      setMessages(["To must be on or after from."]);
      return;
    }

    // D52: the bank reconciliation report asks for the client money account and sends no reconciliationId.
    const sent: ReportParameters = bankReport
      ? { clientMoneyAccountId }
      : customerReport
        ? { customerId, from, to, includeClosedAccounts }
        : needsAdviser
          ? { adviserId, includeClosedAccounts }
          : { includeClosedAccounts };
    const cron = toCron(preset, time);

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
        await createSchedule({ reportId: report.id, parameters: sent, cron, isActive }).unwrap();
      }
      onSaved();
    } catch (error: unknown) {
      if (isStatus(error, 409)) {
        setMessages(["This row changed. Reload and try again."]);
        return;
      }
      setMessages(error instanceof Error ? [error.message] : ["Schedules could not be loaded."]);
    }
  }

  return (
    <form className="flex w-full flex-col gap-3 rounded-lg bg-muted/40 p-3" onSubmit={(event) => void onSubmit(event)}>
      <p className="text-sm text-muted-foreground">Times are sent as chosen. The server interprets the schedule in UTC.</p>
      <Messages messages={messages} />
      {editing ? (
        <p className="text-sm font-medium">{report?.name ?? editing.reportId}</p>
      ) : (
        <SelectField
          id={fieldId("form-report")}
          width="long"
          label="Report"
          value={reportId}
          onChange={(event) => setReportId(event.target.value)}
          required
        >
          <SelectItem value="">Select a report</SelectItem>
          {reports.map((item) => (
            <SelectItem key={item.id} value={item.id}>
              {item.name}
            </SelectItem>
          ))}
        </SelectField>
      )}
      {customerReport ? (
        <>
          <TextField
            id={fieldId("from")}
            width="short"
            label="From"
            type="date"
            value={from}
            onChange={(event) => setFrom(event.target.value)}
            required
          />
          <TextField
            id={fieldId("to")}
            width="short"
            label="To"
            type="date"
            value={to}
            onChange={(event) => setTo(event.target.value)}
            required
          />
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
      {report ? (
        bankReport ? (
          <ClientMoneyAccountField
            id={fieldId("client-money-account")}
            value={clientMoneyAccountId}
            onChange={setClientMoneyAccountId}
          />
        ) : (
          <CheckField checked={includeClosedAccounts} onChange={(event) => setIncludeClosedAccounts(event.target.checked)}>
            Include closed accounts
          </CheckField>
        )
      ) : null}
      <SelectField
        id={fieldId("frequency")}
        label="Frequency"
        value={preset}
        onChange={(event) => setPreset(event.target.value as CronPreset)}
      >
        <SelectItem value="daily">Daily</SelectItem>
        <SelectItem value="weekly">Weekly</SelectItem>
        <SelectItem value="monthly">Monthly</SelectItem>
      </SelectField>
      <TextField
        id={fieldId("time")}
        width="short"
        label="Time"
        type="time"
        value={time}
        onChange={(event) => setTime(event.target.value)}
        required
      />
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
