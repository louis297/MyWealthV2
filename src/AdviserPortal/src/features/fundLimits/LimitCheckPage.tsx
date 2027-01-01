import { Link, useParams } from "react-router";
import { DetailGrid, DetailItem, Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { holderKindLabel } from "@/features/dueDiligence/dueDiligenceLabels";
import { isNotFound } from "@/features/dueDiligence/problems";
import { useFundLimitsPage } from "@/features/fundLimits/FundLimitsOfFundPage";
import { type LimitCheck, type LimitCheckLine, useGetLimitCheckQuery } from "@/features/fundLimits/fundLimitsApi";
import {
  assetShareText,
  groupWords,
  kindWords,
  lineReasonWords,
  lineStatusTone,
  lineStatusWords,
  measureText,
  rangeWords,
  unitShareText,
} from "@/features/fundLimits/fundLimitText";
import { useMoney } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";
import { addDays } from "@/shared/time/days";
import { cn } from "cn";

function AllChecks() {
  const { base } = useFundLimitsPage();
  return <p className="text-sm"><Link to={`${base}/checks`} className={recordLinkClass}>All checks</Link></p>;
}

/** FL19: the figures of the day. */
function CheckGrid({ check }: { check: LimitCheck }) {
  const { fund } = useFundLimitsPage();
  const { money } = useMoney();
  const { targetMix } = check;
  const ofFund = `/managed-funds/${fund.id}`;
  return (
    <Card>
      <CardContent>
        <DetailGrid>
          <DetailItem label="Units on issue">{formatUnits(check.unitsOnIssue)}</DetailItem>
          <DetailItem label="Investors">{check.investorCount}</DetailItem>
          <DetailItem label="Largest investor">
            {check.largestInvestorPercent === null ? "No unit on issue" : unitShareText(check.largestInvestorPercent)}
          </DetailItem>
          <DetailItem label="Investors with 5% or more">{check.investorsAtFivePercent}</DetailItem>
          <DetailItem label="Assets measured">
            {check.mixTotal === null ? "No mix was worked out" : (
              <Link to={`${ofFund}/valuations/${check.date}`} className={recordLinkClass}>{money(check.mixTotal, fund.baseCurrency)}</Link>
            )}
          </DetailItem>
          <DetailItem label="In no category">{check.unknownPercent === null ? null : assetShareText(check.unknownPercent)}</DetailItem>
          <DetailItem label="Target mix read">
            {targetMix === null ? "None" : (
              <Link to={`${ofFund}/fund-updates/target-mix`} className={recordLinkClass}>
                {targetMix.effectiveFrom === null ? "The first target mix" : `From ${targetMix.effectiveFrom}`}
              </Link>
            )}
          </DetailItem>
        </DetailGrid>
      </CardContent>
    </Card>
  );
}

function LineRow({ line }: { line: LimitCheckLine }) {
  const { base } = useFundLimitsPage();
  return (
    <TableRow>
      <TableCell className="min-w-48 whitespace-normal">{kindWords(line.kind, line.category)}</TableCell>
      <TableCell className="whitespace-normal">{groupWords[line.group] ?? line.group}</TableCell>
      <TableCell numeric>{line.measured === null ? null : measureText(line.kind, line.measured)}</TableCell>
      <TableCell numeric>{rangeWords(line)}</TableCell>
      <TableCell className="whitespace-normal">
        <StatusBadge status={lineStatusWords[line.status] ?? line.status} tone={lineStatusTone(line.status)} />
        {line.reason === null ? null : <span className="block min-w-48 text-xs text-muted-foreground">{lineReasonWords[line.reason] ?? line.reason}</span>}
      </TableCell>
      <TableCell>
        {line.breachId === null ? null : <Link to={`${base}/breaches/${line.breachId}`} className={recordLinkClass}>Breach</Link>}
      </TableCell>
    </TableRow>
  );
}

/** FL20, FL21. */
function Lines({ check }: { check: LimitCheck }) {
  return (
    <Section title="Lines">
      {check.lines.length === 0 ? (
        <Muted>
          No limit was checked on this day: the target investment mix had no range, and the fund was not stated as a multi-rate PIE on it.
        </Muted>
      ) : (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table aria-label="Lines">
                <TableHeader>
                  <TableRow>
                    <TableHead>Limit</TableHead>
                    <TableHead>Group</TableHead>
                    <TableHead numeric>Measured</TableHead>
                    <TableHead numeric>Range</TableHead>
                    <TableHead>Status</TableHead>
                    <TableHead>Breach</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {check.lines.map((line) => <LineRow key={`${line.kind} ${line.category}`} line={line} />)}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          {check.unknownPercent !== null && check.unknownPercent > 0 ? (
            <p className="text-sm">
              {`${assetShareText(check.unknownPercent)} of the assets is in no asset category. A line can read Inside while the fund holds something that nobody categorised.`}
            </p>
          ) : null}
          <Muted>
            A check that reads Inside on every line is no statement that the fund meets its investment policy or the Income Tax Act. The
            platform measures these lines and nothing else.
          </Muted>
        </>
      )}
    </Section>
  );
}

/** FL22: worked out by the server on the read, and no part of the stored check. */
function LargeInvestors({ check }: { check: LimitCheck }) {
  return (
    <Section title="Investors with 5% or more">
      <Muted>
        Worked out now from the unit register at the end of this day, with each name as it is today. The units of a Customer are added over
        every Account. The platform does not combine investors who are associated: that is your firm&apos;s to check.
      </Muted>
      {check.largeInvestors.length === 0 ? (
        <Muted>No investor held 5% or more.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Investors with 5% or more">
              <TableHeader>
                <TableRow>
                  <TableHead>Customer</TableHead>
                  <TableHead>Kind</TableHead>
                  <TableHead numeric>Units</TableHead>
                  <TableHead numeric>Share</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {check.largeInvestors.map((investor) => (
                  <TableRow key={investor.customerId}>
                    <TableCell className="whitespace-normal">
                      <Link to={`/customers/${investor.customerId}`} className={recordLinkClass}>{investor.customerName}</Link>
                    </TableCell>
                    <TableCell className="whitespace-normal">{investor.kind === null ? "No due diligence record" : holderKindLabel(investor.kind)}</TableCell>
                    <TableCell numeric>{formatUnits(investor.units)}</TableCell>
                    <TableCell numeric>{unitShareText(investor.percent)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
    </Section>
  );
}

/** adviser-portal-fund-limits "The check of a day" (FL19 to FL22). */
export function LimitCheckPage() {
  const { date = "" } = useParams();
  const { fund, base } = useFundLimitsPage();
  const { data: check, error } = useGetLimitCheckQuery({ fundId: fund.id, date });

  if (isNotFound(error)) {
    return (
      <Section title={`Check of ${date}`}>
        <Muted>This day is not checked.</Muted>
        <AllChecks />
      </Section>
    );
  }
  if (!check) {
    return <Muted>{error ? "The check could not be read." : "Loading…"}</Muted>;
  }

  const beside = (day: string, words: string) => (
    <Link to={`${base}/checks/${day}`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>{words}</Link>
  );
  return (
    <div className="flex flex-col gap-6">
      <Section
        title={`Check of ${check.date}`}
        actions={
          <div className="flex gap-2">
            {check.date > fund.startDate ? beside(addDays(check.date, -1), "Day before") : null}
            {check.date === fund.limitsCheckedThrough ? null : beside(addDays(check.date, 1), "Day after")}
          </div>
        }
      >
        {check.complete ? null : <p className="text-sm">A limit of this day could not be checked. A breach that was open stays as it was.</p>}
        <CheckGrid check={check} />
        <AllChecks />
      </Section>
      <Lines check={check} />
      <LargeInvestors check={check} />
    </div>
  );
}
