import { useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { FilterBar, Muted, Page, PageHeading, recordLinkClass, SelectField, StatusBadge, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetRelianceArrangementsQuery } from "@/features/reliance/relianceApi";
import {
  arrangementStatus,
  bases,
  basisLabel,
  directionLabel,
  directions,
  inUseLines,
  overList,
  statusFilters,
} from "@/features/reliance/relianceLabels";
import { holdsCompliancePermissions } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";
import { cn } from "cn";

/**
 * adviser-portal-due-diligence-reliance "The arrangements of the firm": the arrangements, ordered by the server by the
 * firm name, with four filters kept in the address. It opens on "In force" (point 9). "New arrangement" is for a
 * holder of the compliance permissions.
 */
export function RelianceArrangementsPage() {
  const [params, setParams] = useSearchParams();
  const holder = useAppSelector((state) => holdsCompliancePermissions(state.session.currentUser));
  const page = Number(params.get("page") || "1") || 1;
  const search = params.get("search") ?? "";
  const direction = directions.find((item) => item.value === params.get("direction"))?.value ?? "";
  const basis = bases.find((item) => item.value === params.get("basis"))?.value ?? "";
  const status = statusFilters.find((item) => item.value === params.get("status")) ?? statusFilters[0];
  const [searchInput, setSearchInput] = useState(search);

  useEffect(() => {
    setSearchInput(search);
  }, [search]);

  useEffect(() => {
    const handle = window.setTimeout(() => {
      const next = searchInput.trim();
      if (next !== search) {
        update({ search: next || null });
      }
    }, 300);
    return () => window.clearTimeout(handle);
  });

  const { data, isError } = useGetRelianceArrangementsQuery(
    { search: search || undefined, direction: direction || undefined, basis: basis || undefined, status: status.sent, page },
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
  const filtered = Boolean(search || direction || basis);
  return (
    <Page>
      <PageHeading
        title="Reliance arrangements"
        actions={
          holder ? (
            <Link to="/reliance-arrangements/new" className={cn(buttonVariants({ size: "sm" }))}>
              New arrangement
            </Link>
          ) : null
        }
      />
      <Muted>{overList}</Muted>
      <FilterBar>
        <TextField id="reliance-search" label="Search" value={searchInput} onChange={(event) => setSearchInput(event.target.value)} />
        <SelectField
          id="reliance-direction"
          label="Direction"
          value={direction || "All"}
          onChange={(event) => update({ direction: event.target.value === "All" ? null : event.target.value })}
        >
          <SelectItem value="All">All</SelectItem>
          {directions.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
        <SelectField id="reliance-status" label="Status" value={status.value} onChange={(event) => update({ status: event.target.value })}>
          {statusFilters.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
        <SelectField
          id="reliance-basis"
          label="Basis"
          value={basis || "All"}
          onChange={(event) => update({ basis: event.target.value === "All" ? null : event.target.value })}
        >
          <SelectItem value="All">All</SelectItem>
          {bases.map((item) => (
            <SelectItem key={item.value} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
      </FilterBar>
      {isError ? <Muted>The arrangements could not be read.</Muted> : null}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Firm</TableHead>
                <TableHead>Direction</TableHead>
                <TableHead>Basis</TableHead>
                <TableHead>Agreed on</TableHead>
                <TableHead>Status</TableHead>
                <TableHead>In use</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {items.map((item) => {
                const word = arrangementStatus(item.status);
                return (
                  <TableRow key={item.id}>
                    <TableCell className="min-w-48 whitespace-normal">
                      <Link to={`/reliance-arrangements/${item.id}`} className={cn(recordLinkClass, "block")}>
                        {item.firmName}
                      </Link>
                      <span className="block text-xs text-muted-foreground">{item.countryName}</span>
                    </TableCell>
                    <TableCell>{directionLabel(item.direction)}</TableCell>
                    <TableCell className="min-w-40 whitespace-normal">{basisLabel(item.basis)}</TableCell>
                    <TableCell>{item.agreedOn}</TableCell>
                    <TableCell>
                      <StatusBadge status={word.word} tone={word.tone} />
                      {item.ended ? <span className="block text-xs text-muted-foreground">{`on ${item.ended.on}`}</span> : null}
                    </TableCell>
                    <TableCell className="min-w-44 whitespace-normal">
                      {inUseLines(item).map((line) => (
                        <span key={line} className="block">
                          {line}
                        </span>
                      ))}
                    </TableCell>
                  </TableRow>
                );
              })}
            </TableBody>
          </Table>
          {data && items.length === 0 ? (
            filtered ? (
              <div className="flex flex-wrap items-center gap-3 px-4 py-3">
                <p className="text-sm text-muted-foreground">No arrangement matches these filters.</p>
                <Button type="button" variant="outline" size="sm" onClick={() => setParams(new URLSearchParams())}>
                  Clear filters
                </Button>
              </div>
            ) : (
              <p className="px-4 py-3 text-sm text-muted-foreground">No reliance arrangement.</p>
            )
          ) : null}
        </CardContent>
      </Card>
      <Pager
        page={page}
        pageSize={20}
        totalCount={data?.totalCount ?? 0}
        onPage={(next) => setParams(new URLSearchParams({ ...Object.fromEntries(params), page: String(next) }))}
      />
    </Page>
  );
}
