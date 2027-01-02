import { Fragment, type ReactNode, useState } from "react";
import { Link, useParams } from "react-router";
import { DetailItem, Messages, Muted, recordLinkClass, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isNotFound } from "@/features/dueDiligence/problems";
import { type FundTaxPaymentRecord, type FundTaxQuarter, useGetFundTaxQuarterQuery, useReleaseFundTaxQuarterMutation } from "@/features/fundTax/fundTaxApi";
import { FundTaxLines } from "@/features/fundTax/FundTaxLines";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { sizeOf } from "@/features/fundTax/fundTaxPaymentSums";
import {
  amountsIn,
  centsText,
  daysOf,
  directionWords,
  incomeText,
  outcomeWords,
  quarterName,
  quarterStatusWords,
  twoDaysSentence,
} from "@/features/fundTax/fundTaxText";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";
import { QuarterNotFound } from "@/features/fundTax/QuarterNotFound";
import { QuarterReturnFigures } from "@/features/fundTax/QuarterReturnFigures";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { formatUnitPrice, waitsClass } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";
import { formatMoney } from "@/shared/format/money";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** The days that are not complete, each a link to its attribution. */
function IncompleteDays({ days }: { days: string[] }) {
  const { base } = useFundTaxPage();
  return (
    <p className="text-sm">
      {"Days that are not complete: "}
      {days.map((day, index) => (
        <Fragment key={day}>
          {index > 0 ? ", " : null}
          <Link to={`${base}/attributions/${day}`} className={recordLinkClass}>{day}</Link>
        </Fragment>
      ))}
    </p>
  );
}

/** What the status of a quarter means now. */
function StatusSentence({ quarter }: { quarter: FundTaxQuarter }) {
  switch (quarter.status) {
    case "Held":
      return (
        <p className={cn("text-sm", waitsClass)}>
          {`This quarter is held. ${quarter.incompleteDays.length} day(s) of it are not complete, so its lines are worked out from figures that leave something out. Nothing is applied until a person releases it.`}
        </p>
      );
    case "Ready":
      return (
        <p className="text-sm">
          This quarter is ready. The valuation run applies it when it next deals a pricing day of the fund; it runs every day at 13:00 UTC.
        </p>
      );
    case "Applied":
      return (
        <p className="text-sm">
          {`Applied on the pricing day ${quarter.appliedDay}, at the unit price ${formatUnitPrice(quarter.price ?? 0)}. ${formatInstant(quarter.appliedAt ?? "")}.`}
        </p>
      );
    default:
      return null;
  }
}

/** FT7: the quarter, its days, its status and who released it. */
function Head({ quarter, actions }: { quarter: FundTaxQuarter; actions?: ReactNode }) {
  const { base } = useFundTaxPage();
  const { release } = quarter;
  return (
    <Section title={quarterName(quarter)} actions={actions}>
      <div className="flex flex-col gap-2">
        <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
          <span>{daysOf(quarter)}</span>
          <span className={quarter.status === "Held" ? waitsClass : undefined}>{quarterStatusWords[quarter.status] ?? quarter.status}</span>
          <Link to={`${base}/quarters`} className={recordLinkClass}>All quarters</Link>
        </p>
        <StatusSentence quarter={quarter} />
        {quarter.incompleteDays.length > 0 ? <IncompleteDays days={quarter.incompleteDays} /> : null}
        {release ? <p className="text-sm">{`Released by ${release.by.name}, ${formatInstant(release.at)}: ${release.reason}`}</p> : null}
        <Muted>{amountsIn(quarter.currency)}</Muted>
      </div>
    </Section>
  );
}

function Figures({ children }: { children: ReactNode }) {
  return (
    <Card>
      <CardContent>
        <dl className="flex flex-wrap gap-x-10 gap-y-4 tabular-nums">{children}</dl>
      </CardContent>
    </Card>
  );
}

/** FT8: the sums over the lines as they were worked out. Every figure is a field of the read. */
function WorkedOut({ quarter }: { quarter: FundTaxQuarter }) {
  return (
    <Section title="Worked out">
      <Figures>
        <DetailItem label="Lines">{quarter.lineCount}</DetailItem>
        <DetailItem label="Income attributed">{incomeText(quarter.attributedAmount)}</DetailItem>
        <DetailItem label="Tax before credits">{centsText(quarter.totals.tax)}</DetailItem>
        <DetailItem label="Foreign tax credits used">{centsText(quarter.totals.foreignTaxCreditsUsed)}</DetailItem>
        <DetailItem label="Imputation credits used">{centsText(quarter.totals.imputationCreditsUsed)}</DetailItem>
        <DetailItem label="Worked out">{formatInstant(quarter.workedOutAt)}</DetailItem>
      </Figures>
      <Muted>
        These three sums are over every line as it was worked out, also a line of a unit holder who then left. What the fund owes is the sum
        of the amounts of the lines, below.
      </Muted>
    </Section>
  );
}

