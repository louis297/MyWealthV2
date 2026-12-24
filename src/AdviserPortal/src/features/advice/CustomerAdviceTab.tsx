import { useParams } from "react-router";
import { Muted } from "@/components/portal";
import { AdviceRecordsSection } from "@/features/advice/AdviceRecordsSection";
import { FactFindSection } from "@/features/advice/FactFindSection";
import { AdviceReviewLine } from "@/features/adviceReview/AdviceReviewLines";
import { DisclosureSection } from "@/features/disclosure/DisclosureSection";
import { RiskProfileSection } from "@/features/advice/RiskProfileSection";

/**
 * adviser-portal-advice "The tab Advice": what the firm holds for its advice to a Customer. It sends the reads of its
 * sections and no other (PS5), each time it is opened.
 */
export function CustomerAdviceTab() {
  const { id = "" } = useParams();
  return (
    <div className="flex flex-col gap-6">
      <Muted>
        What your firm holds for its advice to this customer. The customer reads it in their portal, except who wrote it.
      </Muted>
      <AdviceReviewLine customerId={id} />
      <FactFindSection customerId={id} />
      <RiskProfileSection customerId={id} />
      <AdviceRecordsSection customerId={id} />
      <DisclosureSection customerId={id} />
    </div>
  );
}
