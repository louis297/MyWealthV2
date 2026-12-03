import { useEffect, useState } from "react";
import { Link, useSearchParams } from "react-router";
import {
  CheckField,
  CustodyTag,
  FilterBar,
  Muted,
  Page,
  PageHeading,
  recordLinkClass,
  SelectField,
  StatusBadge,
  TextField,
} from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAccountsQuery } from "@/features/accounts/accountsApi";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { formatAmount, formatMoney } from "@/shared/format/money";
import { Pager } from "@/shared/components/Pager";
import { accountStatusTone } from "@/features/accounts/accountStatus";

/** adviser-portal-accounts-list "Filters": Status opens on Open; All sends no status. */
const statuses = ["Open", "Closed", "All"] as const;
type StatusFilter = (typeof statuses)[number];

/** The four types an account can be opened with (accounts R8); "" is All. */
const types = ["", "Bank", "Brokerage", "Cash", "Other"] as const;
const custodyModes = ["", "Custodial", "External"] as const;

/** A value the page does not know is read as the default of its filter (AL4). */
function known<T extends string>(value: string | null, options: readonly T[], fallback: T): T {
  return options.find((option) => option === value) ?? fallback;
}

/** AL4: a filter at its default, and page 1, are not in the address; a change of a filter shows page 1. */
function withParam(params: URLSearchParams, key: string, value: string | null) {
  const updated = new URLSearchParams(params);
  if (value && !(key === "page" && value === "1")) {
    updated.set(key, value);
  } else {
    updated.delete(key);
  }
  if (key !== "page") {
    updated.delete("page");
  }
  return updated;
}

export function AccountsListPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  // adviser-portal-advisory-fees FA29: kept in the address as unpaidFee=1.
  const unpaidOnly = params.get("unpaidFee") === "1";
  const status: StatusFilter = known(params.get("status"), statuses, "Open");
  const type = known(params.get("type"), types, "");
  const custodyMode = known(params.get("custodyMode"), custodyModes, "");
  const search = params.get("search")?.trim() ?? "";
  const [searchInput, setSearchInput] = useState(search);

  useEffect(() => {
    setSearchInput(search);
  }, [search]);

  // AL3: the trimmed text is sent 300 ms after the last key, as the customers list does.
  useEffect(() => {
    const handle = window.setTimeout(() => {
      const next = searchInput.trim();
      if (next === search) {
        return;
      }
      setParams(withParam(params, "search", next || null));
    }, 300);
    return () => window.clearTimeout(handle);
  }, [searchInput, search, params, setParams]);

  const { data } = useGetAccountsQuery({
    page,
    search: search || undefined,
    type: type || undefined,
    custodyMode: custodyMode || undefined,
    hasUnpaidAdvisoryFee: unpaidOnly || undefined,
    status: status === "All" ? undefined : status,
  });
  const currencies = useGetCurrenciesQuery();
  const places = (code: string) => currencies.data?.find((item) => item.code === code)?.decimalPlaces;

  function updateParam(key: string, value: string | null) {
    setParams(withParam(params, key, value));
  }

  // AL5, AL10: the filters that differ from their default; the checkbox is told apart for the sentence of FA29.
  const otherFilters = search !== "" || type !== "" || custodyMode !== "" || status !== "Open";
  const filtered = otherFilters || unpaidOnly;
  const empty = data !== undefined && data.items.length === 0;

  function clearFilters() {
    setSearchInput("");
    setParams(new URLSearchParams());
  }

  return (
    <Page>
      <PageHeading title="Accounts" />
      <FilterBar>
        <div className="w-64">
          <TextField
            id="accounts-search"
            label="Search"
            placeholder="Account or customer name"
            value={searchInput}
            onChange={(event) => setSearchInput(event.target.value)}
          />
        </div>
        <div className="w-36">
          <SelectField
            id="accounts-type"
            label="Type"
            value={type}
            onChange={(event) => updateParam("type", event.target.value || null)}
          >
            {types.map((option) => (
              <SelectItem key={option} value={option}>
                {option || "All"}
              </SelectItem>
            ))}
          </SelectField>
        </div>
        <div className="w-36">
          <SelectField
            id="accounts-custody"
            label="Custody"
            value={custodyMode}
            onChange={(event) => updateParam("custodyMode", event.target.value || null)}
          >
            {custodyModes.map((option) => (
              <SelectItem key={option} value={option}>
                {option || "All"}
              </SelectItem>
            ))}
          </SelectField>
        </div>
        <div className="w-32">
          <SelectField
            id="accounts-status"
            label="Status"
            value={status}
            onChange={(event) => updateParam("status", event.target.value === "Open" ? null : event.target.value)}
          >
            {statuses.map((option) => (
              <SelectItem key={option} value={option}>
                {option}
              </SelectItem>
            ))}
          </SelectField>
        </div>
        <CheckField checked={unpaidOnly} onChange={(event) => updateParam("unpaidFee", event.target.checked ? "1" : null)}>
          Unpaid advisory fee
        </CheckField>
        {filtered ? (
          <Button type="button" variant="outline" onClick={clearFilters}>
            Clear filters
          </Button>
        ) : null}
      </FilterBar>
      {!empty ? null : otherFilters ? (
        <Muted>No account matches these filters.</Muted>
      ) : unpaidOnly ? (
        <Muted>No account has an unpaid advisory fee.</Muted>
      ) : (
        <Muted>No open accounts.</Muted>
      )}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Account</TableHead>
                <TableHead>Customer</TableHead>
                <TableHead>Type</TableHead>
                <TableHead>Custody</TableHead>
                <TableHead>Currency</TableHead>
                <TableHead numeric>Cash balance</TableHead>
                <TableHead>Status</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {(data?.items ?? []).map((item) => (
                <TableRow key={item.id}>
                  <TableCell>
                    <Link to={`/accounts/${item.id}`} className={recordLinkClass}>
                      {item.name}
                    </Link>
                  </TableCell>
                  <TableCell>
                    <Link to={`/customers/${item.customerId}`} className={recordLinkClass}>
                      {item.customerName}
                    </Link>
                  </TableCell>
                  <TableCell>{item.type}</TableCell>
                  <TableCell>
                    <CustodyTag custodyMode={item.custodyMode} />
                  </TableCell>
                  <TableCell>{item.currency}</TableCell>
                  <TableCell numeric>
                    {formatAmount(item.cashBalance, places(item.currency))}
                    {(item.unpaidAdvisoryFee ?? 0) > 0 ? (
                      <p className="text-muted-foreground text-xs">
                        {`Fee unpaid ${formatMoney(item.unpaidAdvisoryFee ?? 0, item.currency, places(item.currency))}`}
                      </p>
                    ) : null}
                  </TableCell>
                  <TableCell>
                    <StatusBadge status={item.status} tone={accountStatusTone(item.status)} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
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
