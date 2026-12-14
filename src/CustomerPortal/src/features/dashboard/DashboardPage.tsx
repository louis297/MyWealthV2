import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading } from "@/components/portal";
import { ByAccountType } from "@/features/dashboard/ByAccountType";
import { ByCurrency } from "@/features/dashboard/ByCurrency";
import { DetailsLine } from "@/features/dashboard/DetailsLine";
import { useGetCustomerNetWorthQuery } from "@/features/dashboard/dashboardApi";
import { HeldOnPlatformChart } from "@/features/dashboard/HeldOnPlatformChart";
import { NetWorthCard } from "@/features/dashboard/NetWorthCard";
import { TopHoldings } from "@/features/dashboard/TopHoldings";

/** customer-portal-look, "The Dashboard": the net worth card, the chart, By currency beside Top holdings, By account type. */
export function DashboardPage() {
  const id = useAppSelector((state) => state.session.currentUser?.id);
  const { data, isLoading, isError } = useGetCustomerNetWorthQuery(id ?? "", { skip: !id });

  if (!id || isLoading) {
    return <Muted>Loading session…</Muted>;
  }

  if (isError || !data) {
    return <Muted>Net worth is not available.</Muted>;
  }

  return (
    <Page>
      <PageHeading title="Dashboard" />
      <DetailsLine />
      <NetWorthCard netWorth={data} />
      <HeldOnPlatformChart
        customerId={id}
        heldElsewhere={data.breakdowns.byCustodyMode.some((entry) => entry.custodyMode === "External")}
      />
      <div className="grid gap-7 lg:grid-cols-2 [&>*]:min-w-0">
        <ByCurrency netWorth={data} />
        <TopHoldings netWorth={data} />
      </div>
      <ByAccountType netWorth={data} />
    </Page>
  );
}
