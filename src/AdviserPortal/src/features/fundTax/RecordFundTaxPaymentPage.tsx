import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router";
import { FormActions, Messages, Muted, recordLinkClass, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isConflict, isNotFound, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { type FundTaxQuarter, useGetFundTaxQuarterQuery, useRecordFundTaxPaymentMutation } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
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

function LinesTable({
  lines,
  amount,
  chosen,
  onChoose,
}: {
  lines: StatementLine[];
  /** What the quarter pays: only a line of this amount can be chosen (FT18). */
  amount: number;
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
                <TableCell className="whitespace-normal text-muted-foreground">
                  {line.amount === amount ? (
                    <input
                      type="radio" name="statement-line" className="size-4 accent-primary" value={line.id} checked={chosen === line.id}
                      aria-label={`The line of ${line.valueDate}, ${line.reference ?? "no reference"}`} onChange={() => onChoose(line.id)}
                    />
                  ) : "Another amount"}
                </TableCell>
                <TableCell>{line.valueDate}</TableCell>
                <TableCell numeric>{formatMoney(line.amount, line.currency, 2)}</TableCell>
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

/** The form for a quarter whose payment waits. `onConflict` reads the quarter again. */
function PaymentForm({ quarter, onConflict }: { quarter: FundTaxQuarter; onConflict: () => void }) {
  const { fund, base } = useFundTaxPage();
  const navigate = useNavigate();
  const [send, { isLoading }] = useRecordFundTaxPaymentMutation();
  const [chosen, setChosen] = useState("");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const page = `${base}/quarters/${quarter.id}`;
  const isRefund = quarter.payment.direction === "FromInlandRevenue";
  const owed = quarter.payment.amount ?? 0;
  const amount = formatMoney(owed, quarter.currency, 2);
  const { data, isError, refetch } = useGetUnmatchedFundLinesQuery(
    {
      fundBankAccountIds: fund.bankAccounts.filter((account) => account.currency === quarter.currency).map((account) => account.id),
      direction: isRefund ? "Credit" : "Debit",
    },
    { refetchOnMountOrArgChange: true },
  );
  const fit = (data?.lines ?? []).filter((line) => canPay(line, isRefund));
  const payable = fit.filter((line) => line.amount === owed);
  const lines = [...payable, ...fit.filter((line) => line.amount !== owed)];

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    try {
      await send({ fundId: fund.id, quarterId: quarter.id, body: { statementLineId: chosen, rowVersion: quarter.rowVersion } }).unwrap();
      void navigate(page);
    } catch (error: unknown) {
      if (isConflict(error)) {
        onConflict();
      } else if (isNotFound(error)) {
        setProblems({ fields: {}, general: ["The line was not found."] });
        setChosen("");
        void refetch();
      } else {
        setProblems(problemsOf(error, ["StatementLineId"]));
      }
    }
  }

  if (!data) {
    return <Muted>{isError ? "The lines of the bank could not be read." : "Loading…"}</Muted>;
  }
  return (
    <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
      {payable.length > 0 ? (
        <p className="text-sm">{`Choose the line of the fund's bank account that ${isRefund ? "brought the refund" : "paid it"}.`}</p>
      ) : (
        <p className="text-sm">
          {`No unmatched line of ${amount} is on a bank account of this fund. A line arrives with the statement of the bank. One payment for two quarters cannot be recorded. `}
          <Link to="/statement-lines" className={recordLinkClass}>Bank receipts</Link>
        </p>
      )}
      {lines.length > 0 ? (
        <FormPart messages={problems.fields.StatementLineId}>
          <LinesTable lines={lines} amount={owed} chosen={chosen} onChoose={setChosen} />
        </FormPart>
      ) : null}
      {data.isCut ? <Muted>Only the first 100 unmatched lines of each bank account are shown.</Muted> : null}
      {payable.length > 0 ? (
        <Muted>
          {`A transfer of ${amount} is posted on the fund's account, the line is matched to this quarter, and the amount leaves the fund's net asset value from the day it is booked. This is not undone here: a wrong record is corrected by an adjustment, which takes two people.`}
        </Muted>
      ) : null}
      <Messages messages={problems.general} />
      <FormActions>
        {payable.length > 0 ? <Button type="submit" disabled={isLoading || chosen === ""}>Record</Button> : null}
        <Link to={page} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
      </FormActions>
    </form>
  );
}

function PaymentOfQuarter({ quarterId }: { quarterId: string }) {
  const { fund, base, readAgain } = useFundTaxPage();
  const { data, error, refetch } = useGetFundTaxQuarterQuery({ fundId: fund.id, quarterId });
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
    setMessages(["Another person changed this quarter. It is below as it is now."]);
    void refetch();
    readAgain();
  }

  const { payment, currency } = data;
  return (
    <Section title="Record the payment">
      <Messages messages={messages} />
      <p className="text-sm">
        {`${quarterName(data)}: ${formatMoney(payment.amount ?? 0, currency, 2)}, ${directionWords[payment.direction ?? ""] ?? payment.direction}.`}
      </p>
      <PaymentForm quarter={data} onConflict={onConflict} />
    </Section>
  );
}

/** adviser-portal-fund-tax "Record the payment" (FT16 to FT19). Its route is the TenantAdmin's. */
export function RecordFundTaxPaymentPage() {
  const { quarterId = "" } = useParams();
  const { settings } = useFundTaxPage();
  return settings ? <PaymentOfQuarter quarterId={quarterId} /> : <NoTaxSettings />;
}
