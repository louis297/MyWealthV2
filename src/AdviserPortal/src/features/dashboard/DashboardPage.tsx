import { Muted, Page, PageHeading } from "@/components/portal";
import { useGetNetWorthQuery } from "@/features/dashboard/dashboardApi";
import { FundsUnderManagementChart } from "@/features/dashboard/FundsUnderManagementChart";
import { NetWorthView } from "@/features/dashboard/NetWorthView";
import { WaitingPanel } from "@/features/dashboard/WaitingPanel";

export function DashboardPage() {
  const { data, isLoading } = useGetNetWorthQuery();

  return (
    <Page>
      <PageHeading title="Dashboard" />
      <WaitingPanel />
      {isLoading ? <Muted>Loading…</Muted> : null}
      {data ? <NetWorthView data={data} chart={<FundsUnderManagementChart />} /> : null}
    </Page>
  );
}
