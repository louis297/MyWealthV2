import { useEffect, useState } from "react";
import { Muted, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type Account,
  type AdvisoryFeeCharge,
  type AdvisoryFeeRates,
  useGetAdvisoryFeeChargesQuery,
  useGetAdvisoryFeeScheduleQuery,
} from "@/features/accounts/accountsApi";
import { dayInSentence, formatRoundedMinor } from "@/features/accounts/feeFormat";
import { formatAmount, formatMoney } from "@/shared/format/money";

type Kind = "elsewhere" | "open" | "closing" | "closed";

function kindOf(account: Account): Kind {
  if (account.custodyMode !== "Custodial") {
    return "elsewhere";
  }
  if (account.closure?.status === "InProgress") {
    return "closing";
  }
  return account.status === "Open" ? "open" : "closed";
}

/** C62: the bands of a schedule in the Customer's words: one sentence for one band, a small table for several. The page of what a
 * Customer was given on a day shows the rates of that day with it (customer-portal-disclosure C132). */
export function Rates({ rates, currency, label }: { rates: Pick<AdvisoryFeeRates, "bands">; currency: string; label: string }) {
  const bands = rates.bands;
  if (bands.length === 1) {
    return <p className="text-sm">{`${bands[0].ratePercent}% a year of the account's value.`}</p>;
  }
  return (
    <>
      <Table aria-label={label}>
        <TableHeader>
          <TableRow>
            <TableHead>Part of the account's value</TableHead>
            <TableHead numeric>Rate a year</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {bands.map((band, index) => {
            const next = bands[index + 1];
            const part =
              index === 0
                ? `Up to ${formatMoney(next.from, currency)}`
                : next
                  ? `From ${formatAmount(band.from, currency)} to ${formatMoney(next.from, currency)}`
                  : `Above ${formatMoney(band.from, currency)}`;
            return (
              <TableRow key={band.from}>
                <TableCell>{part}</TableCell>
                <TableCell numeric>{`${band.ratePercent}%`}</TableCell>
              </TableRow>
            );
          })}
        </TableBody>
      </Table>
      <p className="text-muted-foreground text-xs">Each rate is charged only on its part of the value.</p>
    </>
  );
}

