import { Section } from "@/components/portal";
import { useGetCustomerQuery } from "@/features/customers/customersApi";
import { relationshipEndedLine } from "@/features/dueDiligence/dueDiligenceLabels";

/**
 * adviser-portal-due-diligence-file "The section": the end of the business relationship on the tab Due diligence. Every
 * reader of the tab sees that an end is in force; with none, a reader who sees no history sees no section.
 */
export function RelationshipEndSection({ customerId }: { customerId: string }) {
  const item = useGetCustomerQuery(customerId, { skip: !customerId });
  const relationship = item.data?.relationship ?? null;
  if (!relationship) {
    return null;
  }
  return (
    <Section title="End of the business relationship">
      <p className="text-sm">{`${relationshipEndedLine(relationship)} No account is opened or reopened for this customer while this stands.`}</p>
    </Section>
  );
}
