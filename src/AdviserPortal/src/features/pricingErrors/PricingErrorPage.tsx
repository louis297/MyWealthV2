import { useState } from "react";
import { Link, useParams } from "react-router";
import { Messages, Muted, recordLinkClass, Section } from "@/components/portal";
import { isNotFound } from "@/features/dueDiligence/problems";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { useGetPricingErrorQuery } from "@/features/pricingErrors/pricingErrorsApi";
import { CompensationLines } from "@/features/pricingErrors/CompensationLines";
import { ErrorActions, FollowUpAction } from "@/features/pricingErrors/PricingErrorActions";
import { PricingErrorDeals } from "@/features/pricingErrors/PricingErrorDeals";
import { Days, FirmPayment, FollowUp, Outcome, TheRecord, Totals, WhatItWaitsFor } from "@/features/pricingErrors/PricingErrorSections";
import { PricingErrorStatus } from "@/features/pricingErrors/PricingErrorStatus";
import { errorDays } from "@/features/pricingErrors/pricingErrorText";

/** adviser-portal-fund-pricing-errors "The page of a pricing error" (PE11 to PE24). */
export function PricingErrorPage() {
  const { errorId = "" } = useParams();
  const { fund, base, mayWrite, mayChange } = useFundPage();
  const { data: error, error: failure, refetch } = useGetPricingErrorQuery({ fundId: fund.id, errorId });
  const [messages, setMessages] = useState<string[]>([]);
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
  function onConflict() {
    setMessages(["Another person changed this pricing error. It is shown as it is now."]);
    void refetch();
  }
  const onAsk = () => setMessages([]);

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
        <Messages messages={messages} />
        <WhatItWaitsFor error={error} />
        {mayChange ? <ErrorActions error={error} onAsk={onAsk} onConflict={onConflict} /> : null}
        <TheRecord error={error} />
        {all}
      </Section>
      <Days error={error} />
      <Totals error={error} />
      <FirmPayment error={error} />
      <Outcome error={error} />
      <FollowUp error={error} action={mayWrite ? <FollowUpAction error={error} onAsk={onAsk} onConflict={onConflict} /> : null} />
      <CompensationLines error={error} />
      <PricingErrorDeals error={error} />
      {mayWrite && error.status !== "Draft" ? (
        <p className="text-sm">
          {"The Pricing Error Report of this error is asked for on the Reports page. "}
          <Link to="/reports" className={recordLinkClass}>Reports</Link>
        </p>
      ) : null}
    </div>
  );
}
