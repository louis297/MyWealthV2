import { StatusBadge } from "@/components/portal";
import type { PricingErrorSummary } from "@/features/pricingErrors/pricingErrorsApi";
import { errorStatus, errorTone } from "@/features/pricingErrors/pricingErrorText";

/** The status of a pricing error, with a tone only while it waits (adviser-portal-page-pass "Tones"). */
export function PricingErrorStatus({ error }: { error: Pick<PricingErrorSummary, "status" | "settled"> }) {
  const tone = errorTone(error);
  return tone ? <StatusBadge status={errorStatus(error)} tone={tone} /> : <span>{errorStatus(error)}</span>;
}
