import { type ReactNode, useState } from "react";
import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { TableCell, TableRow } from "@/components/ui/table";
import { ExitNotice } from "@/features/fundTax/ExitNotice";
import type { FundTaxLine } from "@/features/fundTax/fundTaxApi";
import { basisWords, centsText, incomeText, notAppliedYet, outcomeWords, unitsDone } from "@/features/fundTax/fundTaxText";
import { formatUnitPrice } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";
import { isComplianceOfficer } from "@/features/session/roles";
import { formatInstant } from "@/shared/time/instant";

/** A row of the working, with a note under its value. */
function Row({ label, note, children }: { label: string; note?: ReactNode; children: ReactNode }) {
  return (
    <div className="grid gap-x-4 sm:grid-cols-[16rem_1fr]">
      <dt className="text-muted-foreground">{label}</dt>
      <dd>
        {children}
        {note ? <span className="block text-xs text-muted-foreground">{note}</span> : null}
      </dd>
    </div>
  );
}

const rateBasis = (line: FundTaxLine) => basisWords[line.rateBasis] ?? line.rateBasis;
const outcomeOf = (outcome: string) => outcomeWords[outcome] ?? outcome;

/** Why a line was not taxed by the fund, or took every unit the account held. */
function outcomeSentence({ outcome, units, amount }: FundTaxLine): string | null {
  if (outcome === "ZeroRated") {
    return "At 0 % the fund works out no tax. The income and the credits of this line are not taxed by the fund.";
  }
  if (outcome !== "Exited") {
    return null;
  }
  return units !== null && units > 0
    ? `When the tax was applied the holding was worth no more than the tax before credits. All ${formatUnits(units)} units were cancelled, and their value, ${centsText(amount ?? 0)}, is what the fund owes Inland Revenue for this line. No credit was used.`
    : "The account held no unit when the tax was applied. Nothing was cancelled, and the fund worked out no tax for the quarter. The income and the credits of this line are not taxed by the fund.";
}

/** The rows from the outcome on, which a line has once its quarter is applied. */
function AppliedRows({ line, outcome }: { line: FundTaxLine; outcome: string }) {
  const units = unitsDone(line);
  return (
    <>
      <Row label="Outcome">{outcomeOf(outcome)}</Row>
      <Row label="Rate applied">{`${line.appliedRatePercent} %`}</Row>
      <Row label="Unit price" note={line.heldBefore === null ? null : `Units held before: ${formatUnits(line.heldBefore)}`}>
        {line.price === null ? "—" : formatUnitPrice(line.price)}
      </Row>
      {units ? <Row label="Units">{units}</Row> : null}
      <Row label="For Inland Revenue">{centsText(line.amount ?? 0)}</Row>
      <Row
        label="Applied"
        note={line.transactionId ? <Link to={`/transactions/${line.transactionId}`} className={recordLinkClass}>Transaction</Link> : null}
      >
        {formatInstant(line.appliedAt ?? "")}
      </Row>
    </>
  );
}

/**
 * adviser-portal-fund-tax "The working of a tax line" (FT12), on the page of a quarter and on the tax lines of an Account. Every figure
 * is a field of the item of the list, so it sends no call. `children` are the links of the page it stands on.
 */
