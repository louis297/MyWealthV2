import { useState } from "react";
import { Link } from "react-router";
import { CheckField, Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { useListParams } from "@/features/managedFunds/useListParams";
import {
  askedFor,
  directionWords,
  kindWords,
  settlementFailureWords,
  settlementStatusWords,
  settlementTone,
} from "@/features/unitDealing/dealingText";
import {
  type DealingInstruction,
  type DealingSettlement,
  useGetDealingFundsQuery,
  useGetDealingInstructionsQuery,
  useGetDealingSettlementsQuery,
} from "@/features/unitDealing/unitDealingApi";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/** What an instruction entered now would get. The read leaves out a Closed fund. */
function NextInstruction() {
  const { fund } = useFundPage();
  const { data, isError } = useGetDealingFundsQuery(undefined, { refetchOnMountOrArgChange: true });
  const entry = data?.items.find((item) => item.managedFundId === fund.id);
  const through = fund.unit?.dealtThrough;
  return (
    <div className="flex flex-col gap-1 text-sm">
      {fund.status !== "Open" ? (
        <p>A closed fund takes no instruction.</p>
      ) : entry ? (
        <p>{`An instruction entered now gets the price of ${entry.nextPricingDay}, with a cut-off at ${formatInstant(entry.nextCutOffAt)}.`}</p>
      ) : (
        <Muted>{isError ? "The next pricing day could not be read." : "Loading…"}</Muted>
      )}
      <p>{through ? `Dealt through ${through}.` : "Not dealt yet."}</p>
    </div>
  );
}

function WaitingTable({ items }: { items: DealingInstruction[] }) {
  const { money } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Waiting instructions">
          <TableHeader>
            <TableRow>
              <TableHead>Entered</TableHead>
              <TableHead>Kind</TableHead>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead numeric>Asked for</TableHead>
              <TableHead>Pricing day</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((item) => (
              <TableRow key={item.id}>
                <TableCell>
                  <Link to={`/dealing-instructions/${item.id}`} className={recordLinkClass}>{formatInstant(item.enteredAt)}</Link>
                </TableCell>
                <TableCell>{kindWords[item.kind] ?? item.kind}</TableCell>
                <TableCell>
                  <Link to={`/customers/${item.customerId}`} className={recordLinkClass}>{item.customerName}</Link>
                </TableCell>
                <TableCell>
                  <Link to={`/accounts/${item.accountId}`} className={recordLinkClass}>{item.accountName}</Link>
                </TableCell>
                <TableCell numeric>{askedFor(item, money)}</TableCell>
                <TableCell>{item.pricingDay}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

function Waiting() {
  const { fund } = useFundPage();
  const [page, setPage] = useState(1);
  const { data, isError } = useGetDealingInstructionsQuery({ managedFundId: fund.id, status: "Waiting", page, pageSize: 20 });
  const waiting = fund.unit?.waitingInstructions ?? 0;
  return (
    <Section title="Waiting">
      {waiting > 0 ? (
        <p className="text-sm">{waiting === 1 ? "1 instruction waits for a price." : `${waiting} instructions wait for a price.`}</p>
      ) : null}
      {!data ? (
        <Muted>{isError ? "The instructions could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>No instruction waits.</Muted>
      ) : (
        <WaitingTable items={data.items} />
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={setPage} />
    </Section>
  );
}

function SettlementTable({ items, base }: { items: DealingSettlement[]; base: string }) {
  const { money } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Dealing settlements">
          <TableHeader>
            <TableRow>
              <TableHead>Pricing day</TableHead>
              <TableHead>Direction</TableHead>
              <TableHead numeric>Amount</TableHead>
              <TableHead numeric>Instructions</TableHead>
              <TableHead>Reference</TableHead>
              <TableHead>Status</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {items.map((item) => (
              <TableRow key={item.id}>
                <TableCell>
                  <Link to={`${base}/dealing/settlements/${item.id}`} className={recordLinkClass}>{item.pricingDay}</Link>
                </TableCell>
                <TableCell className="min-w-56 whitespace-normal">{directionWords[item.direction] ?? item.direction}</TableCell>
                <TableCell numeric>{money(item.amount, item.currency)}</TableCell>
                {/* A compensation pays lines of a pricing error, and no instruction. */}
                <TableCell numeric>{item.direction === "Compensation" ? null : item.instructionCount}</TableCell>
                <TableCell>{item.reference}</TableCell>
                <TableCell>
                  <StatusBadge status={settlementStatusWords[item.status] ?? item.status} tone={settlementTone(item.status)} />
                  {item.failure ? (
                    <span className="mt-1 block text-xs text-muted-foreground">{settlementFailureWords[item.failure] ?? item.failure}</span>
                  ) : null}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

function Settlements() {
  const { fund, base } = useFundPage();
  const { page, value, change, goTo } = useListParams();
  const completed = value("completed") === "1";
  const { data, isError } = useGetDealingSettlementsQuery({ fundId: fund.id, open: !completed, page });
  return (
    <Section title="Dealing settlements">
      <Muted>
        One payment moves the money of all the applications, and one that of all the redemptions, of a pricing day between the client money account and the fund's bank account.
      </Muted>
      <CheckField checked={completed} onChange={(event) => change({ completed: event.target.checked ? "1" : "" })}>
        Show completed
      </CheckField>
      {!data ? (
        <Muted>{isError ? "The dealing settlements could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{completed ? "This fund has no dealing settlement." : "No dealing settlement is open."}</Muted>
      ) : (
        <SettlementTable items={data.items} base={base} />
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </Section>
  );
}

/** adviser-portal-fund-dealing "The tab Dealing of a fund" (UD20, UD21). */
export function FundDealingTab() {
  const { fund } = useFundPage();
  if (!fund.unit) {
    return <Muted>This fund has no unit, so nobody can deal in it.</Muted>;
  }
  return (
    <div className="flex flex-col gap-6">
      <NextInstruction />
      <Waiting />
      <Settlements />
    </div>
  );
}
