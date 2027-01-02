import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router";
import { FormActions, Messages, Muted, recordLinkClass, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field } from "@/components/ui/field";
import { Input } from "@/components/ui/input";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isConflict, isNotFound, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { useGetFundTaxQuarterQuery, useGetFundTaxQuartersQuery, useRecordFundTaxPaymentMutation } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { amountOf, differenceOf, isSameAmount, netOf, paysAPart } from "@/features/fundTax/fundTaxPaymentSums";
import { directionWords, quarterName } from "@/features/fundTax/fundTaxText";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";
import { QuarterNotFound } from "@/features/fundTax/QuarterNotFound";
import { FormPart } from "@/features/managedFunds/formParts";
import { type StatementLine, useGetUnmatchedFundLinesQuery } from "@/features/statementLines/statementLinesApi";
import { formatMoney } from "@/shared/format/money";
import { cn } from "cn";

/** Whether a line is of the kind that can pay a quarter, or refund it (fund-tax R29). The server decides. */
const canPay = (line: StatementLine, isRefund: boolean) =>
  isRefund ? line.kind === "Transfer" && !line.relatedLineId : line.unmatchedReason === "UnknownPayment";

/** A quarter whose payment waits, as the form settles it. */
type DueQuarter = { id: string; taxYear: number; quarter: number; outstanding: number; isRefund: boolean; rowVersion: string };

const bodyOf = ({ id, rowVersion }: DueQuarter, amount: number) => ({ quarterId: id, amount, rowVersion });
const noneLeft = (amount: number | null) => amount ?? 0;

