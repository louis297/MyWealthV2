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
      <p className="text-sm text-muted-foreground">
        A Custodial account can be opened once this customer's due diligence record is approved.{" "}
        <Link to={`/customers/${customerId}/due-diligence`} className={recordLinkClass}>
          Due diligence
        </Link>
      </p>
    );
  }
  return null;
}

/**
 * adviser-portal-due-diligence-file "No account while an end is in force": the server refuses an account of either
 * custody mode, and a reopen, with `business_relationship_ended` (due-diligence-file-and-register R7). The sentence is
 * said first: the server checks the end before the gate of due diligence.
 */
export function relationshipEnded(customer: Customer | undefined): boolean {
  return Boolean(customer?.relationship);
}

/** The sentence of an end in force; a TenantAdmin, who may withdraw it, gets the link to the section of the tab. */
export function RelationshipEndedSentence({ customerId, withLink }: { customerId: string; withLink: boolean }) {
  return (
    <p className="text-sm text-muted-foreground">
      An account can be opened once the end of the business relationship is withdrawn.
      {withLink ? (
        <>
          {" "}
          <Link to={`/customers/${customerId}/due-diligence#relationship-end`} className={recordLinkClass}>
            End of the business relationship
          </Link>
        </>
      ) : null}
    </p>
  );
}
