import type { ReactNode } from "react";
import { Muted } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { statedAmount } from "@/features/advice/adviceLabels";
import { Part, Prose } from "@/features/advice/adviceParts";
import { goneGoal, projectionGapLabel } from "@/features/advice/adviceRecordLabels";
import type { AdviceRecord, GoalProjection, ProjectionResult } from "@/features/advice/adviceRecordsApi";

export function projectionName(projection: Pick<GoalProjection, "goal">) {
  return projection.goal.name ?? goneGoal;
}

function Line({ children }: { children: string }) {
  return <p className="text-sm">{children}</p>;
}

/** The sentence of the comparison: two numbers, and nothing about whether the goal is reached (goal-projections R43). */
function compared({ goal, currency }: GoalProjection, { comparison, difference }: ProjectionResult) {
  if (!goal.amount || comparison === "NoAmount") {
    return null;
  }
  if (difference === null) {
    return `The customer gave the amount of this goal in ${goal.amount.currency}. It is not compared with this estimate.`;
  }
  const needs = `The customer said this goal needs ${statedAmount(goal.amount.amount, goal.amount.currency)} in today's money.`;
  if (difference === 0) {
    return `${needs} The estimate equals that.`;
  }
  return `${needs} The estimate is ${statedAmount(Math.abs(difference), currency)} ${difference < 0 ? "below" : "above"} that.`;
}

/** What the figure was worked out from: the rows of goal-projections R35 in the words of the staff. */
function WorkedOutFrom({ projection, result }: { projection: GoalProjection; result: ProjectionResult }) {
  const { currency, accounts, otherAmount, contributionPerYear, returnProfile } = projection;
  const { assumptions } = result;
  const rows: { label: string; key?: string; figure: ReactNode }[] = [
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
    ...(otherAmount ? [{ label: "Other money that counts", figure: statedAmount(otherAmount, currency) }] : []),
    { label: "Starting amount", figure: statedAmount(result.startingAmount, currency) },
    ...(contributionPerYear
      ? [
          {
            label: "Added each year",
            figure: `${statedAmount(contributionPerYear, currency)}, rising by ${assumptions.contributionGrowthPercent} % a year`,
          },
        ]
      : []),
    { label: "Years", figure: String(result.years) },
    {
      label: "Assumed return",
      figure: `${assumptions.returnPercent} % a year, the return your firm assumes for the risk profile ${returnProfile}`,
    },
    { label: "Assumed inflation", figure: `${assumptions.inflationPercent} % a year` },
    ...(result.weekly === null
      ? []
      : [{ label: "Assumed return while the money is spent", figure: `${assumptions.spendingReturnPercent} % a year` }]),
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
          <TableRow key={row.key ?? row.label}>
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

/** The sentences and the table of one projection, or the words of what stops its figures. */
function Figures({ projection }: { projection: GoalProjection }) {
  const { currency, spendingYears, result, missing } = projection;
  if (!result) {
    return (
      <ul className="list-disc pl-4 text-sm">
        {missing.map((gap) => (
          <li key={gap}>{projectionGapLabel(gap)}</li>
        ))}
      </ul>
    );
  }
  const sentence = compared(projection, result);
  return (
    <>
      <Line>{`About ${statedAmount(result.projected, currency)} on that day, in today's money.`}</Line>
      {result.weekly === null ? null : (
        <Line>
          {`Spent over ${spendingYears} ${spendingYears === 1 ? "year" : "years"} from then, that would be about ${statedAmount(result.weekly, currency)} a week, in today's money.`}
        </Line>
      )}
      {sentence ? <Line>{sentence}</Line> : null}
      <Line>{`Worked out on ${result.asOf} from:`}</Line>
      <WorkedOutFrom projection={projection} result={result} />
    </>
  );
}

function Assumptions({ assumptions }: { assumptions: ProjectionResult["assumptions"] }) {
  return (
    <div className="flex flex-col gap-1">
      <Line>{`The assumptions are those of your firm, version ${assumptions.version}.`}</Line>
      {assumptions.basis ? <Prose>{assumptions.basis}</Prose> : null}
    </div>
  );
}

function Estimates() {
  return <Line>These are estimates, not promises. They show what the money named below may come to if every assumption holds.</Line>;
}

/** AR30: the answer of the preview, under the fields of the form. A figure never stands without its assumptions. */
export function WorkedOut({ projection }: { projection: GoalProjection }) {
  return (
    <div className="flex flex-col gap-2 border-t pt-3" role="status">
      <Muted>Worked out now. It is worked out again, and kept, when the record is given.</Muted>
      {projection.result ? <Estimates /> : null}
      <Figures projection={projection} />
      {projection.result ? <Assumptions assumptions={projection.result.assumptions} /> : null}
    </div>
  );
}

/**
 * adviser-portal-advice-records "The projections" (AR31): each projection of a record, as it is now or as the give kept it.
 * The page works nothing out: every figure is a field of the read.
 */
export function ProjectionsBlock({ record }: { record: Pick<AdviceRecord, "projections" | "given"> }) {
  const { projections, given } = record;
  if (projections.length === 0) {
    return null;
  }
  const workedOut = projections.flatMap((projection) => (projection.result ? [projection.result] : []));
  const oneVersion = new Set(workedOut.map((result) => result.assumptions.version)).size === 1;
  return (
    <Part title="What this may lead to">
      {given ? null : <Muted>As it is now. It is fixed when the record is given.</Muted>}
      {workedOut.length > 0 ? <Estimates /> : null}
      {projections.map((projection) => (
        <Card key={projection.goal.id}>
          <CardContent className="flex flex-col gap-2">
            <h4 className="text-sm font-medium break-words">
              {`${projectionName(projection)}${projection.goal.targetDate ? `, by ${projection.goal.targetDate}` : ""}`}
            </h4>
            <Figures projection={projection} />
            {projection.result && !oneVersion ? <Assumptions assumptions={projection.result.assumptions} /> : null}
          </CardContent>
        </Card>
      ))}
      {oneVersion ? <Assumptions assumptions={workedOut[0].assumptions} /> : null}
      {workedOut.length > 0 ? (
        <>
          <Line>An assumed return is after fees and tax, as your firm estimates them. No fee and no tax is taken off beside it.</Line>
          <Line>
            The estimates count only the money named above. They take no account of other savings or income the customer may have or be entitled to, such as New Zealand Superannuation.
          </Line>
          <Line>
            The assumptions are about the future: what returns and prices will do, and that the amounts shown are added each year. What happens will differ, and the result may be much lower or higher.
          </Line>
        </>
      ) : null}
    </Part>
  );
}
