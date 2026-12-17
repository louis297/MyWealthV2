import { Link, useSearchParams } from "react-router";
import { FilterBar, Muted, Page, PageHeading, recordLinkClass, SelectField, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { useGetScreeningHitsQuery } from "@/features/screening/screeningApi";
import { hitKindLabel, hitKinds, hitStatus, hitStatusFilters } from "@/features/screening/screeningLabels";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/**
 * adviser-portal-due-diligence-screening "The hits of the firm": the list of R44, with two filters kept in the address.
 * It opens on "To decide", which the count of the nav counts. A hit is decided on the Screening page of its Customer,
 * so the list has no action (point 3).
 */
export function ScreeningHitsPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  // An address with no status, or one the select does not have, shows "To decide".
  const status = hitStatusFilters.find((item) => item.value === params.get("status")) ?? hitStatusFilters[0];
  const kindParam = params.get("kind") ?? "";
  const kind = hitKinds.some((item) => item.value === kindParam) ? kindParam : "";
  const filtered = status.value !== "ToDecide" || kind !== "";

  const { data, isError } = useGetScreeningHitsQuery({ status: status.sent, kind: kind || undefined, page, pageSize: 20 });

  function updateParam(key: string, value: string | null) {
    const updated = new URLSearchParams(params);
    if (value) {
      updated.set(key, value);
    } else {
      updated.delete(key);
    }
    updated.set("page", "1");
    setParams(updated);
  }

  function goTo(next: number) {
    const updated = new URLSearchParams(params);
    updated.set("page", String(next));
    setParams(updated);
  }

  function clearFilters() {
    setParams(new URLSearchParams({ page: "1" }));
  }

  const items = data?.items ?? [];
  return (
    <Page>
      <PageHeading title="Screening hits" />
      <FilterBar>
        <SelectField
          id="screening-hits-status"
          label="Status"
          value={status.value}
          onChange={(event) => updateParam("status", event.target.value === "ToDecide" ? null : event.target.value)}
        >
          {hitStatusFilters.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
        <SelectField id="screening-hits-kind" label="Kind" value={kind} onChange={(event) => updateParam("kind", event.target.value || null)}>
          <SelectItem value="">All</SelectItem>
          {hitKinds.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
      </FilterBar>
      {isError ? <Muted>The screening hits could not be read.</Muted> : null}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Customer</TableHead>
                <TableHead>List entry</TableHead>
                <TableHead>Kind</TableHead>
                <TableHead>List</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>First seen</TableHead>
                <TableHead>Last seen</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {items.map((item) => {
                const word = hitStatus(item.status);
                return (
                  <TableRow key={item.id}>
                    <TableCell>
                      {item.customer ? (
                        <Link to={dueDiligenceRoute(item.customer.id, "/screening")} className={recordLinkClass}>
                          {item.customer.name}
                        </Link>
                      ) : null}
                    </TableCell>
                    <TableCell className="whitespace-normal">
                      <span className="block">{item.name}</span>
                      {item.dateOfBirth ? <span className="block text-xs text-muted-foreground">born {item.dateOfBirth}</span> : null}
                    </TableCell>
                    <TableCell>{hitKindLabel(item.kind)}</TableCell>
                    <TableCell className="whitespace-normal">{item.listName}</TableCell>
                    <TableCell>
                      <StatusBadge status={word.word} tone={word.tone} />
                    </TableCell>
                    <TableCell>{formatInstant(item.firstSeenAt)}</TableCell>
                    <TableCell>
                      <span className="block">{formatInstant(item.lastSeenAt)}</span>
                      {item.inLatestAnswer === false ? <span className="block text-xs text-muted-foreground">no longer returned</span> : null}
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
          {data && items.length === 0 ? (
            filtered ? (
              <div className="flex flex-wrap items-center gap-3 px-4 py-3">
                <p className="text-sm text-muted-foreground">No hit matches these filters.</p>
                <Button type="button" variant="outline" size="sm" onClick={clearFilters}>
                  Clear filters
                </Button>
              </div>
            ) : (
              <p className="px-4 py-3 text-sm text-muted-foreground">No hit waits for a decision.</p>
            )
          ) : null}
        </CardContent>
      </Card>
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </Page>
  );
}
