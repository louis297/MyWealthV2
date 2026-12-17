import { useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { CheckField, FilterBar, Page, PageHeading, recordLinkClass, SelectField, StatusBadge, TextField } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAdvisersQuery } from "@/features/advisers/advisersApi";
import { useGetCustomersQuery, type Customer } from "@/features/customers/customersApi";
import {
  changeStatus,
  dueDiligenceFilters,
  localDay,
  notApprovedStatuses,
  recordStatus,
  relationshipEndedWord,
  restrictedWord,
} from "@/features/dueDiligence/dueDiligenceLabels";
import { reviewDueWord } from "@/features/review/reviewLabels";
import { isComplianceOfficer, roles } from "@/features/session/roles";
import { Button } from "@/components/ui/button";
import { Pager } from "@/shared/components/Pager";
import { cn } from "cn";
import { personStatusTone } from "@/shared/status/personStatus";

function createdDate(value: string) {
  return value.slice(0, 10);
}

/** The filters of the list kept in the address; "Clear filters" removes them all. */
const filterKeys = ["search", "enabledOnly", "adviserId", "dueDiligence", "notApproved", "restricted", "reviewDue"];

/** adviser-portal-due-diligence "The Customers list": the state of the record, from the Customer item. */
function DueDiligenceCell({ customer }: { customer: Customer }) {
  const state = customer.dueDiligence;
  if (!state) {
    return null;
  }
  const status = recordStatus(state.status);
  const change = state.change ? changeStatus(state.change) : null;
  return (
    <div className="flex flex-col gap-1">
      <div className="flex flex-wrap gap-1">
        <StatusBadge status={status.word} tone={status.tone} />
        {change ? <StatusBadge status={change.word} tone={change.tone} /> : null}
        {/* adviser-portal-due-diligence-review "The Customers list": the mark after the badges of the state (RV4). */}
        {state.reviewDue ? <StatusBadge status={reviewDueWord.word} tone={reviewDueWord.tone} /> : null}
      </div>
      {state.status !== "None" && state.since ? (
        <span className="text-xs text-muted-foreground">since {localDay(state.since)}</span>
      ) : null}
    </div>
  );
}