export function FundTaxLineWorking({ line, children }: { line: FundTaxLine; children?: ReactNode }) {
  const officer = isComplianceOfficer(useAppSelector((state) => state.session.currentUser?.role));
  const sentence = outcomeSentence(line);
  return (
    // It stays in the part of a wide table that is in view: the button that opens it is at the far end of the row.
    <div
      data-slot="tax-line-working"
      className="sticky left-3 flex max-w-[min(48rem,calc(100cqw-1.5rem))] flex-col gap-3 text-sm whitespace-normal"
    >
      <dl className="flex flex-col gap-2 tabular-nums">
        <Row label="Income attributed in the quarter" note={line.attributedAmount < 0 ? "A loss" : null}>{incomeText(line.attributedAmount)}</Row>
        <Row label="Rate">{`${line.ratePercent} % (${rateBasis(line)})`}</Row>
        <Row label="Tax before credits">{centsText(line.tax)}</Row>
        <Row label="Foreign tax credits">
          {`Attributed ${centsText(line.foreignTaxCredits)}, brought forward ${centsText(line.foreignTaxCreditsBroughtForward)}, used ${centsText(line.foreignTaxCreditsUsed)}, carried forward ${centsText(line.foreignTaxCreditsCarriedForward)}, lost ${centsText(line.foreignTaxCreditsForfeited)}`}
        </Row>
        <Row label="Imputation credits">{`Attributed ${centsText(line.imputationCredits)}, used ${centsText(line.imputationCreditsUsed)}`}</Row>
        <Row label="Net tax" note={line.netTax > 0 ? "To take from the unit holder" : line.netTax < 0 ? "To give to the unit holder" : null}>
          {centsText(line.netTax)}
        </Row>
        {line.outcome === null ? null : <AppliedRows line={line} outcome={line.outcome} />}
      </dl>
      {line.outcome === null ? (
        <p>Not applied yet. The units and the outcome are decided when the quarter is applied, on what the account then holds.</p>
      ) : null}
      {sentence ? <p>{sentence}</p> : null}
      <Muted>
        Foreign tax credits are used up to the tax. What is left is carried to the later quarters of the tax year and is lost at its end.
        Imputation credits are used in full.
      </Muted>
      <p className="flex flex-wrap gap-x-4 gap-y-1">
        {line.rateBasis === "Notified" && !officer ? (
          <Link to={`/customers/${line.customerId}/tax`} className={recordLinkClass}>Notices of the customer</Link>
        ) : null}
        {children}
      </p>
    </div>
  );
}

/**
 * A tax line in a table, with its working under it when that is open. `lead` are its first two cells, which say whose line it is or of
 * which quarter, and `withAmount` adds what it is for Inland Revenue. The table stands in a `@container`, which the working measures.
 */
export function TaxLineRows({
  line,
  lead,
  withAmount = false,
  startsOpen = false,
  children,
}: {
  line: FundTaxLine;
  lead: ReactNode;
  withAmount?: boolean;
  startsOpen?: boolean;
  children?: ReactNode;
}) {
  const [isOpen, setIsOpen] = useState(startsOpen);
  const units = unitsDone(line);
  const under = "block text-xs text-muted-foreground";
  return (
    <>
      <TableRow>
        {lead}
        <TableCell numeric>{incomeText(line.attributedAmount)}</TableCell>
        <TableCell className="min-w-36 whitespace-normal">
          {`${line.ratePercent} %`}
          <span className={under}>{rateBasis(line)}</span>
        </TableCell>
        <TableCell numeric>{centsText(line.tax)}</TableCell>
        <TableCell numeric>{centsText(line.netTax)}</TableCell>
        <TableCell className="min-w-36 whitespace-normal">
          {line.outcome === null ? notAppliedYet : outcomeOf(line.outcome)}
          {units ? <span className={under}>{units}</span> : null}
          <ExitNotice document={line.documents.exitNotice} />
        </TableCell>
        {withAmount ? <TableCell numeric>{line.amount === null ? null : centsText(line.amount)}</TableCell> : null}
        <TableCell>
          <Button type="button" size="sm" variant="outline" aria-expanded={isOpen} onClick={() => setIsOpen(!isOpen)}>Working</Button>
        </TableCell>
      </TableRow>
      {isOpen ? (
        <TableRow>
          <TableCell colSpan={withAmount ? 9 : 8}>
            <FundTaxLineWorking line={line}>{children}</FundTaxLineWorking>
          </TableCell>
        </TableRow>
      ) : null}
    </>
  );
}
