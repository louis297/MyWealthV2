import { Link, useSearchParams } from "react-router";
import { FilterBar, Muted, Page, PageHeading, recordLinkClass, SelectField, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetMonitoringAlertsQuery } from "@/features/monitoring/monitoringApi";
import { alertStatus, alertStatusFilters, alertSummary, monitoringRules, ruleLabel, useMoney } from "@/features/monitoring/monitoringLabels";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

export const alertsSentence =
  "An alert says that two things the platform holds differ, or that a person wrote a note. It does not say that anything is wrong, and it stops nothing.";

/**
 * adviser-portal-account-monitoring "The alerts of the firm": the list of R34 with the filters Status and Rule, and a
 * Customer that only a link carries. It opens on "Open", which the count of the nav counts; with a Customer and no
 * status, on "All". Alerts are closed on the page of one (point 1), so the list has no action.
 */
export function AlertsPage() {
  const [params, setParams] = useSearchParams();
  const money = useMoney();
  const page = Number(params.get("page") || "1") || 1;
  const customerId = params.get("customerId") ?? "";
  const statusParam = params.get("status");
  const status =
    alertStatusFilters.find((item) => item.value === statusParam) ?? (customerId ? alertStatusFilters[2] : alertStatusFilters[0]);
  const ruleParam = params.get("rule") ?? "";
  const rule = monitoringRules.some((item) => item.value === ruleParam) ? ruleParam : "";
  const filtered = status.value !== "Open" || rule !== "" || customerId !== "";

  const { data, isError } = useGetMonitoringAlertsQuery({
    status: status.sent,
    rule: rule || undefined,
    customerId: customerId || undefined,
    page,
    pageSize: 20,
  });

  function update(changes: Record<string, string | null>) {
    const updated = new URLSearchParams(params);
    for (const [key, value] of Object.entries(changes)) {
      if (value) {
        updated.set(key, value);
      } else {
        updated.delete(key);
      }
    }
    updated.set("page", "1");
    setParams(updated);
  }

  function goTo(next: number) {
    const updated = new URLSearchParams(params);
    updated.set("page", String(next));
    setParams(updated);
  }

  const items = data?.items ?? [];
  // The status the list opens on is not written to the address: Open, or All with a Customer.
  const defaultStatus = customerId ? "All" : "Open";
  return (
    <Page>
      <PageHeading title="Alerts" />
      <Muted>{alertsSentence}</Muted>
      {customerId ? (
        <div className="flex flex-wrap items-center gap-3">
          <p className="text-sm">{items[0] ? `Alerts of ${items[0].customer.name}` : "Alerts of one customer"}</p>
          <Button type="button" variant="outline" size="sm" onClick={() => update({ customerId: null })}>
            Show all customers
          </Button>
        </div>
      ) : null}
      <FilterBar>
        <SelectField
          id="monitoring-alerts-status"
          label="Status"
          value={status.value}
          onChange={(event) => update({ status: event.target.value === defaultStatus ? null : event.target.value })}
        >
          {alertStatusFilters.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
        <SelectField id="monitoring-alerts-rule" label="Rule" value={rule} onChange={(event) => update({ rule: event.target.value || null })}>
          <SelectItem value="">All</SelectItem>
          {monitoringRules.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
      </FilterBar>
      {isError ? <Muted>The alerts could not be read.</Muted> : null}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Customer</TableHead>
                <TableHead>Alert</TableHead>
                <TableHead>Raised</TableHead>
                <TableHead>Watched as</TableHead>
                <TableHead>Status</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {items.map((item) => {
                const word = alertStatus(item);
                return (
                  <TableRow key={item.id}>
                    <TableCell>{item.customer.name}</TableCell>
                    <TableCell className="min-w-64 max-w-md whitespace-normal break-words">
                      <Link to={`/monitoring-alerts/${item.id}`} className={recordLinkClass}>
                        {ruleLabel(item.rule)}
                      </Link>
                      <span className="block text-xs text-muted-foreground">{alertSummary(item, money)}</span>
                    </TableCell>
                    <TableCell className="min-w-32 whitespace-normal">
                      {item.raisedBy ? `${formatInstant(item.raisedAt)} by ${item.raisedBy.name}` : formatInstant(item.raisedAt)}
                    </TableCell>
                    <TableCell>{item.band}</TableCell>
                    <TableCell className="min-w-40 whitespace-normal">
                      <StatusBadge status={word.word} tone={word.tone} />
                      {item.closed ? (
                        <span className="block text-xs text-muted-foreground">{`by ${item.closed.by.name} on ${formatInstant(item.closed.at)}`}</span>
                      ) : null}
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
          {data && items.length === 0 ? (
            status.value === "Open" && !rule && !customerId ? (
              <p className="px-4 py-3 text-sm text-muted-foreground">No alert is open.</p>
            ) : (
              <div className="flex flex-wrap items-center gap-3 px-4 py-3">
                <p className="text-sm text-muted-foreground">No alert matches these filters.</p>
                {filtered ? (
                  <Button type="button" variant="outline" size="sm" onClick={() => setParams(new URLSearchParams({ page: "1" }))}>
                    Clear filters
                  </Button>
                ) : null}
              </div>
            )
          ) : null}
        </CardContent>
      </Card>
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </Page>
  );
}
