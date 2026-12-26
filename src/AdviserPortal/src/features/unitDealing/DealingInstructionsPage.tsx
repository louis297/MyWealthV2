import { Link } from "react-router";
import { FilterBar, Muted, Page, PageHeading, recordLinkClass, SelectField, TextField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useMoney } from "@/features/managedFunds/fundText";
import { useListParams } from "@/features/managedFunds/useListParams";
import { askedFor, dealOf, instructionStatus, kindWords, statusWords } from "@/features/unitDealing/dealingText";
import { FundName } from "@/features/unitDealing/FundName";
import { type DealingInstruction, useGetDealingFundsQuery, useGetDealingInstructionsQuery } from "@/features/unitDealing/unitDealingApi";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

function Instructions({ items }: { items: DealingInstruction[] }) {
  const { money } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Applications and redemptions">
          <TableHeader>
            <TableRow>
              <TableHead>Entered</TableHead>
              <TableHead>Kind</TableHead>
              <TableHead>Fund</TableHead>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead numeric>Asked for</TableHead>
              <TableHead>Pricing day</TableHead>
              <TableHead>Status</TableHead>
              <TableHead numeric>Deal</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((item) => (
              <TableRow key={item.id}>
                <TableCell>
                  <Link to={`/dealing-instructions/${item.id}`} className={recordLinkClass}>{formatInstant(item.enteredAt)}</Link>
                </TableCell>
                <TableCell>{kindWords[item.kind] ?? item.kind}</TableCell>
                <TableCell className="min-w-36 whitespace-normal">
                  <FundName item={item} />
                </TableCell>
                <TableCell className="min-w-28 whitespace-normal">
                  <Link to={`/customers/${item.customerId}`} className={recordLinkClass}>{item.customerName}</Link>
                </TableCell>
                <TableCell className="min-w-28 whitespace-normal">
                  <Link to={`/accounts/${item.accountId}`} className={recordLinkClass}>{item.accountName}</Link>
                </TableCell>
                <TableCell numeric>{askedFor(item, money)}</TableCell>
                <TableCell>{item.pricingDay}</TableCell>
                <TableCell className="min-w-28 whitespace-normal">{instructionStatus(item)}</TableCell>
                <TableCell numeric className="min-w-36 whitespace-normal">{dealOf(item, money)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

const filters = ["kind", "status", "managedFundId", "pricingDay", "from", "to"] as const;

/** adviser-portal-fund-dealing "The list of instructions" (UD13). An instruction is entered from the account it is for. */
export function DealingInstructionsPage() {
  const { page, value, change, goTo } = useListParams();
  const chosen = Object.fromEntries(filters.map((name) => [name, value(name)]));
  const funds = useGetDealingFundsQuery();
  const { data, isError } = useGetDealingInstructionsQuery({ ...chosen, page, pageSize: 20 });
  const select = (name: (typeof filters)[number], label: string, options: [string, string][]) => (
    <SelectField id={`dealing-${name}`} label={label} value={chosen[name]} onChange={(event) => change({ [name]: event.target.value })}>
      <SelectItem value="">All</SelectItem>
      {options.map(([option, words]) => <SelectItem key={option} value={option}>{words}</SelectItem>)}
    </SelectField>
  );
  const day = (name: (typeof filters)[number], label: string) => (
    <TextField
      id={`dealing-${name}`} width="short" type="date" label={label} value={chosen[name]}
      onChange={(event) => change({ [name]: event.target.value })}
    />
  );

  return (
    <Page>
      <PageHeading title="Unit dealing" />
      <FilterBar>
        {select("kind", "Kind", Object.entries(kindWords))}
        {select("status", "Status", Object.entries(statusWords))}
        {select("managedFundId", "Fund", (funds.data?.items ?? []).map((fund) => [fund.managedFundId, fund.name]))}
        {day("pricingDay", "Pricing day")}
        {day("from", "Entered from")}
        {day("to", "Entered to")}
      </FilterBar>
      {!data ? (
        <Muted>{isError ? "The applications and redemptions could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{filters.some((name) => chosen[name]) ? "No application or redemption matches these filters." : "No application or redemption."}</Muted>
      ) : (
        <Instructions items={data.items} />
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </Page>
  );
}
