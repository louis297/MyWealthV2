import { useAppSelector } from "@/app/hooks";
import { type FundOfRecord, FundLink } from "@/features/managedFunds/fundOfRecord";
import { canReadManagedFunds } from "@/features/session/roles";

/** The fund of an instruction, with its symbol: a link to its page for a person who may open it, and text for an Adviser (UD14). */
export function FundName({ item }: { item: FundOfRecord & { symbol?: string } }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return (
    <>
      {canReadManagedFunds(role) ? <FundLink record={item} /> : item.managedFundName}
      {item.symbol ? ` (${item.symbol})` : null}
    </>
  );
}
