import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type AdvisoryFeeSchedule, useGetAllAdvisorySchedulesQuery } from "@/features/advisoryFees/advisoryFeesApi";
import { advisoryTabLine } from "@/features/advisoryFees/advisoryFeeText";
import { advisoryScheduleStates } from "@/features/advisoryFees/advisoryScheduleState";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { bandsText } from "@/features/fees/feeText";
import { FeesTabs } from "@/features/fees/FeesTabs";
import { scheduleStateTone, todayUtc } from "@/features/fees/scheduleState";
import { canManageFees, canReadAdvisoryFeeRuns } from "@/features/session/roles";
import { cn } from "cn";

function byCurrency(items: AdvisoryFeeSchedule[]) {
  const groups = new Map<string, AdvisoryFeeSchedule[]>();
  for (const item of items) {
    groups.set(item.currency, [...(groups.get(item.currency) ?? []), item]);
  }
  return [...groups.entries()]
    .sort(([a], [b]) => a.localeCompare(b))
    .map(([currency, rows]) => ({
      currency,
      rows: [...rows].sort((a, b) => b.effectiveFrom.localeCompare(a.effectiveFrom)),
    }));
}

/** adviser-portal-advisory-fees FA1–FA4: the Advisory fees tab of the Fees page. */
export function FeesAdvisoryPage() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { data } = useGetAllAdvisorySchedulesQuery();
  const currencies = useGetCurrenciesQuery();
  const places = new Map((currencies.data ?? []).map((item) => [item.code, item.decimalPlaces]));
  const items = data ?? [];
  const states = advisoryScheduleStates(items, todayUtc());

  return (
    <Page>
      <PageHeading
        title="Fees"
        description={advisoryTabLine}
        actions={
          <>
            {canReadAdvisoryFeeRuns(role) ? (
              <Link to="/fees/advisory-runs" className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
                Advisory fee runs
              </Link>
            ) : null}
            {canManageFees(role) ? (
              <Link to="/fees/advisory/new" className={cn(buttonVariants({ size: "sm" }))}>
                New schedule
              </Link>
            ) : null}
          </>
        }
      />
      <FeesTabs />
      <div className="flex flex-col gap-6">
        {data && items.length === 0 ? (
          <Muted>No advisory fee schedules yet. No account is charged until a schedule starts.</Muted>
        ) : null}
        {byCurrency(items).map(({ currency, rows }) => (
          <Section key={currency} title={currency}>
            <Card className="gap-0 py-0">
              <CardContent className="px-0">
                <Table aria-label={`${currency} advisory fee schedules`}>
                  <TableHeader>
                    <TableRow>
                      <TableHead>Effective from</TableHead>
                      <TableHead>Rates a year</TableHead>
                      <TableHead>State</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {rows.map((row) => (
                      <TableRow key={row.id}>
                        <TableCell>
                          <Link to={`/fees/advisory/${row.id}`} className={recordLinkClass}>
                            {`${row.effectiveFrom} UTC`}
                          </Link>
                        </TableCell>
                        <TableCell>{bandsText(row.bands, places.get(currency), "value")}</TableCell>
                        <TableCell>
                          <StatusBadge status={states.get(row.id) ?? ""} tone={scheduleStateTone(states.get(row.id) ?? "")} />
                        </TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </CardContent>
            </Card>
          </Section>
        ))}
      </div>
    </Page>
  );
}
