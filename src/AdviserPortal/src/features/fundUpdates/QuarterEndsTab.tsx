import { Link } from "react-router";
import { Muted, recordLinkClass } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type QuarterEnd, useGetFundUpdateQuartersQuery } from "@/features/fundUpdates/fundUpdatesApi";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { noQuarterEnded, notReadyWords, readyWords } from "@/features/fundUpdates/fundUpdateText";
import { waitsClass } from "@/features/managedFunds/fundText";
import type { ManagedFundUnit } from "@/features/managedFunds/managedFundsApi";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/** The one thing of this tab that waits for a person: a held price, while the dealing of a quarter end waits for it. */
function HeldPrice({ unit }: { unit: ManagedFundUnit }) {
  const { fund } = useFundUpdatesPage();
  return (
    <div className="flex flex-col gap-1 text-sm">
      <p className={waitsClass}>{`The unit price of ${unit.heldDate} is held, so the fund is not dealt after that day.`}</p>
      <p>
        <Link to={`/managed-funds/${fund.id}/unit-prices/${unit.heldDate}`} className={recordLinkClass}>{`Open the price of ${unit.heldDate}`}</Link>
      </p>
    </div>
  );
}

function QuarterEndRow({ quarter: { quarterEnd, ready, notReady, release } }: { quarter: QuarterEnd }) {
  const { base } = useFundUpdatesPage();
  return (
    <TableRow>
      <TableCell>
        <Link to={`${base}/${quarterEnd}`} className={recordLinkClass}>{quarterEnd}</Link>
      </TableCell>
      <TableCell className="min-w-48 whitespace-normal">
        {readyWords(ready)}
        {notReady ? <span className="block text-xs text-muted-foreground">{notReadyWords[notReady] ?? notReady}</span> : null}
      </TableCell>
      <TableCell className="min-w-40 whitespace-normal">{release ? `${formatInstant(release.releasedAt)} by ${release.releasedBy.name}` : "Not released"}</TableCell>
    </TableRow>
  );
}

function QuarterEnds({ unit }: { unit: ManagedFundUnit }) {
  const { fund } = useFundUpdatesPage();
  const { page, goTo } = useListParams();
  const { data, isError } = useGetFundUpdateQuartersQuery({ fundId: fund.id, page, pageSize: 20 }, { refetchOnMountOrArgChange: true });
  return (
    <div className="flex flex-col gap-4">
      <Muted>
        A quarter end is ready when the fund is dealt through it and, for a fund with tax settings, its income is attributed through it: on
        the second day after it at the earliest. The platform makes no document by itself.
      </Muted>
      {unit.heldDate !== null && data?.items.some((quarter) => quarter.notReady === "NotDealt") ? <HeldPrice unit={unit} /> : null}
      {fund.status === "Open" ? (
        <p className="text-sm">
          <Link to={`/fund-updates/${fund.id}`} className={recordLinkClass}>As advisers and customers read them</Link>
        </p>
      ) : null}
      {!data ? (
        <Muted>{isError ? "The quarter ends of the fund could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{noQuarterEnded}</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Quarter ends">
              <TableHeader>
                <TableRow>
                  <TableHead>Quarter end</TableHead>
                  <TableHead>Figures</TableHead>
                  <TableHead>Released</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((quarter) => <QuarterEndRow key={quarter.quarterEnd} quarter={quarter} />)}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </div>
  );
}

/** adviser-portal-fund-update "Quarter ends" (UP9): the quarter ends that have come, what each waits for, and what is released. */
export function QuarterEndsTab() {
  const { fund } = useFundUpdatesPage();
  return fund.unit ? <QuarterEnds unit={fund.unit} /> : <Muted>This fund has no unit, so it has no quarter end.</Muted>;
}
