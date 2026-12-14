import { Link } from "react-router";
import { recordLinkClass } from "@/components/portal";
import type { Customer } from "@/features/customers/customersApi";

/** Why a Custodial account cannot be opened or reopened for a Customer, the first that applies; null when it can, or
 * while the Customer item has not been read (due-diligence-decision R26, R27, R33). */
export type CustodialGate = "restricted" | "notApproved" | null;

export function custodialGate(customer: Customer | undefined): CustodialGate {
  if (!customer) {
    return null;
  }
  if (customer.restricted) {
    return "restricted";
  }
  if (customer.dueDiligence && customer.dueDiligence.status !== "Approved") {
    return "notApproved";
  }
  return null;
}

/** adviser-portal-due-diligence "The gate, before a form is sent": the sentence of the case. */
export function CustodialGateSentence({ gate, customerId }: { gate: CustodialGate; customerId: string }) {
  if (gate === "restricted") {
    return <p className="text-sm text-muted-foreground">A Custodial account cannot be opened while this customer is restricted.</p>;
  }
  if (gate === "notApproved") {
    return (
      <div className="flex flex-wrap gap-x-1 text-sm text-muted-foreground">
        <p>A Custodial account can be opened once this customer's due diligence record is approved.</p>
        <Link to={`/customers/${customerId}/due-diligence`} className={recordLinkClass}>
          Due diligence
        </Link>
      </div>
    );
  }
  return null;
}
