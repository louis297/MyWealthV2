import { useAppSelector } from "@/app/hooks";
import { MaybeLink, Section } from "@/components/portal";
import { canAccessCorporateActions } from "@/features/session/roles";
import { kindLabel, ratioText } from "@/features/corporateActions/corporateActionText";
import type { TransactionCorporateAction } from "@/features/transactions/transactionsApi";

/** D68: the event behind an entitlement posting, its quantities and a link to the corporate action. */
export function CorporateActionPostingBlock({ detail }: { detail: TransactionCorporateAction }) {
  // adviser-portal-compliance-officer-accounts CO5: text for a role that cannot open the corporate action.
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return (
    <Section title={`${kindLabel(detail.kind)} ${ratioText(detail)}`}>
      <p className="text-sm">{`Ex-date ${detail.exDate}`}</p>
      <p className="text-sm">{`${detail.quantityBefore} → ${detail.quantityAfter} shares`}</p>
      <MaybeLink to={`/corporate-actions/${detail.id}`} may={canAccessCorporateActions(role)}>Corporate action</MaybeLink>
    </Section>
  );
}