/** FT18: the quarters whose payment waits, the one of the page first. Another one is ticked when the same payment was for it too. */
function QuartersTable({
  quarters,
  currency,
  ticked,
  onTick,
  amounts,
  onType,
  messages,
}: {
  quarters: DueQuarter[];
  currency: string;
  ticked: string[];
  onTick: (id: string) => void;
  /** The amount to settle of each ticked quarter, as text. */
  amounts: Record<string, string>;
  onType: (id: string, text: string) => void;
  messages: Record<string, string[]>;
}) {
  const [own] = quarters;
  const isAlone = quarters.length === 1;
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Quarters to settle">
          <TableHeader>
            <TableRow>
              {isAlone ? null : <TableHead><span className="sr-only">Choose</span></TableHead>}
              <TableHead>Quarter</TableHead>
              <TableHead numeric>Outstanding</TableHead>
              <TableHead>Settle</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {quarters.map((quarter) => {
              const name = quarterName(quarter);
              const isTicked = ticked.includes(quarter.id);
              return (
                <TableRow key={quarter.id}>
                  {isAlone ? null : (
                    <TableCell>
                      <input
                        type="checkbox" className="size-4 accent-primary" aria-label={name} checked={isTicked} disabled={quarter === own}
                        onChange={() => onTick(quarter.id)}
                      />
                    </TableCell>
                  )}
                  <TableCell className="whitespace-normal">{name}</TableCell>
                  <TableCell numeric className="whitespace-normal">
                    <span className="whitespace-nowrap">{formatMoney(quarter.outstanding, currency, 2)}</span>
                    <span className="block text-xs text-muted-foreground">
                      {directionWords[quarter.isRefund ? "FromInlandRevenue" : "ToInlandRevenue"]}
                    </span>
                  </TableCell>
                  <TableCell>
                    {isTicked ? (
                      <FormPart messages={messages[quarter.id]}>
                        <Field width="short" className="min-w-24">
                          <Input
                            inputMode="decimal" aria-label={`Settle of ${name}`} value={amounts[quarter.id]}
                            onChange={(event) => onType(quarter.id, event.target.value)}
                          />
                        </Field>
                      </FormPart>
                    ) : null}
                  </TableCell>
                </TableRow>
              );
            })}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

function LinesTable({
  lines,
  net,
  chosen,
  onChoose,
}: {
  lines: StatementLine[];
  /** What the chosen quarters net to: a line of this amount says so (FT18). */
  net: number;
  chosen: string;
  onChoose: (id: string) => void;
}) {
  const { fund } = useFundTaxPage();
  const accountNumber = (id: string | null) => fund.bankAccounts.find((account) => account.id === id)?.accountNumber;
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Lines of the bank">
          <TableHeader>
            <TableRow>
              <TableHead><span className="sr-only">Choose</span></TableHead>
              <TableHead>Value date</TableHead>
              <TableHead numeric>Amount</TableHead>
              <TableHead>Reference</TableHead>
              <TableHead>Other party</TableHead>
              <TableHead>Bank account</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line) => (
              <TableRow key={line.id}>
                <TableCell>
                  <input
                    type="radio" name="statement-line" className="size-4 accent-primary" value={line.id} checked={chosen === line.id}
                    aria-label={`The line of ${line.valueDate}, ${line.reference ?? "no reference"}`} onChange={() => onChoose(line.id)}
                  />
                </TableCell>
                <TableCell>{line.valueDate}</TableCell>
                <TableCell numeric>
                  {formatMoney(line.amount, line.currency, 2)}
                  {isSameAmount(line.amount, net) ? <span className="block text-xs text-muted-foreground">The same amount</span> : null}
                </TableCell>
                <TableCell>{line.reference ?? "—"}</TableCell>
                <TableCell>{line.payerName ?? "—"}</TableCell>
                <TableCell>{accountNumber(line.fundBankAccountId)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** The form for a quarter whose payment waits, with the others that wait. `onConflict` reads the quarters again. */
function PaymentForm({ quarters, currency, onConflict }: { quarters: DueQuarter[]; currency: string; onConflict: () => void }) {
  const { fund, base } = useFundTaxPage();
  const navigate = useNavigate();
  const [send, { isLoading }] = useRecordFundTaxPaymentMutation();
  const [own] = quarters;
  const [others, setOthers] = useState<string[]>([]);
  const [typed, setTyped] = useState<Record<string, string>>({});
  const [chosen, setChosen] = useState("");
  const [reason, setReason] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const page = `${base}/quarters/${own.id}`;
  const money = (amount: number) => formatMoney(amount, currency, 2);

  // What the chosen quarters net to before a line is chosen says which lines can be the payment, and which one comes first.
  const ticked = quarters.filter((quarter) => quarter === own || others.includes(quarter.id));
  const askedOf = (quarter: DueQuarter) => typed[quarter.id] ?? String(quarter.outstanding);
  const settledOf = (textOf: (quarter: DueQuarter) => string) =>
    ticked.map((quarter) => ({ amount: noneLeft(amountOf(textOf(quarter))), isRefund: quarter.isRefund }));
  const asked = netOf(settledOf(askedOf));
  const isRefund = ticked.length === 1 ? own.isRefund : asked.isRefund;
  const { data, isError, refetch } = useGetUnmatchedFundLinesQuery(
    {
      fundBankAccountIds: fund.bankAccounts.filter((account) => account.currency === currency).map((account) => account.id),
      direction: isRefund ? "Credit" : "Debit",
    },
    { refetchOnMountOrArgChange: true },
  );
  const fit = (data?.lines ?? []).filter((line) => canPay(line, isRefund));
  const lines = [...fit.filter((line) => isSameAmount(line.amount, asked.amount)), ...fit.filter((line) => !isSameAmount(line.amount, asked.amount))];
  const line = lines.find(({ id }) => id === chosen);

  // FT18: a line of less than the one quarter pays a part of it, until a person types another amount.
  const textOf = (quarter: DueQuarter) =>
    typed[quarter.id] === undefined && ticked.length === 1 && line && paysAPart(line.amount, quarter.outstanding)
      ? String(line.amount)
      : askedOf(quarter);
  const net = netOf(settledOf(textOf)).amount;
  const isDifferent = line !== undefined && !isSameAmount(line.amount, net);

  const type = (id: string, text: string) => setTyped((current) => ({ ...current, [id]: text }));
  const tick = (id: string) => setOthers((current) => (current.includes(id) ? current.filter((item) => item !== id) : [...current, id]));

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const settled = ticked.map((quarter) => ({ quarter, amount: amountOf(textOf(quarter)) }));
    const wrong = settled.filter(({ amount }) => amount === null).map(({ quarter }) => [quarter.id, ["Enter an amount above 0."]]);
    const missing = isDifferent && reason.trim() === "" && wrong.length === 0 ? [["DifferenceReason", ["Give a reason."]]] : [];
    setProblems({ fields: Object.fromEntries([...wrong, ...missing]) as Problems["fields"], general: [] });
    if (wrong.length > 0 || missing.length > 0) {
      return;
    }
    try {
      await send({
        fundId: fund.id,
        body: {
          statementLineId: chosen,
          quarters: settled.map(({ quarter, amount }) => bodyOf(quarter, noneLeft(amount))),
          ...(isDifferent ? { differenceReason: reason.trim() } : {}),
        },
      }).unwrap();
      void navigate(page);
    } catch (error: unknown) {
      if (isConflict(error)) {
        onConflict();
      } else if (isNotFound(error)) {
        setProblems({ fields: {}, general: ["The line was not found."] });
        setChosen("");
        void refetch();
      } else {
        setProblems(problemsOf(error, ["StatementLineId", "Quarters", "DifferenceReason"]));
      }
    }
  }

  const words = isRefund ? "refund" : "payment";
  return (
    <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
      <FormPart messages={problems.fields.Quarters}>
        <QuartersTable
          quarters={quarters} currency={currency} ticked={ticked.map(({ id }) => id)} onTick={tick} onType={type} messages={problems.fields}
          amounts={Object.fromEntries(ticked.map((quarter) => [quarter.id, textOf(quarter)]))}
        />
      </FormPart>
      {quarters.length > 1 ? (
        <Muted>Tick another quarter when the same payment was for it too, or when Inland Revenue took a refund off a tax.</Muted>
      ) : null}
      {!data ? (
        <Muted>{isError ? "The lines of the bank could not be read." : "Loading…"}</Muted>
      ) : lines.length > 0 ? (
        <>
          <p className="text-sm">{`Choose the line of the fund's bank account that ${isRefund ? "brought the refund" : "paid it"}.`}</p>
          <FormPart messages={problems.fields.StatementLineId}>
            <LinesTable lines={lines} net={asked.amount} chosen={chosen} onChoose={setChosen} />
          </FormPart>
        </>
      ) : (
        <p className="text-sm">
          {`No unmatched line that can be this ${words} is on a bank account of this fund. A line arrives with the statement of the bank. `}
          <Link to="/statement-lines" className={recordLinkClass}>Bank receipts</Link>
        </p>
      )}
      {data?.isCut ? <Muted>Only the first 100 unmatched lines of each bank account are shown.</Muted> : null}
      {line && isDifferent ? (
        <>
          <p className="text-sm">
            {`The line is ${money(line.amount)} and these amounts net to ${money(net)}, a difference of ${money(differenceOf(line.amount, net))}. It changes the fund's net asset value on the day it is booked.`}
          </p>
          <FormPart
            messages={problems.fields.DifferenceReason}
            hints={[`For example interest, a penalty, or the rounding of a return. A payment settles at most ${money(1)} more than its line.`]}
          >
            <TextField
              id="difference-reason" label="Reason for the difference" width="full" maxLength={200} value={reason}
              onChange={(event) => setReason(event.target.value)}
            />
          </FormPart>
        </>
      ) : null}
      {line ? (
        <Muted>
          {`A transfer of ${money(line.amount)} is posted on the fund's account and the line is matched to the quarters it settles. What is settled is no longer owed in the fund's net asset value from the day it is booked. This is not undone here: a wrong record is corrected by an adjustment, which takes two people.`}
        </Muted>
      ) : null}
      <Messages messages={problems.general} />
      <FormActions>
        {lines.length > 0 ? <Button type="submit" disabled={isLoading || !line}>Record</Button> : null}
        <Link to={page} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
      </FormActions>
    </form>
  );
}

function PaymentOfQuarter({ quarterId }: { quarterId: string }) {
  const { fund, base, readAgain } = useFundTaxPage();
  const { data, error, refetch } = useGetFundTaxQuarterQuery({ fundId: fund.id, quarterId });
  const open = useGetFundTaxQuartersQuery({ fundId: fund.id, open: true, pageSize: 100 }, { skip: !data?.allowed.includes("RecordPayment") });
  const [messages, setMessages] = useState<string[]>([]);

  if (isNotFound(error)) {
    return <QuarterNotFound />;
  }
  if (!data) {
    return <Muted>{error ? "The quarter could not be read." : "Loading…"}</Muted>;
  }
  if (!data.allowed.includes("RecordPayment")) {
    return <Navigate to={`${base}/quarters/${data.id}`} replace />;
  }

  function onConflict() {
    setMessages(["Another person changed a quarter. They are below as they are now."]);
    void refetch();
    void open.refetch();
    readAgain();
  }

  const { payment, currency } = data;
  const own: DueQuarter = {
    id: data.id, taxYear: data.taxYear, quarter: data.quarter, outstanding: noneLeft(payment.outstanding),
    isRefund: payment.direction === "FromInlandRevenue", rowVersion: data.rowVersion,
  };
  const others = (open.data?.items ?? [])
    .filter(({ id, paymentStatus }) => id !== data.id && paymentStatus === "Due")
    .map(({ id, taxYear, quarter, outstanding, taxPayable, rowVersion }) => ({
      id, taxYear, quarter, outstanding: noneLeft(outstanding), isRefund: (taxPayable ?? 0) < 0, rowVersion,
    }));
  return (
    <Section title="Record the payment">
      <Messages messages={messages} />
      <p className="text-sm">
        {`${quarterName(data)}: ${formatMoney(own.outstanding, currency, 2)} to record, ${directionWords[payment.direction ?? ""] ?? payment.direction}.`}
      </p>
      {open.isError ? <Muted>The other quarters that wait could not be read.</Muted> : null}
      <PaymentForm quarters={[own, ...others]} currency={currency} onConflict={onConflict} />
    </Section>
  );
}

/** adviser-portal-fund-tax "Record the payment" (FT16 to FT19). Its route is the TenantAdmin's. */
export function RecordFundTaxPaymentPage() {
  const { quarterId = "" } = useParams();
  const { settings } = useFundTaxPage();
  return settings ? <PaymentOfQuarter quarterId={quarterId} /> : <NoTaxSettings />;
}
