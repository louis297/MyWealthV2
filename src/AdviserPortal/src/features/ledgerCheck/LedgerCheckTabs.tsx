import { PageTabs } from "@/components/portal";

/** adviser-portal-page-structure PS29: the page tabs of the ledger check, Check and Replay records. */
export function LedgerCheckTabs() {
  return (
    <PageTabs
      label="Ledger check pages"
      tabs={[
        { to: "/ledger-check", label: "Check" },
        { to: "/ledger-replays", label: "Replay records" },
      ]}
    />
  );
}
