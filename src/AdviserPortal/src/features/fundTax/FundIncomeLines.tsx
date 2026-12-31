import type { ReactNode } from "react";
import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { FundIncome, FundIncomeLine } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { centsText, incomeText, lineReasonWords, lineTables, treatmentWords } from "@/features/fundTax/fundTaxText";
import { ExchangeRate } from "@/features/managedFunds/ExchangeRate";
import { useMoney, waitsClass } from "@/features/managedFunds/fundText";
import { canAccessCorporateActions } from "@/features/session/roles";
import { formatAmount } from "@/shared/format/money";
import { formatInstant } from "@/shared/time/instant";

/** A charge of the fund, whose amount has 8 decimals in its own currency too. */
const isCharge = (line: FundIncomeLine) => line.kind === "ManagementFee" || line.kind === "Expense";

const record = (to: string, words: ReactNode) => <Link to={to} className={recordLinkClass}>{words}</Link>;

/** What a line is, beginning with the word of its kind. A kind with no words here is shown as the server sent it (FI29). */
function whatOf(line: FundIncomeLine, fundBase: string): ReactNode {
  const instrument = `${line.symbol} ${line.name}`;
  switch (line.kind) {
    case "Holding":
      return `Holding: ${instrument}`;
    case "Dividend":
      return `Dividend: ${instrument}, ex day ${line.exDay}`;
    case "Interest":
      return "Interest the bank paid";
    case "Disposal":
      return `Sale of ${instrument}`;
    case "ManagementFee":
      return "Management fee of the day";
    case "Expense":
      return record(`${fundBase}/charges/expenses/${line.fundExpenseId}`, `Expense: ${line.fundExpenseName}`);
    default:
      return line.kind;
  }
}

/** The detail of a line, one sentence for each field the read gave. A field it left out has no sentence (FI28). */
function detailsOf(line: FundIncomeLine, day: string, fundBase: string, amount: (value: number, currency: string) => string, mayOpenActions: boolean) {
  const isHolding = line.kind === "Holding";
  return [
    isHolding && line.quantity !== undefined ? (
      <>
        {`Held at the start of the day: ${formatAmount(line.quantity)}, in `}
        {record(`/accounts/${line.accountId}/valuation?date=${line.valuationDate}`, line.accountName)}
      </>
    ) : null,
    !isHolding && line.accountId ? <>{"In "}{record(`/accounts/${line.accountId}`, line.accountName)}</> : null,
    line.openingValue !== undefined ? `Value at the end of ${line.valuationDate}: ${centsText(line.openingValue)} NZD.` : null,
    line.grossAmount !== undefined ? `Gross ${amount(line.grossAmount, line.currency)} ${line.currency}.` : null,
    line.imputationCredit !== undefined && line.foreignTax !== undefined
      ? `Imputation credit ${centsText(line.imputationCredit)} NZD, foreign tax ${centsText(line.foreignTax)} NZD.`
      : null,
    line.bookedAt !== undefined ? `Booked ${formatInstant(line.bookedAt)}.` : null,
    line.fairDividendRate !== undefined ? `Fair dividend rate ${line.fairDividendRate}.` : null,
    line.treatment !== undefined ? `Classified as ${treatmentWords[line.treatment] ?? line.treatment}.` : null,
    line.corporateActionId !== undefined && mayOpenActions ? record(`/corporate-actions/${line.corporateActionId}`, "Corporate action") : null,
    line.transactionId !== undefined ? record(`/transactions/${line.transactionId}`, "Transaction") : null,
    line.kind === "ManagementFee" ? record(`${fundBase}/charges/accruals?kind=ManagementFee&from=${day}&to=${day}`, "Its accrual") : null,
  ].filter((detail) => detail !== null);
}

/** The lines of one status. A line that is not worked out has no amount in NZD, and why stands in the tone of something that waits. */
function LinesTable({ title, status, lines, day }: { title: string; status: string; lines: FundIncomeLine[]; day: string }) {
  const { fund } = useFundTaxPage();
  const { amount } = useMoney();
  const mayOpenActions = canAccessCorporateActions(useAppSelector((state) => state.session.currentUser?.role));
  const fundBase = `/managed-funds/${fund.id}`;
  const isGap = status === "NotWorkedOut";
  const saysWhy = status !== "Income" && status !== "Deduction";
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label={title}>
          <TableHeader>
            <TableRow>
              <TableHead>What</TableHead>
              <TableHead>Currency</TableHead>
              <TableHead numeric>Amount read</TableHead>
              <TableHead numeric>Exchange rate</TableHead>
              {isGap ? null : <TableHead numeric>Amount in NZD</TableHead>}
              {saysWhy ? <TableHead>Why</TableHead> : null}
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line, index) => (
              <TableRow key={index}>
                <TableCell className="min-w-56 whitespace-normal">
                  {whatOf(line, fundBase)}
                  {detailsOf(line, day, fundBase, amount, mayOpenActions).map((detail, at) => (
                    <span key={at} className="block text-xs text-muted-foreground">{detail}</span>
                  ))}
                </TableCell>
                <TableCell>{line.currency}</TableCell>
                <TableCell numeric>
                  {line.sourceAmount === null ? "—" : isCharge(line) ? incomeText(line.sourceAmount) : amount(line.sourceAmount, line.currency)}
                </TableCell>
                <TableCell numeric><ExchangeRate fx={line.fx} /></TableCell>
                {isGap ? null : <TableCell numeric>{line.amount === null ? "—" : incomeText(line.amount)}</TableCell>}
                {saysWhy ? (
                  <TableCell className={isGap ? `min-w-48 whitespace-normal ${waitsClass}` : "min-w-48 whitespace-normal"}>
                    {line.reason === null ? null : (lineReasonWords[line.reason] ?? line.reason)}
                  </TableCell>
                ) : null}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** What stands in the place of the two tables that are always shown, when they have no line. */
const noLines: Record<string, string> = {
  Income: "Nothing was income on this day.",
  Deduction: "No fund charge accrued on this day.",
};

/**
 * adviser-portal-fund-income "The lines" (FI23 to FI29): the lines of a day in a table for each status, so that a total of the head is
 * the sum of one table (point 9), each in the order of the read. A status with no words here has a table under its own name.
 */
export function FundIncomeLines({ income }: { income: FundIncome }) {
  const statuses = [...new Set([...Object.keys(lineTables), ...income.lines.map((line) => line.status)])];
  return (
    <>
      {statuses.map((status) => {
        const lines = income.lines.filter((line) => line.status === status);
        const title = lineTables[status] ?? status;
        if (lines.length === 0) {
          return noLines[status] ? <Section key={status} title={title}><Muted>{noLines[status]}</Muted></Section> : null;
        }
        return (
          <Section key={status} title={title}>
            {status === "Income" && lines.some((line) => line.kind === "Holding") ? (
              <Muted>
                A holding under the fair dividend rate periodic method gives an amount for each day it is held at the start of: the rate,
                times its value in NZD at the end of the day before, divided by the days in the tax year.
              </Muted>
            ) : null}
            <LinesTable title={title} status={status} lines={lines} day={income.date} />
          </Section>
        );
      })}
      <Muted>
        A change in the value of a holding, a buy, a conversion between the fund's accounts and interest that the bank has not paid have
        no line. Tax that was withheld before money reached the fund is not seen by the platform.
      </Muted>
    </>
  );
}