export function CustomersListPage() {
  const me = useAppSelector((state) => state.session.currentUser);
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  const search = params.get("search") ?? "";
  const enabledOnly = params.get("enabledOnly") === "true";
  const adviserId = params.get("adviserId") ?? "";
  const dueDiligenceParam = params.get("dueDiligence") ?? "";
  const dueDiligence = dueDiligenceFilters.some((item) => item.value === dueDiligenceParam) ? dueDiligenceParam : "";
  const notApproved = params.get("notApproved") === "true";
  const restricted = params.get("restricted") === "true";
  const reviewDue = params.get("reviewDue") === "true";
  const filtered = filterKeys.some((key) => params.has(key));
  const isTenantAdmin = me?.role === roles.tenantAdmin;
  // compliance-role R23: an officer reads the whole firm, and reads no Adviser, so has no filter by Adviser.
  const isOfficer = isComplianceOfficer(me?.role);
  const [searchInput, setSearchInput] = useState(search);

  useEffect(() => {
    setSearchInput(search);
  }, [search]);

  useEffect(() => {
    const handle = window.setTimeout(() => {
      const next = searchInput.trim();
      if (next === search) {
        return;
      }
      const updated = new URLSearchParams(params);
      if (next) {
        updated.set("search", next);
      } else {
        updated.delete("search");
      }
      updated.set("page", "1");
      setParams(updated);
    }, 300);
    return () => window.clearTimeout(handle);
  }, [searchInput, search, params, setParams]);

  const { data } = useGetCustomersQuery({
    page,
    search: search || undefined,
    enabledOnly: enabledOnly || undefined,
    adviserId: isTenantAdmin && adviserId ? adviserId : undefined,
    dueDiligenceSubmissionStatus: dueDiligence || undefined,
    dueDiligenceStatus: notApproved ? notApprovedStatuses : undefined,
    restricted: restricted || undefined,
    reviewDue: reviewDue || undefined,
  });

  const { data: advisers } = useGetAdvisersQuery(
    { page: 1, pageSize: 100 },
    { skip: !isTenantAdmin },
  );

  const adviserNames = new Map((advisers?.items ?? []).map((item) => [item.id, item.name]));

  function adviserName(id: string) {
    if (isOfficer) {
      return "";
    }
    if (!isTenantAdmin) {
      return me?.name ?? "Me";
    }
    return adviserNames.get(id) ?? "";
  }

  function updateParam(key: string, value: string | null) {
    const updated = new URLSearchParams(params);
    if (value) {
      updated.set(key, value);
    } else {
      updated.delete(key);
    }
    if (key !== "page") {
      updated.set("page", "1");
    }
    setParams(updated);
  }

  function clearFilters() {
    setSearchInput("");
    setParams(new URLSearchParams({ page: "1" }));
  }

  const items = data?.items ?? [];

  return (
    <Page>
      <PageHeading
        title="Customers"
        actions={
          isOfficer ? null : (
            <Link to="/customers/new" className={cn(buttonVariants({ size: "sm" }))}>
              New customer
            </Link>
          )
        }
      />
      <FilterBar>
        <TextField
          id="customers-search"
          label="Search"
          value={searchInput}
          onChange={(event) => setSearchInput(event.target.value)}
        />
        <CheckField checked={enabledOnly} onChange={(event) => updateParam("enabledOnly", event.target.checked ? "true" : null)}>
          Active only
        </CheckField>
        {isTenantAdmin ? (
          <SelectField
            id="customers-adviser"
            label="Adviser"
            value={adviserId}
            onChange={(event) => updateParam("adviserId", event.target.value || null)}
          >
            <SelectItem value="">All</SelectItem>
            {(advisers?.items ?? []).map((item) => (
              <SelectItem key={item.id} value={item.id}>
                {item.name}
              </SelectItem>
            ))}
          </SelectField>
        ) : null}
        <SelectField
          id="customers-due-diligence"
          label="Due diligence"
          value={dueDiligence}
          onChange={(event) => updateParam("dueDiligence", event.target.value || null)}
        >
          <SelectItem value="">All</SelectItem>
          {dueDiligenceFilters.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
        <CheckField checked={notApproved} onChange={(event) => updateParam("notApproved", event.target.checked ? "true" : null)}>
          Not approved
        </CheckField>
        <CheckField checked={restricted} onChange={(event) => updateParam("restricted", event.target.checked ? "true" : null)}>
          Restricted
        </CheckField>
        <CheckField checked={reviewDue} onChange={(event) => updateParam("reviewDue", event.target.checked ? "true" : null)}>
          Due for review
        </CheckField>
      </FilterBar>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Name</TableHead>
                <TableHead>Email</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>Due diligence</TableHead>
                <TableHead>Adviser</TableHead>
                <TableHead>Created</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {items.map((item) => (
                <TableRow key={item.id}>
                  <TableCell>
                    <Link to={`/customers/${item.id}`} className={recordLinkClass}>
                      {item.name}
                    </Link>
                  </TableCell>
                  <TableCell>{item.email}</TableCell>
                  <TableCell>
                    <div className="flex flex-wrap gap-1">
                      <StatusBadge status={item.status} tone={personStatusTone(item.status)} />
                      {item.restricted ? <StatusBadge status={restrictedWord.word} tone={restrictedWord.tone} /> : null}
                      {/* adviser-portal-due-diligence-file DF1: the mark, with no day and no filter (point 7). */}
                      {item.relationship ? <StatusBadge status={relationshipEndedWord.word} tone={relationshipEndedWord.tone} /> : null}
                    </div>
                  </TableCell>
                  <TableCell>
                    <DueDiligenceCell customer={item} />
                  </TableCell>
                  <TableCell>{adviserName(item.adviserId)}</TableCell>
                  <TableCell>{createdDate(item.created)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
          {data && items.length === 0 && filtered ? (
            <div className="flex flex-wrap items-center gap-3 px-4 py-3">
              <p className="text-sm text-muted-foreground">No customer matches these filters.</p>
              <Button type="button" variant="outline" size="sm" onClick={clearFilters}>
                Clear filters
              </Button>
            </div>
          ) : null}
        </CardContent>
      </Card>
      <Pager
        page={page}
        pageSize={20}
        totalCount={data?.totalCount ?? 0}
        onPage={(next) => updateParam("page", String(next))}
      />
    </Page>
  );
}
