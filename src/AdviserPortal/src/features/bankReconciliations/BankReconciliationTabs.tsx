import { PageTabs } from "@/components/portal";

/** adviser-portal-page-structure PS30: the page tabs of the bank reconciliation, Accounts and History. */
export function BankReconciliationTabs() {
  return (
    <PageTabs
      label="Bank reconciliation pages"
      tabs={[
        { to: "/bank-reconciliations", label: "Accounts", end: true },
        { to: "/bank-reconciliations/history", label: "History" },
      ]}
    />
  );
}
