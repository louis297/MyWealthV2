import type { ReactNode } from "react";
import type { Activity } from "@/features/accounts/accountsApi";
import { TradeDocumentLink } from "@/features/accounts/TradeDocumentLink";
import { formatUnitPrice, formatUnits } from "@/features/accounts/unitFormat";

/** customer-portal-fund-tax "The activity": a row that a fund made for a pricing error or for tax, and for no instruction. */
export const isFundEntry = (row: Activity) => Boolean(row.pricingErrorCompensation ?? row.fundTax);

/** C158 to C162: the label of such a row; null for any other. Units issued for a pricing error name no price: they cost nothing. */
export function fundEntryLabel(row: Activity): string | null {
  const units = row.unitDealing ? `${formatUnits(row.unitDealing.units)} ${row.security?.[0]?.symbol ?? ""}` : "";
  const price = row.unitDealing ? formatUnitPrice(row.unitDealing.unitPrice) : "";
  if (row.pricingErrorCompensation) {
    return row.type === "UnitIssue" ? `Units issued for a pricing error: ${units}` : "Compensation for a pricing error";
  }
  if (row.fundTax) {
    return `${row.type === "UnitIssue" ? "Units issued for a tax credit" : "Units cancelled for tax"}: ${units} at ${price}`;
  }
  return null;
}

/** The lines under the label. */
export function FundEntryLines({ row }: { row: Activity }) {
  const { pricingErrorCompensation: compensation, fundTax, unitDealing } = row;
  if (compensation) {
    return (
      <>
        <Line>
          {`${compensation.managedFundName}. ${
            row.type === "UnitIssue" ? "Issued at no cost to you." : "This money can be withdrawn once the fund has paid it."}`}
        </Line>
        <TradeDocumentLink name="Pricing error notice" document={compensation.documents.notice} />
      </>
    );
  }
  if (fundTax) {
    return (
      <>
        <Line>{`${fundTax.managedFundName}, quarter ${fundTax.from} to ${fundTax.to}`}</Line>
        {unitDealing ? <Line>{`Pricing day ${unitDealing.pricingDay}`}</Line> : null}
        {fundTax.outcome === "Exited" ? (
          <Line>The fund treated you as having left. All the units of this account were cancelled.</Line>
        ) : null}
      </>
    );
  }
  return null;
}

/** A line wraps, where a cell does not: the columns beside it stay in view in a narrow window. */
function Line({ children }: { children: ReactNode }) {
  return <p className="min-w-44 text-xs whitespace-normal text-muted-foreground">{children}</p>;
}
