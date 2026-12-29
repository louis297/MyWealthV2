import { Link, useParams } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { isNotFound } from "@/features/dueDiligence/problems";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { useGetPricingErrorQuery } from "@/features/pricingErrors/pricingErrorsApi";
import { Days, FirmPayment, FollowUp, Outcome, TheRecord, Totals, WhatItWaitsFor } from "@/features/pricingErrors/PricingErrorSections";
import { PricingErrorStatus } from "@/features/pricingErrors/PricingErrorStatus";
import { errorDays } from "@/features/pricingErrors/pricingErrorText";

/** adviser-portal-fund-pricing-errors "The page of a pricing error" (PE11 to PE24). */
export function PricingErrorPage() {
  const { errorId = "" } = useParams();
  const { fund, base, mayWrite } = useFundPage();
  const { data: error, error: failure } = useGetPricingErrorQuery({ fundId: fund.id, errorId });
  const all = <p className="text-sm"><Link to={`${base}/pricing-errors`} className={recordLinkClass}>All pricing errors</Link></p>;

  if (isNotFound(failure)) {
    return (
      <div className="flex flex-col gap-2">
        <Muted>Not found</Muted>
        {all}
      </div>
    );
  }
  if (!error) {
    return <Muted>{failure ? "The pricing error could not be read." : "Loading…"}</Muted>;
  }
  return (
    <div className="flex flex-col gap-6">
      <Section
        title={
          <span className="flex flex-wrap items-center gap-2">
            {`Pricing error of ${errorDays(error)}`}
            <span className="text-sm font-normal text-muted-foreground"><PricingErrorStatus error={error} /></span>
          </span>
        }
      >
        <WhatItWaitsFor error={error} />
        <TheRecord error={error} />
        {all}
      </Section>
      <Days error={error} />
      <Totals error={error} />
      <FirmPayment error={error} />
      <Outcome error={error} />
      <FollowUp error={error} />
      {mayWrite && error.status !== "Draft" ? (
        <p className="text-sm">
          {"The Pricing Error Report of this error is asked for on the Reports page. "}
          <Link to="/reports" className={recordLinkClass}>Reports</Link>
        </p>
      ) : null}
    </div>
  );
}
