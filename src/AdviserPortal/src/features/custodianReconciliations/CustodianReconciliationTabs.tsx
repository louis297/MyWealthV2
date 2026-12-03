import { PageTabs } from "@/components/portal";

/** adviser-portal-page-structure PS30: the page tabs of the custodian reconciliation, Accounts and History. */
export function CustodianReconciliationTabs() {
  return (
    <PageTabs
      label="Custodian reconciliation pages"
      tabs={[
        { to: "/custodian-reconciliations", label: "Accounts", end: true },
        { to: "/custodian-reconciliations/history", label: "History" },
      ]}
    />
  );
}
