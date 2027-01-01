import { useState } from "react";
import { Link } from "react-router";
import { FilterBar, Muted, recordLinkClass, TextField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { Fold } from "@/features/advice/Fold";
import { addressText } from "@/features/dueDiligence/dueDiligenceParts";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import {
  type UnitHolder,
  type UnitRegisterLine,
  useGetUnitRegisterLinesQuery,
  useGetUnitRegisterQuery,
} from "@/features/managedFunds/managedFundsApi";
import { NoUnit } from "@/features/managedFunds/NoUnit";
import { formatUnits } from "@/features/managedFunds/units";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";

const kindWords: Record<string, string> = { Issue: "Issued", Cancellation: "Cancelled" };

/** The reasons Application and Redemption are the words of the page (adviser-portal-fund-pricing-errors PE35; adviser-portal-fund-tax
 * FT37). */
const reasonWords: Record<string, string> = {
  PricingErrorCompensation: "Pricing error compensation",
  Tax: "Tax of a quarter",
  TaxCredit: "Tax credit of a quarter",
};

function CustomerLink({ row }: { row: Pick<UnitHolder, "customerId" | "customerName"> }) {
  return <Link to={`/customers/${row.customerId}`} className={recordLinkClass}>{row.customerName}</Link>;
}

function AccountLink({ row }: { row: Pick<UnitHolder, "accountId" | "accountName"> }) {
  return <Link to={`/accounts/${row.accountId}`} className={recordLinkClass}>{row.accountName}</Link>;
}

function HolderTable({ holders }: { holders: UnitHolder[] }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Unit holders">
          <TableHeader>
            <TableRow>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead>Address</TableHead>
              <TableHead numeric>Units</TableHead>
              <TableHead>First issued</TableHead>
              <TableHead>Last changed</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {holders.map((holder) => (
              <TableRow key={holder.accountId}>
                <TableCell><CustomerLink row={holder} /></TableCell>
                <TableCell><AccountLink row={holder} /></TableCell>
                <TableCell className="min-w-56 whitespace-normal">
                  {holder.address ? addressText(holder.address) : "No address recorded"}
                </TableCell>
                <TableCell numeric>{formatUnits(holder.units)}</TableCell>
                <TableCell>{holder.firstIssuedOn}</TableCell>
                <TableCell>{holder.lastChangedOn}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

function LineTable({ lines }: { lines: UnitRegisterLine[] }) {
  const { base } = useFundPage();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Lines of the register">
          <TableHeader>
            <TableRow>
              <TableHead>Day</TableHead>
              <TableHead>Kind</TableHead>
              <TableHead>Reason</TableHead>
              <TableHead numeric>Units</TableHead>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead />
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line) => (
              <TableRow key={line.id}>
                <TableCell>{line.date}</TableCell>
                <TableCell>{kindWords[line.kind] ?? line.kind}</TableCell>
                <TableCell>{reasonWords[line.reason] ?? line.reason}</TableCell>
                <TableCell numeric>{formatUnits(line.units)}</TableCell>
                <TableCell><CustomerLink row={line} /></TableCell>
                <TableCell><AccountLink row={line} /></TableCell>
                <TableCell>
                  <div className="flex gap-3">
                    {line.dealingInstructionId ? (
                      <Link to={`/dealing-instructions/${line.dealingInstructionId}`} className={recordLinkClass}>Instruction</Link>
                    ) : null}
                    {line.pricingErrorId ? (
                      <Link to={`${base}/pricing-errors/${line.pricingErrorId}`} className={recordLinkClass}>Pricing error</Link>
                    ) : null}
                    <Link to={`/transactions/${line.transactionId}`} className={recordLinkClass}>Transaction</Link>
                  </div>
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** FU27: read only when it is opened. Its filters and its page are its own, so they are not in the address. */
function Lines({ fundId }: { fundId: string }) {
  const [filters, setFilters] = useState({ from: "", to: "", page: 1 });
  const { data, isError } = useGetUnitRegisterLinesQuery({ fundId, ...filters, pageSize: 20 });
  return (
    <div className="flex flex-col gap-4">
      <FilterBar>
        <TextField
          id="register-lines-from" width="short" type="date" label="From" value={filters.from}
          onChange={(event) => setFilters({ ...filters, from: event.target.value, page: 1 })}
        />
        <TextField
          id="register-lines-to" width="short" type="date" label="To" value={filters.to}
          onChange={(event) => setFilters({ ...filters, to: event.target.value, page: 1 })}
        />
      </FilterBar>
      {!data ? (
        <Muted>{isError ? "The lines of the register could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>No line of the register.</Muted>
      ) : (
        <LineTable lines={data.items} />
      )}
      <Pager page={filters.page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={(page) => setFilters({ ...filters, page })} />
    </div>
  );
}

function Register({ fundId }: { fundId: string }) {
  const { page, value, change, goTo } = useListParams();
  const date = value("date");
  const { data, isError } = useGetUnitRegisterQuery({ fundId, date, page, pageSize: 20 });
  return (
    <div className="flex flex-col gap-4">
      <FilterBar>
        <TextField id="register-date" width="short" type="date" label="As at" value={date} onChange={(event) => change({ date: event.target.value })} />
      </FilterBar>
      {data ? (
        <div className="flex flex-wrap gap-x-6 gap-y-1 text-sm">
          <p>{`Units on issue: ${formatUnits(data.unitsOnIssue)}`}</p>
          <p>{`${data.totalCount} unit holder(s)`}</p>
        </div>
      ) : null}
      {!data ? (
        <Muted>{isError ? "The unit register could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>Nobody holds a unit of this fund.</Muted>
      ) : (
        <HolderTable holders={data.items} />
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
      <Muted>
        The register dates an issue or a cancellation on its pricing day. The ledger books it when it is dealt, two days later or
        more, so the holdings of an account can differ from this list for the days between.
      </Muted>
    </div>
  );
}

/** adviser-portal-managed-funds "Register" (FU26, FU27). */
export function UnitRegisterTab() {
  const { fund } = useFundPage();
  return fund.unit ? (
    <div className="flex flex-col gap-6">
      <Register fundId={fund.id} />
      <section>
        <Fold label="Lines">
          <Lines fundId={fund.id} />
        </Fold>
      </section>
    </div>
  ) : (
    <NoUnit />
  );
}
