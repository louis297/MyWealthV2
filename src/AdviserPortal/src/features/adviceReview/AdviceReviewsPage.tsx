import { Link, useSearchParams } from "react-router";
import { FilterBar, Muted, Page, PageHeading, recordLinkClass, SelectField, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAdviceReviewReasonsQuery } from "@/features/adviceReview/adviceReviewApi";
import { adviceReasonKinds, adviceReasonWords } from "@/features/adviceReview/adviceReviewLabels";
import { adviceReviewRoute, ClosedText, raisedText, ReasonAbout } from "@/features/adviceReview/adviceReviewParts";
import { reasonStatus, reasonStatusFilters } from "@/features/review/reviewLabels";
import { Pager } from "@/shared/components/Pager";

/**
 * adviser-portal-advice-records "The review of advice": the list of the firm (AR33; advice-review R44), with two filters
 * kept in the address. It opens on "Open", which the count of the nav counts. A person acts on a reason on the Review page
 * of its Customer, so the list has no action.
 */
export function AdviceReviewsPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  // An address with no status, or one the select does not have, shows "Open"; an unknown kind filters by nothing.
  const status = reasonStatusFilters.find((item) => item.value === params.get("status")) ?? reasonStatusFilters[0];
  const kind = adviceReasonKinds.find((item) => item.value === params.get("kind"))?.value ?? "";
  const filtered = status.value !== "Open" || kind !== "";
  const { data, isError } = useGetAdviceReviewReasonsQuery(
    { status: status.sent, kind, page, pageSize: 20 },
    { refetchOnMountOrArgChange: true },
  );

  function setParam(name: string, value: string) {
    const updated = new URLSearchParams(params);
    if (value) {
      updated.set(name, value);
    } else {
      updated.delete(name);
    }
    if (name !== "page") {
      updated.set("page", "1");
    }
    setParams(updated);
  }

  const items = data?.items ?? [];
  return (
    <Page>
      <PageHeading title="Advice reviews" />
      <FilterBar>
        <SelectField
          id="advice-reviews-status"
          label="Status"
          value={status.value}
          onChange={(event) => setParam("status", event.target.value === "Open" ? "" : event.target.value)}
        >
          {reasonStatusFilters.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
        <SelectField id="advice-reviews-kind" label="Reason" value={kind} onChange={(event) => setParam("kind", event.target.value)}>
          <SelectItem value="">All</SelectItem>
          {adviceReasonKinds.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
      </FilterBar>
      {isError ? <Muted>The advice review reasons could not be read.</Muted> : null}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Customer</TableHead>
                <TableHead>Reason</TableHead>
                <TableHead>About</TableHead>
                <TableHead>Raised</TableHead>
                <TableHead>Status</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {items.map((item) => {
                const { word, tone } = reasonStatus(item.status);
                const customerId = item.customer?.id ?? "";
                return (
                  <TableRow key={item.id}>
                    <TableCell>
                      <Link to={adviceReviewRoute(customerId)} className={recordLinkClass}>
                        {item.customer?.name}
                      </Link>
                    </TableCell>
                    <TableCell className="min-w-48 max-w-md whitespace-normal break-words">{adviceReasonWords(item)}</TableCell>
                    <TableCell className="min-w-40 whitespace-normal">
                      <ReasonAbout customerId={customerId} reason={item} />
                    </TableCell>
                    <TableCell className="min-w-32 whitespace-normal">{raisedText(item)}</TableCell>
                    <TableCell className="min-w-40 whitespace-normal">
                      <StatusBadge status={word} tone={tone} />
                      <ClosedText customerId={customerId} reason={item} />
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
          {data && items.length === 0 ? (
            <div className="flex flex-wrap items-center gap-3 px-4 py-3">
              <Muted>{filtered ? "No reason matches these filters." : "No advice is due for review."}</Muted>
              {filtered ? (
                <Button type="button" variant="outline" size="sm" onClick={() => setParams(new URLSearchParams({ page: "1" }))}>
                  Clear filters
                </Button>
              ) : null}
            </div>
          ) : null}
        </CardContent>
      </Card>
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={(next) => setParam("page", String(next))} />
    </Page>
  );
}
