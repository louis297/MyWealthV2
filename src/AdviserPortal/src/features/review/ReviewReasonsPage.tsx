import { Link, useSearchParams } from "react-router";
import { FilterBar, Muted, Page, PageHeading, recordLinkClass, SelectField, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { AlertReasonLink } from "@/features/review/ReviewPage";
import { useGetReviewReasonsQuery } from "@/features/review/reviewApi";
import { closedLabel, raisedByLabel, reasonKinds, reasonStatus, reasonStatusFilters, reasonWords } from "@/features/review/reviewLabels";
import { Pager } from "@/shared/components/Pager";
import { RelianceEndedLinks } from "@/features/review/RelianceEndedLinks";
import { formatInstant } from "@/shared/time/instant";

/**
 * adviser-portal-due-diligence-review "The reasons of the firm": the list of R39, with two filters kept in the address.
 * It opens on "Open", which the count of the nav counts. A reason is answered or closed on the Review page of its
 * Customer, so the list has no action. The select of the kinds lists all nine for every caller: which kinds exist is
 * no secret, and a kind the caller may not read filters to no row.
 */
export function ReviewReasonsPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  // An address with no status, or one the select does not have, shows "Open".
  const status = reasonStatusFilters.find((item) => item.value === params.get("status")) ?? reasonStatusFilters[0];
  const kindParam = params.get("kind") ?? "";
  const kind = reasonKinds.some((item) => item.value === kindParam) ? kindParam : "";
  const filtered = status.value !== "Open" || kind !== "";

  const { data, isError } = useGetReviewReasonsQuery({ status: status.sent, kind: kind || undefined, page, pageSize: 20 });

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
      <PageHeading title="Review reasons" />
      <FilterBar>
        <SelectField
          id="review-reasons-status"
          label="Status"
          value={status.value}
          onChange={(event) => updateParam("status", event.target.value === "Open" ? null : event.target.value)}
        >
          {reasonStatusFilters.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
        <SelectField id="review-reasons-kind" label="Reason" value={kind} onChange={(event) => updateParam("kind", event.target.value || null)}>
          <SelectItem value="">All</SelectItem>
          {reasonKinds.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
      </FilterBar>
      {isError ? <Muted>The review reasons could not be read.</Muted> : null}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Customer</TableHead>
                <TableHead>Reason</TableHead>
                <TableHead>Raised</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>Answered</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {items.map((item) => {
                const word = reasonStatus(item.status);
                return (
                  <TableRow key={item.id}>
                    <TableCell>
                      {item.customer ? (
                        <Link to={dueDiligenceRoute(item.customer.id, "/review")} className={recordLinkClass}>
                          {item.customer.name}
                        </Link>
                      ) : null}
                    </TableCell>
                    <TableCell className="min-w-48 max-w-md whitespace-normal break-words">
                      {reasonWords(item)}
                      {item.kind === "MonitoringAlert" ? (
                        <span className="block text-xs">
                          <AlertReasonLink reason={item} />
                        </span>
                      ) : null}
                      {item.kind === "RelianceEnded" && item.customer ? (
                        <span className="flex flex-wrap gap-x-3 text-xs">
                          <RelianceEndedLinks customerId={item.customer.id} reason={item} />
                        </span>
                      ) : null}
                    </TableCell>
                    <TableCell className="min-w-32 whitespace-normal">{`${formatInstant(item.raisedAt)} ${raisedByLabel(item)}`}</TableCell>
                    <TableCell className="min-w-40 whitespace-normal">
                      <StatusBadge status={word.word} tone={word.tone} />
                      {item.closed ? <span className="block text-xs text-muted-foreground">{closedLabel(item.closed)}</span> : null}
                    </TableCell>
                    <TableCell>{item.answeredBy !== null ? `Submission ${item.answeredBy} waits for a decision` : null}</TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
          {data && items.length === 0 ? (
            filtered ? (
              <div className="flex flex-wrap items-center gap-3 px-4 py-3">
                <p className="text-sm text-muted-foreground">No reason matches these filters.</p>
                <Button type="button" variant="outline" size="sm" onClick={clearFilters}>
                  Clear filters
                </Button>
              </div>
            ) : (
              <p className="px-4 py-3 text-sm text-muted-foreground">No record is due for review.</p>
            )
          ) : null}
        </CardContent>
      </Card>
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </Page>
  );
}
