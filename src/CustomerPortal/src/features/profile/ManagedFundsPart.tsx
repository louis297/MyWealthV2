import { DetailGrid, DetailItem } from "@/components/portal";
import { useGetDealingFundsQuery } from "@/features/accounts/accountsApi";
import type { MyTaxProfile } from "@/features/profile/profileApi";

/** Why a fund uses the rate it uses, by the basis of fund-tax R6. */
const reasons: Record<string, string> = {
  Notified: "A managed fund of your adviser's firm uses this rate for the tax on your share of its income. It is the rate you told the firm.",
  NotNotified: "No rate is on file for you, so a managed fund of your adviser's firm uses this rate.",
  NoIrdNumber: "Your adviser's firm does not hold your IRD number, so a managed fund of the firm uses this rate.",
  NonResident: "Your tax residency on file is Overseas, so a managed fund of your adviser's firm uses this rate.",
};

/** How the Customer tells the firm a rate. No rate is recorded for an overseas Customer (fund-tax R5). */
function howToTell({ fundTaxRate, investorRates }: MyTaxProfile) {
  const rates = `The rates that can be recorded for you: ${investorRates.map((rate) => `${rate} %`).join(", ")}. A rate is used from the first day of the quarter in which you tell it.`;
  switch (fundTaxRate.basis) {
    case "Notified":
      return `To tell the firm a new rate, contact your adviser. ${rates}`;
    case "NotNotified":
      return `To tell the firm your rate, contact your adviser. ${rates}`;
    case "NoIrdNumber":
      return "A rate can be recorded once the firm holds your IRD number. Contact your adviser.";
    default:
      return null;
  }
}

/** customer-portal-fund-tax C154, C155: the rate a managed fund uses for the Customer, and why. It is shown when it can matter: a rate
 * is on file, or the firm has a fund that a Customer can hold units of. A failed read of the funds shows nothing. */
export function ManagedFundsPart({ profile }: { profile: MyTaxProfile }) {
  const { investorRate, fundTaxRate } = profile;
  const funds = useGetDealingFundsQuery(undefined, { skip: investorRate !== null });
  if (investorRate === null && !funds.data?.totalCount) {
    return null;
  }

  const title = "Managed funds";
  const how = howToTell(profile);
  return (
    <section aria-label={title} className="flex flex-col gap-3">
      <h3 className="text-sm font-medium">{title}</h3>
      <DetailGrid>
        <DetailItem label="Rate for fund income">{`${fundTaxRate.ratePercent} %`}</DetailItem>
        <DetailItem label="Rate you told us">
          {investorRate === null ? "None" : `${investorRate.ratePercent} %, on ${investorRate.notifiedOn}`}
        </DetailItem>
      </DetailGrid>
      <p className="text-sm">{reasons[fundTaxRate.basis] ?? fundTaxRate.basis}</p>
      {how ? <p className="text-sm">{how}</p> : null}
      {fundTaxRate.basis === "NonResident" ? null : (
        <p className="text-sm text-muted-foreground">This page does not work out which rate applies to you.</p>
      )}
    </section>
  );
}
