import { Link } from "react-router";
import { Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useFundLimitsPage } from "@/features/fundLimits/FundLimitsOfFundPage";
import { type PieQuarterEnd, type PieRequirement, useGetPieRequirementsQuery } from "@/features/fundLimits/fundLimitsApi";
import {
  isFailureThatCounts,
  kindWords,
  lineStatusTone,
  lineStatusWords,
  measureText,
  notAssessed,
  outcomeWords,
  rangeWords,
  requirementStateWords,
  sourceWords,
} from "@/features/fundLimits/fundLimitText";
import { waitsClass } from "@/features/managedFunds/fundText";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";
import { utcDate } from "@/shared/time/days";

function State({ state, remedyBy = null }: { state: string; remedyBy?: string | null }) {
  const words = requirementStateWords[state] ?? state;
  return (
    <span className={isFailureThatCounts(state) ? waitsClass : undefined}>
      {remedyBy === null ? words : `${words} The next quarter end is ${remedyBy}.`}
    </span>
  );
}

function RequirementRow({ requirement }: { requirement: PieRequirement }) {
  const { base } = useFundLimitsPage();
  const { kind, title, measured, status, outcome, breachId } = requirement;
  return (
    <TableRow>
      <TableCell className="min-w-48 whitespace-normal">
        {kind === null ? title : kindWords(kind, null)}
        {kind === null ? <span className="block text-xs text-muted-foreground">{sourceWords.Recorded}</span> : null}
      </TableCell>
      <TableCell>
        {kind === null ? null : (
          <>
            {measured === null ? null : measureText(kind, measured)}
            <span className="block text-xs text-muted-foreground">{rangeWords(requirement)}</span>
          </>
        )}
      </TableCell>
      <TableCell>{status === null ? null : <StatusBadge status={lineStatusWords[status] ?? status} tone={lineStatusTone(status)} />}</TableCell>
      <TableCell className="min-w-40 whitespace-normal">
        {outcome !== null ? (outcomeWords[outcome] ?? outcome) : breachId !== null ? <span className={waitsClass}>{notAssessed}</span> : null}
      </TableCell>
      <TableCell className="min-w-48 whitespace-normal"><State state={requirement.state} remedyBy={requirement.remedyBy} /></TableCell>
      <TableCell>{breachId === null ? null : <Link to={`${base}/breaches/${breachId}`} className={recordLinkClass}>Breach</Link>}</TableCell>
    </TableRow>
  );
}

function QuarterEnd({ quarter }: { quarter: PieQuarterEnd }) {
  const { base } = useFundLimitsPage();
  return (
    <Section title={`Quarter end ${quarter.quarterEnd}`}>
      <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
        <span>{`Quarter from ${quarter.quarterStart}`}</span>
        <State state={quarter.state} />
        <Link to={`${base}/checks/${quarter.quarterEnd}`} className={recordLinkClass}>{`Check of ${quarter.quarterEnd}`}</Link>
      </p>
      {quarter.disregarded ? (
        <div className="text-sm">
          <p className="font-medium">Disregarded quarter</p>
          <Muted>
            It starts within six months and a day of the day from which the fund is stated as a multi-rate PIE. A failure on its last day
            starts no count.
          </Muted>
        </div>
      ) : null}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label={`Requirements on ${quarter.quarterEnd}`}>
            <TableHeader>
              <TableRow>
                <TableHead>Requirement</TableHead>
                <TableHead>Measured</TableHead>
                <TableHead>Check</TableHead>
                <TableHead>Assessment</TableHead>
                <TableHead>State</TableHead>
                <TableHead>Breach</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {quarter.requirements.map((requirement) => (
                <RequirementRow key={requirement.kind ?? requirement.breachId} requirement={requirement} />
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </Section>
  );
}

function QuarterEnds({ multiRatePieFrom }: { multiRatePieFrom: string }) {
  const { fund } = useFundLimitsPage();
  const { page, goTo } = useListParams();
  const { data, isError } = useGetPieRequirementsQuery({ fundId: fund.id, page, pageSize: 20 }, { refetchOnMountOrArgChange: true });
  return (
    <>
      <div className="flex flex-col gap-2">
        <Muted>
          For each quarter end since the day from which your firm states this fund as a multi-rate PIE, the platform shows what the check of
          that day read for two requirements: the number of investors, and the largest investor&apos;s share of the units. It measures no other
          requirement, applies no exception and combines no associated investors. A breach of a PIE requirement that a person recorded is
          listed on each quarter end it was open on.
        </Muted>
        <Muted>
          &quot;Failed&quot; means that the check of the quarter end read the requirement outside its range, or that a recorded breach was open on
          that day.
        </Muted>
        <p className="text-sm text-muted-foreground">
          This page changes nothing. A quarter end that reads &quot;Failed on this quarter end and on the one before&quot; changes no tax
          settings, stops no income and no tax, and tells nobody. Whether the fund is still a PIE, and from which day, your firm decides. When
          it has decided, a TenantAdmin states the last PIE day.{" "}
          <Link to={`/managed-funds/${fund.id}/tax`} className={recordLinkClass}>Tax settings</Link>
        </p>
        <Muted>A later assessment can change what a past quarter end reads. The page shows what your firm says now.</Muted>
      </div>
      {!data ? (
        <Muted>{isError ? "The quarter ends could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <div>
          <Muted>No quarter end of this fund is checked yet.</Muted>
          {multiRatePieFrom > utcDate() ? <Muted>{`Your firm states it as a multi-rate PIE from ${multiRatePieFrom}.`}</Muted> : null}
        </div>
      ) : (
        data.items.map((quarter) => <QuarterEnd key={quarter.quarterEnd} quarter={quarter} />)
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </>
  );
}

/** adviser-portal-fund-limits "PIE requirements" (FL5, FL23, FL24). The tab is shown for every fund (point 5). */
export function PieRequirementsTab() {
  const { fund, base } = useFundLimitsPage();
  return (
    <div className="flex flex-col gap-6">
      {fund.multiRatePieFrom === null ? (
        <div className="flex flex-col gap-2 text-sm">
          <Muted>
            This fund has no tax settings, so the platform checks no requirement of a PIE for it. Every check still counts its investors and
            its largest investor.
          </Muted>
          <p><Link to={`${base}/checks`} className={recordLinkClass}>Checks</Link></p>
        </div>
      ) : (
        <QuarterEnds multiRatePieFrom={fund.multiRatePieFrom} />
      )}
    </div>
  );
}
