import type { ReactNode } from "react";
import { Muted, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { MyProjection } from "@/features/advice/adviceApi";
import { statedAmount } from "@/features/advice/adviceLabels";
import { Prose } from "@/features/advice/adviceParts";

function Line({ children }: { children: string }) {
  return <p className="text-sm">{children}</p>;
}

/** The sentence of the comparison: two numbers, and nothing about whether the goal is reached (goal-projections R43). */
function compared({ goal, currency, result }: MyProjection) {
  if (!goal.amount || result.comparison === "NoAmount") {
    return null;
  }
  if (result.difference === null) {
    return `You gave the amount of this goal in ${goal.amount.currency}. It is not compared with this estimate.`;
  }
  const needs = `You told us this goal needs ${statedAmount(goal.amount.amount, goal.amount.currency)} in today's money.`;
  if (result.difference === 0) {
    return `${needs} The estimate equals that.`;
  }
  const side = result.difference < 0 ? "below" : "above";
  return `${needs} The estimate is ${statedAmount(Math.abs(result.difference), currency)} ${side} that.`;
}

function WorkedOutFrom({ projection }: { projection: MyProjection }) {
  const { currency, accounts, otherAmount, contributionPerYear, returnProfile, result } = projection;
  const { assumptions } = result;
  const rows: { key: string; label: string; figure: ReactNode }[] = [
    ...accounts.map((account) => ({
      key: account.id,
      label: `In the account ${account.name}`,
      figure: (
        <>
          {statedAmount(account.value, currency)}
          {account.complete ? null : <span className="block">This leaves out holdings that had no price on that day.</span>}
        </>
      ),
    })),
    ...(otherAmount ? [{ key: "other", label: "Other money you count for this goal", figure: statedAmount(otherAmount, currency) }] : []),
    { key: "start", label: "Starting amount", figure: statedAmount(result.startingAmount, currency) },
    ...(contributionPerYear
      ? [
          {
            key: "added",
            label: "Added each year",
            figure: `${statedAmount(contributionPerYear, currency)}, rising by ${assumptions.contributionGrowthPercent} % a year`,
          },
        ]
      : []),
    { key: "years", label: "Years", figure: String(result.years) },
    {
      key: "return",
      label: "Assumed return",
      figure: `${assumptions.returnPercent} % a year, the return your adviser's firm assumes for the risk profile ${returnProfile}`,
    },
    { key: "inflation", label: "Assumed inflation", figure: `${assumptions.inflationPercent} % a year` },
    ...(result.weekly === null
      ? []
      : [{ key: "spending", label: "Assumed return while the money is spent", figure: `${assumptions.spendingReturnPercent} % a year` }]),
  ];
  return (
    <Table aria-label="What it was worked out from">
      <TableHeader>
        <TableRow>
          <TableHead>Counted or assumed</TableHead>
          <TableHead numeric>Figure</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {rows.map((row) => (
          <TableRow key={row.key}>
            <TableCell className="whitespace-normal">{row.label}</TableCell>
            <TableCell numeric className="whitespace-normal">
              {row.figure}
            </TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}

function Assumptions({ assumptions }: { assumptions: MyProjection["result"]["assumptions"] }) {
  return (
    <div className="flex flex-col gap-1">
      <Line>{`The assumptions are those of your adviser's firm, version ${assumptions.version}.`}</Line>
      {assumptions.basis ? <Prose>{assumptions.basis}</Prose> : null}
    </div>
  );
}

function Projection({ projection, withAssumptions }: { projection: MyProjection; withAssumptions: boolean }) {
  const { goal, currency, spendingYears, result } = projection;
  const sentence = compared(projection);
  return (
    <Card>
      <CardContent className="flex flex-col gap-2">
        <h3 className="text-sm font-medium break-words">{`${goal.name}, by ${goal.targetDate}`}</h3>
        <Line>{`About ${statedAmount(result.projected, currency)} on that day, in today's money.`}</Line>
        {result.weekly === null ? null : (
          <Line>
            {`Spent over ${spendingYears} ${spendingYears === 1 ? "year" : "years"} from then, that would be about ${statedAmount(result.weekly, currency)} a week, in today's money.`}
          </Line>
        )}
        {sentence ? <Line>{sentence}</Line> : null}
        <Line>{`Worked out on ${result.asOf} from:`}</Line>
        <WorkedOutFrom projection={projection} />
        {withAssumptions ? <Assumptions assumptions={result.assumptions} /> : null}
      </CardContent>
    </Card>
  );
}

/**
 * customer-portal-advice C126: the projections as the give kept them, in the words of the advice document (goal-projections
 * R35). The page works nothing out: every figure is a field of the record.
 */
export function MyProjections({ projections }: { projections: MyProjection[] }) {
  if (projections.length === 0) {
    return null;
  }
  const oneVersion = new Set(projections.map((projection) => projection.result.assumptions.version)).size === 1;
  return (
    <Section title="What this may lead to">
      <Line>These are estimates, not promises. They show what the money named below may come to if every assumption holds.</Line>
      {projections.map((projection) => (
        <Projection key={projection.goal.id} projection={projection} withAssumptions={!oneVersion} />
      ))}
      {oneVersion ? <Assumptions assumptions={projections[0].result.assumptions} /> : null}
      <Line>
        An assumed return is after fees and tax, as your adviser's firm estimates them. No fee and no tax is taken off beside it.
      </Line>
      <Line>
        The estimates count only the money named above. They take no account of other savings or income you may have or be entitled to, such as New Zealand Superannuation.
      </Line>
      <Line>
        The assumptions are about the future: what returns and prices will do, and that the amounts shown are added each year. What happens will differ, and the result may be much lower or higher.
      </Line>
      <Muted>If a figure about you is not right, tell your adviser.</Muted>
    </Section>
  );
}
