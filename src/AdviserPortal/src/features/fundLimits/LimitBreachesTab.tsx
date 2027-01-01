import { Link } from "react-router";
import { FilterBar, Muted, recordLinkClass, Section, SelectField, StatusBadge, TextField } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FieldMessages, isRefusal, noProblems, problemsOf } from "@/features/dueDiligence/problems";
import { useFundLimitsPage } from "@/features/fundLimits/FundLimitsOfFundPage";
import { type LimitBreachSummary, useGetLimitBreachesQuery } from "@/features/fundLimits/fundLimitsApi";
import {
  breachStatusTone,
  breachStatusWords,
  groupWords,
  limitWords,
  measureText,
  notAssessed,
  outcomeWords,
  rangeWords,
  sourceWords,
  waitsForAssessment,
} from "@/features/fundLimits/fundLimitText";
import { Filter } from "@/features/fundTax/filters";
import { waitsClass } from "@/features/managedFunds/fundText";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";
import { cn } from "cn";

/** The choices of the filter Status, and what each asks for. The list opens without the withdrawn breaches, which count nowhere (point 12). */
const statusFilters = [
  { value: "", words: "Open and ended", status: "Open,Ended" },
  ...Object.entries(breachStatusWords).map(([value, words]) => ({ value, words, status: value })),
  { value: "All", words: "All", status: "" },
];

function Measured({ breach }: { breach: LimitBreachSummary }) {
  const { kind, firstMeasured, peakMeasured, lastMeasured } = breach;
  if (firstMeasured === null || peakMeasured === null || lastMeasured === null) {
    return null;
  }
  return (
    <>
      {`First ${measureText(kind, firstMeasured)}, furthest ${measureText(kind, peakMeasured)}, last ${measureText(kind, lastMeasured)}`}
      <span className="block text-xs text-muted-foreground">{`Range ${rangeWords(breach)}`}</span>
    </>
  );
}

function Assessment({ breach }: { breach: LimitBreachSummary }) {
  if (breach.outcome === null) {
    return waitsForAssessment(breach) ? <span className={waitsClass}>{notAssessed}</span> : null;
  }
  return (
    <>
      <span>{outcomeWords[breach.outcome] ?? breach.outcome}</span>
      <span className="block text-xs text-muted-foreground">{`aware on ${breach.awareOn}`}</span>
    </>
  );
}

function BreachRow({ breach }: { breach: LimitBreachSummary }) {
  const { base } = useFundLimitsPage();
  return (
    <TableRow>
      <TableCell className="min-w-48 whitespace-normal">
        <Link to={`${base}/breaches/${breach.id}`} className={recordLinkClass}>{limitWords(breach)}</Link>
        <span className="block text-xs text-muted-foreground">{sourceWords[breach.source] ?? breach.source}</span>
      </TableCell>
      <TableCell className="whitespace-normal">{groupWords[breach.group] ?? breach.group}</TableCell>
      <TableCell>
        <StatusBadge status={breachStatusWords[breach.status] ?? breach.status} tone={breachStatusTone(breach.status)} />
      </TableCell>
      <TableCell>{breach.firstDay}</TableCell>
      <TableCell>{breach.lastDay ?? (breach.status === "Open" ? "Not ended" : null)}</TableCell>
      <TableCell numeric>{breach.days}</TableCell>
      <TableCell className="min-w-56 whitespace-normal"><Measured breach={breach} /></TableCell>
      <TableCell className="min-w-40 whitespace-normal"><Assessment breach={breach} /></TableCell>
    </TableRow>
  );
}

function BreachList() {
  const { fund } = useFundLimitsPage();
  const { page, value, change, goTo } = useListParams();
  const [chosen, group, source, assessed, from, to] = ["status", "group", "source", "assessed", "from", "to"].map(value);
  const status = statusFilters.find((filter) => filter.value === chosen)?.status ?? chosen;
  const { data, error } = useGetLimitBreachesQuery(
    { fundId: fund.id, status, group, source, assessed, from, to, page, pageSize: 20 },
    { refetchOnMountOrArgChange: true },
  );
  const { fields, general } = isRefusal(error) ? problemsOf(error, ["From", "To"]) : noProblems;
  const isFiltered = [chosen, group, source, assessed, from, to].some((filter) => filter !== "");

  return (
    <>
      <FilterBar>
        <SelectField id="breaches-status" label="Status" value={chosen} onChange={(event) => change({ status: event.target.value })}>
          {statusFilters.map((filter) => <SelectItem key={filter.value} value={filter.value}>{filter.words}</SelectItem>)}
        </SelectField>
        <SelectField id="breaches-group" label="Group" value={group} onChange={(event) => change({ group: event.target.value })}>
          <SelectItem value="">All</SelectItem>
          {Object.entries(groupWords).map(([name, words]) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
        </SelectField>
        <SelectField id="breaches-source" label="Source" value={source} onChange={(event) => change({ source: event.target.value })}>
          <SelectItem value="">All</SelectItem>
          {Object.entries(sourceWords).map(([name, words]) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
        </SelectField>
        <SelectField id="breaches-assessed" label="Assessment" value={assessed} onChange={(event) => change({ assessed: event.target.value })}>
          <SelectItem value="">All</SelectItem>
          <SelectItem value="false">{notAssessed}</SelectItem>
          <SelectItem value="true">Assessed</SelectItem>
        </SelectField>
        <Filter messages={fields.From}>
          <TextField id="breaches-from" width="short" type="date" label="From" value={from} onChange={(event) => change({ from: event.target.value })} />
        </Filter>
        <Filter messages={fields.To}>
          <TextField id="breaches-to" width="short" type="date" label="To" value={to} onChange={(event) => change({ to: event.target.value })} />
        </Filter>
      </FilterBar>
      <p className="text-xs text-muted-foreground">Breaches that were outside on a day of this period.</p>
      {error ? (
        isRefusal(error) ? <FieldMessages messages={general} /> : <Muted>The breaches could not be read.</Muted>
      ) : !data ? (
        <Muted>Loading…</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{isFiltered ? "No breach is in this filter." : "This fund has no breach."}</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Breaches">
              <TableHeader>
                <TableRow>
                  <TableHead>Limit</TableHead>
                  <TableHead>Group</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead>First day</TableHead>
                  <TableHead>Last day</TableHead>
                  <TableHead numeric>Days</TableHead>
                  <TableHead>Measured</TableHead>
                  <TableHead>Assessment</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((breach) => <BreachRow key={breach.id} breach={breach} />)}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      {error ? null : <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />}
    </>
  );
}

/** adviser-portal-fund-limits "Breaches" (FL6 to FL8): the limit breaches of the fund, the open ones first. */
export function LimitBreachesTab() {
  const { base, mayWrite } = useFundLimitsPage();
  return (
    <Section
      title="Breaches"
      actions={mayWrite ? (
        <div className="flex flex-wrap items-center gap-3">
          <Link to="/reports" className={`${recordLinkClass} text-sm`}>Limit Breach Report</Link>
          <Link to={`${base}/breaches/new`} className={cn(buttonVariants({ size: "sm" }))}>Record a breach</Link>
        </div>
      ) : null}
    >
      <Muted>
        A breach is the stretch of days on which the platform measured a limit outside its range, or a breach that a person of your firm
        recorded. A breach stops nothing: no order, application, redemption or price is refused or held because of one.
      </Muted>
      <Muted>
        The platform measures the ranges of the target investment mix, the number of investors and the largest investor&apos;s share of the
        units. Every other limit is your firm&apos;s to watch.
      </Muted>
      <BreachList />
    </Section>
  );
}
