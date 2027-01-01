import { Link } from "react-router";
import { CheckField, FilterBar, Muted, recordLinkClass, Section, StatusBadge, TextField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { FieldMessages, isRefusal, noProblems, problemsOf } from "@/features/dueDiligence/problems";
import { useFundLimitsPage } from "@/features/fundLimits/FundLimitsOfFundPage";
import { type LimitCheckSummary, useGetLimitChecksQuery } from "@/features/fundLimits/fundLimitsApi";
import { assetShareText, unitShareText } from "@/features/fundLimits/fundLimitText";
import { Filter } from "@/features/fundTax/filters";
import { MixRowsTable } from "@/features/fundUpdates/MixRowsTable";
import { formatUnits } from "@/features/managedFunds/units";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";

/** FL17: read only. The form of a range is that of the target mix, in the fund updates of the fund. */
function RangesOfToday() {
  const { fund } = useFundLimitsPage();
  return (
    <Section
      title="The ranges of today"
      actions={<Link to={`/managed-funds/${fund.id}/fund-updates/target-mix`} className={`${recordLinkClass} text-sm`}>Target mix</Link>}
    >
      {fund.targetInvestmentMix === null ? (
        <Muted>This fund has no target investment mix, so no range is checked.</Muted>
      ) : (
        <>
          <MixRowsTable label="The ranges of today" rows={fund.targetInvestmentMix} />
          <Muted>A range is stated on a row of the target investment mix, for a day to come. Only a row with a range is checked.</Muted>
        </>
      )}
    </Section>
  );
}

function CheckRow({ check }: { check: LimitCheckSummary }) {
  const { base } = useFundLimitsPage();
  return (
    <TableRow>
      <TableCell>
        <Link to={`${base}/checks/${check.date}`} className={recordLinkClass}>{check.date}</Link>
        {check.complete ? null : <span className="block text-xs text-muted-foreground">A limit could not be checked</span>}
      </TableCell>
      <TableCell numeric>{check.lineCount === 0 ? "No limit" : check.lineCount}</TableCell>
      <TableCell numeric>
        {check.outsideCount > 0 ? <StatusBadge status={String(check.outsideCount)} tone="attention" /> : check.outsideCount}
      </TableCell>
      <TableCell numeric>{check.notCheckedCount}</TableCell>
      <TableCell numeric>{formatUnits(check.unitsOnIssue)}</TableCell>
      <TableCell numeric>{check.investorCount}</TableCell>
      <TableCell numeric>{check.largestInvestorPercent === null ? null : unitShareText(check.largestInvestorPercent)}</TableCell>
      <TableCell numeric>{check.unknownPercent === null ? null : assetShareText(check.unknownPercent)}</TableCell>
    </TableRow>
  );
}

/** FL18: the stored checks, the newest day first. */
function Checks() {
  const { fund } = useFundLimitsPage();
  const { page, value, change, goTo } = useListParams();
  const [from, to, outsideOnly] = [value("from"), value("to"), value("outsideOnly") === "true"];
  const { data, error } = useGetLimitChecksQuery({ fundId: fund.id, from, to, outsideOnly, page, pageSize: 20 }, { refetchOnMountOrArgChange: true });
  const { fields, general } = isRefusal(error) ? problemsOf(error, ["From", "To"]) : noProblems;

  return (
    <Section title="Checks">
      <FilterBar>
        <Filter messages={fields.From}>
          <TextField id="checks-from" width="short" type="date" label="From" value={from} onChange={(event) => change({ from: event.target.value })} />
        </Filter>
        <Filter messages={fields.To}>
          <TextField id="checks-to" width="short" type="date" label="To" value={to} onChange={(event) => change({ to: event.target.value })} />
        </Filter>
        <CheckField checked={outsideOnly} onChange={(event) => change({ outsideOnly: event.target.checked ? "true" : "" })}>
          Only days with a limit outside
        </CheckField>
      </FilterBar>
      {error ? (
        isRefusal(error) ? <FieldMessages messages={general} /> : <Muted>The checks could not be read.</Muted>
      ) : !data ? (
        <Muted>Loading…</Muted>
      ) : data.items.length === 0 ? (
        <Muted>
          {from || to || outsideOnly
            ? "No day is in this filter."
            : "No day is checked yet. A day is checked when it is dealt, two days after it at the earliest."}
        </Muted>
      ) : (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table aria-label="Checks">
                <TableHeader>
                  <TableRow>
                    <TableHead>Day</TableHead>
                    <TableHead numeric>Limits</TableHead>
                    <TableHead numeric>Outside</TableHead>
                    <TableHead numeric>Not checked</TableHead>
                    <TableHead numeric>Units on issue</TableHead>
                    <TableHead numeric>Investors</TableHead>
                    <TableHead numeric>Largest investor</TableHead>
                    <TableHead numeric>In no category</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {data.items.map((check) => <CheckRow key={check.date} check={check} />)}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          <Muted>
            A check is stored once and is never worked out again. A late booking, a new asset category of an Instrument and a change of the
            target mix or of the tax settings do not reach a stored check.
          </Muted>
        </>
      )}
      {error ? null : <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />}
    </Section>
  );
}

/** adviser-portal-fund-limits "Checks" (FL17, FL18). */
export function LimitChecksTab() {
  const { fund } = useFundLimitsPage();
  if (fund.unit === null) {
    return <Muted>This fund has no unit, so its limits are not checked. A breach can still be recorded.</Muted>;
  }
  return (
    <div className="flex flex-col gap-6">
      <RangesOfToday />
      <Checks />
    </div>
  );
}
