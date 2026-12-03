import { useAppSelector } from "@/app/hooks";
import { PageTabs } from "@/components/portal";
import { canReadAdvisoryFeeRuns } from "@/features/session/roles";

/**
 * adviser-portal-advisory-fees FA1, FA15; adviser-portal-page-structure PS27: the page tabs of Fees. Advisory fee
 * runs is a tab for a TenantAdmin only.
 */
export function FeesTabs() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return (
    <PageTabs
      label="Fee kinds"
      tabs={[
        { to: "/fees/trade", label: "Trade fees" },
        { to: "/fees/advisory", label: "Advisory fees" },
        ...(canReadAdvisoryFeeRuns(role) ? [{ to: "/fees/advisory-runs", label: "Advisory fee runs" }] : []),
      ]}
    />
  );
}