/** FT8: what was done with the lines, for a quarter that is applied. A count shows the lines it counts. */
function Applied({ quarter }: { quarter: FundTaxQuarter }) {
  const { totals } = quarter;
  const counts: [string, number | null][] = [
    ["UnitsCancelled", totals.unitsCancelledLines],
    ["UnitsIssued", totals.unitsIssuedLines],
    ["NothingToAdjust", totals.nothingToAdjust],
    ["ZeroRated", totals.zeroRated],
    ["Exited", totals.exited],
  ];
  return (
    <Section title="Applied">
      <Figures>
        {counts.map(([outcome, count]) => (
          <DetailItem key={outcome} label={outcomeWords[outcome]}>
            <Link to={`?outcome=${outcome}`} className={recordLinkClass}>{count}</Link>
          </DetailItem>
        ))}
        <DetailItem label="Units cancelled">{formatUnits(totals.unitsCancelled ?? 0)}</DetailItem>
        <DetailItem label="Units issued">{formatUnits(totals.unitsIssued ?? 0)}</DetailItem>
        <DetailItem label="For Inland Revenue">{centsText(quarter.taxPayable ?? 0)}</DetailItem>
      </Figures>
    </Section>
  );
}

/** FT9: a line of the bank that settled some of the quarter, with its difference and the other quarters it settled. */
function PaymentRecord({ record, currency }: { record: FundTaxPaymentRecord; currency: string }) {
  const { mayWrite } = useFundTaxPage();
  return (
    <li className="flex flex-col gap-1 text-sm">
      <p className="flex flex-wrap gap-x-4 gap-y-1">
        <span>{`${formatMoney(record.amount, currency, 2)} recorded by ${record.recordedBy.name}, ${formatInstant(record.recordedAt)}.`}</span>
        {mayWrite ? <Link to={`/statement-lines/${record.statementLineId}`} className={recordLinkClass}>Bank receipt</Link> : null}
        <Link to={`/transactions/${record.transactionId}`} className={recordLinkClass}>Transaction</Link>
      </p>
      {record.difference === 0 ? null : (
        <p>
          {`The bank's line was ${formatMoney(record.lineAmount, currency, 2)}, a difference of ${formatMoney(sizeOf(record.difference), currency, 2)}: ${record.differenceReason}`}
        </p>
      )}
      {record.quarterCount > 1 ? <p>{`The same payment settled ${record.quarterCount} quarters.`}</p> : null}
    </li>
  );
}

/** FT9: the payments that settled some of the quarter, the oldest first. */
function PaymentRecords({ quarter }: { quarter: FundTaxQuarter }) {
  const { status, amount, records } = quarter.payment;
  if (records.length === 0) {
    return null;
  }
  return (
    <>
      {status === "Due" ? <p className="text-sm">{`${formatMoney(amount ?? 0, quarter.currency, 2)} was the tax of the quarter.`}</p> : null}
      <ul className="flex flex-col gap-2">
        {records.map((record) => <PaymentRecord key={record.id} record={record} currency={quarter.currency} />)}
      </ul>
    </>
  );
}

/** FT9: what the fund owes Inland Revenue for the quarter, or is owed. */
function PaymentState({ quarter }: { quarter: FundTaxQuarter }) {
  const { payment } = quarter;
  if (quarter.status !== "Applied") {
    return <Muted>What the fund owes is known when the quarter is applied.</Muted>;
  }
  const outstanding = formatMoney(payment.outstanding ?? 0, quarter.currency, 2);
  switch (payment.status) {
    case "None":
      return <p className="text-sm">Nothing to pay: the amounts of the lines add up to 0.</p>;
    case "Due":
      return payment.direction === "FromInlandRevenue" ? (
        <>
          <p className={cn("text-sm", waitsClass)}>
            {`Inland Revenue owes the fund ${outstanding}. When the refund has arrived on the fund's bank account, record the bank's line here.`}
          </p>
          <Muted>Until then the amount is an asset in the fund&apos;s net asset value.</Muted>
        </>
      ) : (
        <>
          <p className={cn("text-sm", waitsClass)}>
            {`The fund owes Inland Revenue ${outstanding}. Your firm pays it from the fund's bank account, outside the platform. When the bank's line has arrived, record it here.`}
          </p>
          <Muted>Until then the amount is a liability in the fund&apos;s net asset value, and that much of the fund&apos;s cash is reserved.</Muted>
        </>
      );
    case "Recorded":
      return (
        <p className="text-sm">
          {`${formatMoney(payment.amount ?? 0, quarter.currency, 2)}, ${directionWords[payment.direction ?? ""] ?? payment.direction}. Nothing is left to record since ${formatInstant(payment.recordedAt ?? "")}.`}
        </p>
      );
    default:
      return <p className="text-sm">{payment.status}</p>;
  }
}

