import { cn } from "cn";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { useGetNetWorthQuery } from "@/features/dashboard/dashboardApi";
import { FundsUnderManagementChart } from "@/features/dashboard/FundsUnderManagementChart";
import { NetWorthCard } from "@/features/dashboard/NetWorthCard";
import { NetWorthView } from "@/features/dashboard/NetWorthView";
import { waitingLines, WaitingPanel } from "@/features/dashboard/WaitingPanel";

/**
 * adviser-portal-dashboard-work-first "Layout". Row 1 holds what waits for someone, the net worth of now and the
 * chart of funds under management. The panel is first in the document, so it is first on a narrow window and for a
 * screen reader (roadmap U2); from the `xl` breakpoint the row is the card, the chart, then the panel.
 */
export function DashboardPage() {
  const { data, isLoading } = useGetNetWorthQuery();
  const me = useAppSelector((state) => state.session.currentUser);
  // WF8: a user with no line has no panel, and the row is two columns.
  const panel = waitingLines(me?.role, me?.compliancePermissions).length > 0;

  return (
    <Page>
      <PageHeading title="Dashboard" />
      {isLoading ? <Muted>Loading…</Muted> : null}
      <div
        className={cn(
          "grid gap-4",
          panel ? "xl:grid-cols-[minmax(0,1fr)_minmax(0,2fr)_minmax(0,1fr)]" : "xl:grid-cols-[minmax(0,1fr)_minmax(0,2fr)]",
        )}
      >
        <WaitingPanel className="xl:order-3" />
        {data ? <NetWorthCard data={data} className="xl:order-1" /> : null}
        <Card className="xl:order-2">
          <CardContent>
            <FundsUnderManagementChart />
          </CardContent>
        </Card>
      </div>
      {data ? <NetWorthView data={data} /> : null}
    </Page>
  );
}
