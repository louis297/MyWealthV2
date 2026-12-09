import { useEffect, useState } from "react";
import { Muted } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Switch } from "@/components/ui/switch";
import { Table, TableBody, TableCell, TableRow } from "@/components/ui/table";
import { roles } from "@/features/session/roles";
import { problemMessages } from "@/features/reports/reportProblems";
import { madeByEvent } from "@/features/reports/reportCatalog";
import {
  type CustomerAutomaticReport,
  useGetCustomerAutomaticReportsQuery,
  useGetReportsQuery,
  useSetCustomerAutomaticReportMutation,
} from "@/features/reports/reportsApi";

/**
 * D125 (report-batches R34): the section "Automatic reports" of a Customer page. One row per report that takes a batch
 * or is made by an event (D128), with a switch a TenantAdmin changes; an Adviser sees it and cannot change it. Shown
 * when it has at least one row.
 */
export function CustomerAutomaticReports({ customerId, role }: { customerId: string; role: string }) {
  const { data } = useGetCustomerAutomaticReportsQuery(customerId);
  const catalog = useGetReportsQuery({ scope: "Customer" });
  const items = Array.isArray(data) ? data : [];
  // D128: the reports made by an event, by the catalog, since an automatic report carries no trigger.
  const byEvent = new Set((catalog.data ?? []).filter(madeByEvent).map((item) => item.id));
  const canChange = role === roles.tenantAdmin;

  if (items.length === 0) {
    return null;
  }

  return (
    <section className="flex w-full flex-col gap-3 text-sm">
      <div className="space-y-1">
        <h2 className="text-base font-medium">Automatic reports</h2>
        {canChange ? null : <Muted>Set by an administrator of the firm.</Muted>}
      </div>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Automatic reports">
            <TableBody>
              {items.map((item) => (
                <AutomaticReportRow
                  key={item.reportId}
                  customerId={customerId}
                  item={item}
                  canChange={canChange}
                  byEvent={byEvent.has(item.reportId)}
                />
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </section>
  );
}

function AutomaticReportRow({
  customerId,
  item,
  canChange,
  byEvent,
}: {
  customerId: string;
  item: CustomerAutomaticReport;
  canChange: boolean;
  byEvent: boolean;
}) {
  const [setAutomaticReport] = useSetCustomerAutomaticReportMutation();
  const [enabled, setEnabled] = useState(item.enabled);
  const [messages, setMessages] = useState<string[]>([]);
  const label = enabled ? "On" : "Off";

  // The stored value, once it is read again.
  useEffect(() => setEnabled(item.enabled), [item.enabled]);

  async function onChange(checked: boolean) {
    setEnabled(checked);
    setMessages([]);
    try {
      await setAutomaticReport({ customerId, reportId: item.reportId, enabled: checked }).unwrap();
    } catch (error: unknown) {
      // The switch goes back, and the failure is shown at the row.
      setEnabled(!checked);
      const problems = problemMessages(error);
      setMessages(problems.length > 0 ? problems : ["The change could not be saved."]);
    }
  }

  return (
    <TableRow>
      <TableCell className="font-medium">{item.reportName}</TableCell>
      <TableCell className="whitespace-normal text-muted-foreground">
        {byEvent
          ? "Made for this customer for each trade the firm makes for them."
          : "Made for this customer when the firm makes it for its customers."}
        {messages.map((message) => (
          <p key={message} role="alert" className="text-destructive">
            {message}
          </p>
        ))}
      </TableCell>
      <TableCell className="text-right">
        <span className="inline-flex items-center gap-2">
          <Switch
            aria-label={`${item.reportName}: ${label}`}
            checked={enabled}
            disabled={!canChange}
            onCheckedChange={(checked) => void onChange(checked)}
          />
          <span aria-hidden="true">{label}</span>
        </span>
      </TableCell>
    </TableRow>
  );
}
