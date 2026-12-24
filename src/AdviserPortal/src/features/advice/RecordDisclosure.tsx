import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { recordLinkClass } from "@/components/portal";
import type { AdviceRecord } from "@/features/advice/adviceRecordsApi";
import { allGivenNow } from "@/features/disclosure/disclosureLabels";
import { disclosureRoute } from "@/features/disclosure/customerDisclosureParts";

/** Whether the firm gives advice only after the disclosure of the first stage (advice-disclosure R30). */
export function useAdviceNeedsDisclosure() {
  return useAppSelector((state) => state.session.tenant?.disclosure?.adviceNeedsDisclosure ?? false);
}

export function DisclosureLink({ customerId, children = "Disclosure" }: { customerId: string; children?: string }) {
  return (
    <Link to={disclosureRoute(customerId)} className={recordLinkClass}>
      {children}
    </Link>
  );
}

/** What the record kept on the day of the advice. */
function keptWords(disclosure: AdviceRecord["disclosure"]) {
  if (disclosure === null) {
    return "Whether the disclosure was given was not kept: this record was given before the platform kept it.";
  }
  const words = allGivenNow(disclosure.natureAndScope) ? "all given" : "not all given";
  return `On the day of the advice the disclosure of the first stage was ${words}.`;
}

/** adviser-portal-disclosure "The line Disclosure" (DS26): how it is now, or what the give kept. It has no tone. */
export function RecordDisclosure({ customerId, record }: { customerId: string; record: AdviceRecord }) {
  const asks = useAdviceNeedsDisclosure();
  if (record.given) {
    return (
      <p className="text-sm">
        {`${keptWords(record.disclosure)} `}
        <DisclosureLink customerId={customerId} />
      </p>
    );
  }
  const given = record.disclosure !== null && allGivenNow(record.disclosure.natureAndScope);
  return (
    <p className="text-sm">
      {`Disclosure of the first stage: ${given ? "all given" : "not all given"}. As it is now. The give looks at the day of the advice. `}
      {asks ? "Your firm gives advice only after it. " : null}
      <DisclosureLink customerId={customerId} />
    </p>
  );
}

/** What the dialog "Give" says of the disclosure, over its own sentences (DS28). */
export function useGiveDisclosureWords(record: AdviceRecord) {
  const asks = useAdviceNeedsDisclosure();
  if (asks) {
    return "Your firm gives advice only after its disclosure. The platform looks at the disclosure as it was on the day you enter.";
  }
  if (record.disclosure !== null && !allGivenNow(record.disclosure.natureAndScope)) {
    return "The disclosure of the first stage is not all given now. Your firm does not ask for it before a give. The record keeps whether it was all given on the day you enter.";
  }
  return undefined;
}
