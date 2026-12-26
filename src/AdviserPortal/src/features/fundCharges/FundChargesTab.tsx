import { Muted } from "@/components/portal";
import { FundChargePaymentsSection } from "@/features/fundCharges/FundChargePayments";
import { FundExpensesSection } from "@/features/fundCharges/FundExpensesSection";
import { ManagementFeeSection } from "@/features/fundCharges/ManagementFeeSection";

/** adviser-portal-fund-charges "The tab Charges" (FC1). */
export function FundChargesTab() {
  return (
    <div className="flex flex-col gap-6">
      <Muted>
        The charges of a fund are accrued for every day the fund is valued, two days after the day, and are inside the unit price of
        that day. No unit holder has an entry for them.
      </Muted>
      <ManagementFeeSection />
      <FundExpensesSection />
      <FundChargePaymentsSection />
    </div>
  );
}
