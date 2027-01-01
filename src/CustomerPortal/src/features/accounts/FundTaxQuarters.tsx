import type { ReactNode } from "react";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { FundTaxLine } from "@/features/accounts/accountsApi";
import { attributed, basisWords, inNzd, isTaxed, outcomeWords } from "@/features/accounts/fundTaxWords";
import { TradeDocumentLink } from "@/features/accounts/TradeDocumentLink";
import { formatUnitPrice, formatUnits } from "@/features/accounts/unitFormat";

/** What the outcome of a line did to the units of the account; null when it moved none. */
function unitsOf({ outcome, units, price, amount }: FundTaxLine): ReactNode {
  switch (outcome) {
    case "UnitsCancelled":
    case "UnitsIssued":
      return `${formatUnits(units ?? 0)} units at ${formatUnitPrice(price ?? 0)}`;
    case "Exited":
      return (units ?? 0) > 0 ? (
        <>
          {`Your ${formatUnits(units ?? 0)} units were cancelled. Their value, `}
          <span className="whitespace-nowrap">{`${inNzd(amount ?? 0)},`}</span>
          {" is paid to Inland Revenue as tax for you."}
        </>
      ) : (
        "This account held no units when the fund applied the tax."
      );
    default:
      return null;
  }
}

/** customer-portal-fund-tax C169, C170: the quarters of a tax year whose tax was applied, oldest first as the server sends them. */
export function FundTaxQuarters({ title, lines }: { title: string; lines: FundTaxLine[] }) {
  return (
    // With these widths, in a PartTable, the seven columns fit in a window of 1,280 px.
    <Table aria-label={title}>
      <TableHeader>
        <TableRow>
          <TableHead>Quarter</TableHead>
          <TableHead numeric>Income</TableHead>
          <TableHead>Rate</TableHead>
          <TableHead numeric>Tax</TableHead>
          <TableHead>Credits used</TableHead>
          <TableHead numeric>Net tax</TableHead>
          <TableHead>What was done</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {lines.map((line) => {
          const income = attributed(line.attributedAmount);
          const taxed = isTaxed(line);
          const done = unitsOf(line);
          return (
            <TableRow key={line.id}>
              <TableCell className="whitespace-normal">
                <span className="whitespace-nowrap">{`${line.from} to`}</span>{" "}
                <span className="whitespace-nowrap">{line.to}</span>
              </TableCell>
              <TableCell numeric>
                {income.text}
                {income.loss ? <Under>loss</Under> : null}
              </TableCell>
              <TableCell className="min-w-20">
                {`${line.ratePercent} %`}
                <Under>{basisWords[line.rateBasis] ?? line.rateBasis}</Under>
              </TableCell>
              <TableCell numeric>{taxed ? inNzd(line.tax) : null}</TableCell>
              <TableCell>{taxed ? <CreditsUsed line={line} /> : null}</TableCell>
              <TableCell numeric>
                {taxed ? inNzd(line.netTax) : null}
                {taxed && line.netTax < 0 ? <Under>credit</Under> : null}
              </TableCell>
              <TableCell className="min-w-34 whitespace-normal">
                {outcomeWords[line.outcome] ?? line.outcome}
                {done ? <Under>{done}</Under> : null}
                {line.outcome === "Exited" ? <TradeDocumentLink name="Fund exit notice" document={line.documents.exitNotice} /> : null}
              </TableCell>
            </TableRow>
          );
        })}
      </TableBody>
    </Table>
  );
}

function CreditsUsed({ line: { foreignTaxCreditsUsed, imputationCreditsUsed } }: { line: FundTaxLine }) {
  if (foreignTaxCreditsUsed === 0 && imputationCreditsUsed === 0) {
    return "None";
  }
  return (
    <>
      {foreignTaxCreditsUsed === 0 ? null : <p>{`Foreign tax: ${inNzd(foreignTaxCreditsUsed)}`}</p>}
      {imputationCreditsUsed === 0 ? null : <p>{`Imputation: ${inNzd(imputationCreditsUsed)}`}</p>}
    </>
  );
}

function Under({ children }: { children: ReactNode }) {
  return <p className="text-xs whitespace-normal text-muted-foreground">{children}</p>;
}