function Payment({ quarter, actions }: { quarter: FundTaxQuarter; actions?: ReactNode }) {
  return (
    <Section title="Payment" actions={actions}>
      <div className="flex flex-col gap-2">
        <PaymentState quarter={quarter} />
        {quarter.status === "Applied" && quarter.payment.status !== "None" ? (
          // FT10: no tone and no mark on a day that has passed.
          <>
            <PaymentRecords quarter={quarter} />
            <p className="text-sm">
              {`One month after the quarter: ${quarter.paymentDueOn}. Two months after the quarter: ${quarter.adjustmentDueOn}.`}
            </p>
            <Muted>{twoDaysSentence}</Muted>
          </>
        ) : null}
      </div>
    </Section>
  );
}

/** FT14: one TenantAdmin has a held quarter applied as it was worked out, and says why. */
function Release({ quarter, onDone, onConflict }: { quarter: FundTaxQuarter; onDone: () => void; onConflict: () => void }) {
  const { fund } = useFundTaxPage();
  const [release] = useReleaseFundTaxQuarterMutation();
  const [isAsking, setIsAsking] = useState(false);
  return (
    <>
      <Button type="button" size="sm" onClick={() => setIsAsking(true)}>Release</Button>
      {isAsking ? (
        <FundDialog
          title="Release this quarter?"
          sentences={[
            "The quarter is applied as it was worked out, when the valuation run next deals a pricing day of the fund. Units are cancelled and issued on figures that leave something out.",
            "The platform states no amount for what is missing. A release cannot be taken back.",
          ]}
          fields={[{ name: "Reason", label: "Reason", kind: "text", missing: "Give a reason.", maxLength: 500 }]}
          action="Release"
          send={({ Reason }) =>
            release({ fundId: fund.id, quarterId: quarter.id, body: { reason: Reason, rowVersion: quarter.rowVersion } }).unwrap()}
          onDone={onDone}
          onConflict={onConflict}
          onClose={() => setIsAsking(false)}
        >
          <IncompleteDays days={quarter.incompleteDays} />
        </FundDialog>
      ) : null}
    </>
  );
}

function QuarterOfFund({ quarterId }: { quarterId: string }) {
  const { fund, base, mayWrite, readAgain } = useFundTaxPage();
  const { data, error, refetch } = useGetFundTaxQuarterQuery({ fundId: fund.id, quarterId });
  const [messages, setMessages] = useState<string[]>([]);

  if (isNotFound(error)) {
    return <QuarterNotFound />;
  }
  if (!data) {
    return <Muted>{error ? "The quarter could not be read." : "Loading…"}</Muted>;
  }

  function onConflict() {
    setMessages(["Another person changed this quarter. It is below as it is now."]);
    void refetch();
    readAgain();
  }

  // `allowed` is the same for every role, so a page asks who reads it too.
  const release = mayWrite && data.allowed.includes("Release") ? (
    <Release quarter={data} onDone={() => setMessages([])} onConflict={onConflict} />
  ) : null;
  const record = mayWrite && data.allowed.includes("RecordPayment") ? (
    <Link to={`${base}/quarters/${data.id}/record-payment`} className={cn(buttonVariants({ size: "sm" }))}>Record the payment</Link>
  ) : null;
  return (
    <div className="flex flex-col gap-6">
      <Messages messages={messages} />
      <Head quarter={data} actions={release} />
      <WorkedOut quarter={data} />
      {data.status === "Applied" ? <Applied quarter={data} /> : null}
      <Payment quarter={data} actions={record} />
      <QuarterReturnFigures quarter={data} />
      <FundTaxLines quarter={data} />
    </div>
  );
}

/** adviser-portal-fund-tax "The page of a quarter" (FT7 to FT15). */
export function FundTaxQuarterPage() {
  const { quarterId = "" } = useParams();
  const { settings } = useFundTaxPage();
  return settings ? <QuarterOfFund quarterId={quarterId} /> : <NoTaxSettings />;
}
