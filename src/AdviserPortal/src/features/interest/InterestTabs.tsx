import { useAppSelector } from "@/app/hooks";
import { PageTabs } from "@/components/portal";
import { canReadInterestRuns } from "@/features/session/roles";

/** adviser-portal-page-structure PS28: the page tabs of Interest. Runs is a tab for a TenantAdmin only. */
export function InterestTabs() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return (
    <PageTabs
      label="Interest pages"
      tabs={[
        { to: "/interest/rates", label: "Rates" },
        ...(canReadInterestRuns(role) ? [{ to: "/interest/runs", label: "Runs" }] : []),
      ]}
    />
  );
}
