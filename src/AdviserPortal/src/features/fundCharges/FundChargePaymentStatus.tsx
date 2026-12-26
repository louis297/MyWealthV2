import { StatusBadge } from "@/components/portal";
import { paymentStatusWords } from "@/features/fundCharges/fundChargeText";

/** The status of a payment: a tone only on one that waits for a person (adviser-portal-page-pass "Tones"). */
export function FundChargePaymentStatus({ status }: { status: string }) {
  const words = paymentStatusWords[status] ?? status;
  return status === "AwaitingCash" || status === "PaymentFailed" ? <StatusBadge status={words} tone="attention" /> : <>{words}</>;
}