/** C64: the charges of the account, the latest period first, 12 to a read; "Show earlier" adds the next read. */
function Charges({ account }: { account: Account }) {
  const [page, setPage] = useState(1);
  const [rows, setRows] = useState<AdvisoryFeeCharge[]>([]);
  const read = useGetAdvisoryFeeChargesQuery({ id: account.id, page });
  const data = read.data;

  useEffect(() => {
    if (data) {
      setRows((current) => {
        const known = new Set(current.map((item) => item.id));
        return data.page === 1 ? data.items : [...current, ...data.items.filter((item) => !known.has(item.id))];
      });
    }
  }, [data]);

  if (!data && rows.length === 0) {
    return null;
  }
  const money = (value: number) => formatMoney(value, account.currency);
  return (
    <div className="flex flex-col gap-2">
      <h3 className="text-sm font-medium">Fees charged</h3>
      {rows.length === 0 ? (
        <Muted>No fee has been charged yet.</Muted>
      ) : (
        <>
          <Table aria-label="Fees charged">
            <TableHeader>
              <TableRow>
                <TableHead>Period</TableHead>
                <TableHead numeric>Days</TableHead>
                <TableHead numeric>Average value</TableHead>
                <TableHead numeric>Fee</TableHead>
                <TableHead numeric>Paid</TableHead>
                <TableHead numeric>Still owed</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {rows.map((item) => (
                <TableRow key={item.id}>
                  <TableCell>{`${item.periodFrom} to ${item.periodTo}`}</TableCell>
                  <TableCell numeric>{item.days}</TableCell>
                  <TableCell numeric>{money(item.averageValue)}</TableCell>
                  <TableCell numeric>
                    {money(item.amount)}
                    {item.waivedAmount > 0 ? (
                      <p className="text-muted-foreground text-xs whitespace-normal">
                        {`${money(item.waivedAmount)} of this fee was waived by your adviser's firm.`}
                      </p>
                    ) : null}
                  </TableCell>
                  <TableCell numeric>{money(item.collectedAmount)}</TableCell>
                  <TableCell numeric>{item.unpaidAmount > 0 ? money(item.unpaidAmount) : "—"}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
          <p className="text-muted-foreground text-xs">
            The fee of a period is the daily fees of its days added up. The average value is the average of the account's
            value over those days.
          </p>
          {data && data.totalCount > rows.length ? (
            <Button type="button" variant="outline" size="sm" className="self-start" onClick={() => setPage(page + 1)}>
              Show earlier
            </Button>
          ) : null}
        </>
      )}
    </div>
  );
}

/**
 * customer-portal-advisory-fees C62–C64, C67: the "Advisory fee" section of an account held on the platform. Read
 * only; the rates are read only for an Open account that is not being closed.
 */
export function AdvisoryFeeSection({ account }: { account: Account }) {
  const kind = kindOf(account);
  const schedule = useGetAdvisoryFeeScheduleQuery(account.id, { skip: kind !== "open" });
  if (kind === "elsewhere") {
    return null;
  }
  // C62: while the schedule read has not answered the section waits; when it fails it shows what it has.
  if (kind === "open" && schedule.isLoading) {
    return null;
  }
  const rates = schedule.data;
  const accrued = account.accruedAdvisoryFee ?? 0;
  const something =
    kind === "open"
      ? Boolean(rates?.current || (rates?.upcoming.length ?? 0) > 0 || accrued > 0 || account.advisoryFeeAccruedThrough)
      : Boolean(account.advisoryFeeAccruedThrough);
  if (!something) {
    return null;
  }
  const currency = account.currency;

  return (
    <Section title="Advisory fee">
      <Card>
        <CardContent className="flex flex-col gap-3">
          {kind === "closed" ? <Muted>This account is closed and is no longer charged.</Muted> : null}
          {kind === "open" ? (
            <>
              <p className="text-sm">
                Your adviser's firm charges this fee for its advice. It is worked out each day on the value of this
                account, cash included, and taken from the account's cash after the end of each month.
              </p>
              {rates ? (
                <>
                  {rates.current ? (
                    <div className="flex flex-col gap-2">
                      <h3 className="text-sm font-medium">Rates now</h3>
                      <Rates rates={rates.current} currency={currency} label="Rates now" />
                    </div>
                  ) : (
                    <p className="text-sm">No advisory fee is charged on this account now.</p>
                  )}
                  {rates.upcoming.map((row) => (
                    <div key={row.id} className="flex flex-col gap-2">
                      <h3 className="text-sm font-medium">{`From ${dayInSentence(row.effectiveFrom)} the rates are:`}</h3>
                      <Rates rates={row} currency={currency} label={`From ${dayInSentence(row.effectiveFrom)}`} />
                    </div>
                  ))}
                </>
              ) : null}
              {accrued > 0 ? (
                <div className="flex flex-col gap-1">
                  <p className="text-sm">{`Fee so far, not charged yet: about ${formatRoundedMinor(accrued, currency)}`}</p>
                  {account.advisoryFeeAccruedThrough ? (
                    <p className="text-muted-foreground text-xs">
                      {`Counted up to ${dayInSentence(account.advisoryFeeAccruedThrough)}. Each day is added two days later.`}
                    </p>
                  ) : null}
                </div>
              ) : null}
            </>
          ) : null}
          {/* C64: an account that was never accrued has no charge, so the read is not sent. */}
          {account.advisoryFeeAccruedThrough ? <Charges account={account} /> : null}
        </CardContent>
      </Card>
    </Section>
  );
}
