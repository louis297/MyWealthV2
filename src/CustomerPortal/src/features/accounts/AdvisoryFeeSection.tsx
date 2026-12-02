import { Muted, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type Account,
  type AdvisoryFeeRates,
  useGetAdvisoryFeeScheduleQuery,
} from "@/features/accounts/accountsApi";
import { dayInSentence, formatMinor, formatMinorNumber, formatRoundedMinor } from "@/features/accounts/feeFormat";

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

/** C62: the bands of a schedule in the Customer's words: one sentence for one band, a small table for several. */
function Rates({ rates, currency, label }: { rates: AdvisoryFeeRates; currency: string; label: string }) {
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
            <TableHead>Rate a year</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {bands.map((band, index) => {
            const next = bands[index + 1];
            const part =
              index === 0
                ? `Up to ${formatMinor(next.from, currency)}`
                : next
                  ? `From ${formatMinorNumber(band.from, currency)} to ${formatMinor(next.from, currency)}`
                  : `Above ${formatMinor(band.from, currency)}`;
            return (
              <TableRow key={band.from}>
                <TableCell>{part}</TableCell>
                <TableCell>{`${band.ratePercent}%`}</TableCell>
              </TableRow>
            );
          })}
        </TableBody>
      </Table>
      <p className="text-muted-foreground text-xs">Each rate is charged only on its part of the value.</p>
    </>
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
        </CardContent>
      </Card>
    </Section>
  );
}
