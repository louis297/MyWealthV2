import { Link, useSearchParams } from "react-router";
import { FilterBar, Muted, Page, PageHeading, recordLinkClass, SelectField, StatusBadge } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetSuspicionRecordsQuery, type SuspicionDecision } from "@/features/monitoring/monitoringApi";
import { recordStatus, recordStatusFilters } from "@/features/monitoring/monitoringLabels";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** adviser-portal-account-monitoring "Suspicion records": over each of the three pages (R27, R29). */
export const ownNote =
  "This is your firm's own note. The platform reports nothing to anyone, and nobody without this permission can tell that a record exists.";

/** "Reported on <reportedOn>, reference <reference>", or "Not reported". */
export function decisionLine(decision: SuspicionDecision): string {
  return decision.reportedOn ? `Reported on ${decision.reportedOn}, reference ${decision.reference ?? ""}` : "Not reported";
}

/**
 * adviser-portal-account-monitoring "The list": the suspicion records of the firm, newest first, with the filter
 * Status kept in the address and a Customer that only a link carries. It opens on "All".
 */
export function SuspicionRecordsPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  const customerId = params.get("customerId") ?? "";
  const status = recordStatusFilters.find((item) => item.value === params.get("status")) ?? recordStatusFilters[0];
  const { data, isError } = useGetSuspicionRecordsQuery(
    { status: status.sent, customerId: customerId || undefined, page },
    { refetchOnMountOrArgChange: true },
  );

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

  const items = data?.items ?? [];
  return (
    <Page>
      <PageHeading
        title="Suspicion records"
        actions={
          <Link to="/suspicion-records/new" className={cn(buttonVariants({ size: "sm" }))}>
            New suspicion record
          </Link>
        }
      />
      <Muted>{ownNote}</Muted>
      {customerId ? (
        <div className="flex flex-wrap items-center gap-3">
          <p className="text-sm">{items[0] ? `Suspicion records of ${items[0].customer.name}` : "Suspicion records of one customer"}</p>
          <Button type="button" variant="outline" size="sm" onClick={() => update({ customerId: null })}>
            Show all customers
          </Button>
        </div>
      ) : null}
      <FilterBar>
        <SelectField
          id="suspicion-records-status"
          label="Status"
          value={status.value}
          onChange={(event) => update({ status: event.target.value === "All" ? null : event.target.value })}
        >
          {recordStatusFilters.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
      </FilterBar>
      {isError ? <Muted>The suspicion records could not be read.</Muted> : null}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Formed on</TableHead>
                <TableHead>Customer</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>Opened</TableHead>
                <TableHead>Decided</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {items.map((item) => {
                const word = recordStatus(item.status);
                return (
                  <TableRow key={item.id}>
                    <TableCell>
                      <Link to={`/suspicion-records/${item.id}`} className={recordLinkClass}>
                        {item.formedOn}
                      </Link>
                    </TableCell>
                    <TableCell>{item.customer.name}</TableCell>
                    <TableCell>
                      <StatusBadge status={word.word} tone={word.tone} />
                    </TableCell>
                    <TableCell className="min-w-40 whitespace-normal">{`${item.openedBy.name} on ${formatInstant(item.openedAt)}`}</TableCell>
                    <TableCell className="min-w-48 whitespace-normal">
                      {item.decision ? (
                        <>
                          <span className="block">{`${item.decision.by.name} on ${formatInstant(item.decision.at)}`}</span>
                          {item.decision.reportedOn ? (
                            <span className="block text-xs text-muted-foreground">{decisionLine(item.decision)}</span>
                          ) : null}
                        </>
                      ) : null}
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
          {data && items.length === 0 ? <p className="px-4 py-3 text-sm text-muted-foreground">No suspicion record.</p> : null}
        </CardContent>
      </Card>
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={(next) => setParams(new URLSearchParams({ ...Object.fromEntries(params), page: String(next) }))} />
    </Page>
  );
}
