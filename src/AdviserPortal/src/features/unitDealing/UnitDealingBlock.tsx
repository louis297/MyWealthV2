import { Link } from "react-router";
import { DetailGrid, DetailItem, recordLinkClass, Section } from "@/components/portal";
import { formatUnitPrice } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";
import type { TransactionUnitDealing } from "@/features/transactions/transactionsApi";
import { FundName } from "@/features/unitDealing/FundName";
import { UnitConfirmation } from "@/features/unitDealing/UnitConfirmation";

/**
 * adviser-portal-fund-dealing UD24: the deal behind a Transaction that issued or cancelled units. A deal with no instruction has no
 * Unit Confirmation; one of a pricing error, and one of the tax of a fund, says when it was booked (adviser-portal-fund-pricing-errors
 * PE29; adviser-portal-fund-tax FT33).
 */
export function UnitDealingBlock({
  deal,
  currency,
  isCompensation,
  isTax,
}: {
  deal: TransactionUnitDealing;
  currency: string | undefined;
  isCompensation: boolean;
  isTax: boolean;
}) {
  return (
    <Section title="Unit dealing">
      <DetailGrid>
        <DetailItem label="Fund"><FundName item={deal} /></DetailItem>
        <DetailItem label="Pricing day">{deal.pricingDay}</DetailItem>
        <DetailItem label="Price per unit">{[formatUnitPrice(deal.unitPrice), currency].filter(Boolean).join(" ")}</DetailItem>
        <DetailItem label="Units">{formatUnits(deal.units)}</DetailItem>
      </DetailGrid>
      {deal.dealingInstructionId ? (
        <>
          <Link to={`/dealing-instructions/${deal.dealingInstructionId}`} className={`${recordLinkClass} self-start text-sm`}>Instruction</Link>
          <UnitConfirmation document={deal.documents.confirmation} />
          <p className="text-muted-foreground text-sm">Booked when the instruction was dealt, not on its pricing day.</p>
        </>
      ) : isCompensation ? (
        <p className="text-muted-foreground text-sm">
          Booked when the pricing error was applied. The pricing day is the day it was applied on, and the price is the published price
          of that day.
        </p>
      ) : isTax ? (
        <p className="text-muted-foreground text-sm">Booked when the tax was applied, not on its pricing day.</p>
      ) : null}
      <p className="text-muted-foreground text-sm">An issue or a cancellation of units is corrected by its fund.</p>
    </Section>
  );
}
