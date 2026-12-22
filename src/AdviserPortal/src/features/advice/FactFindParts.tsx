import type { ReactNode } from "react";
import { Muted } from "@/components/portal";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { FactFindParts as Parts } from "@/features/advice/adviceApi";
import { importanceLabel, lineKindLabel, missingLabel, statedAmount } from "@/features/advice/adviceLabels";
import { Part, Prose } from "@/features/advice/adviceParts";

/** A part of a fact find: the day it was said and what was said, or that it was not asked. */
function StatedPart({ title, part, children }: { title: string; part: { statedOn: string } | null; children?: ReactNode }) {
  return (
    <Part title={title}>
      {part ? (
        <>
          <p className="text-xs text-muted-foreground">Said on {part.statedOn}</p>
          {children}
        </>
      ) : (
        <Muted>Not asked yet.</Muted>
      )}
    </Part>
  );
}

/** adviser-portal-advice AV4: which parts hold nothing, and what that does not say. */
export function MissingLines({ missing }: { missing: string[] }) {
  return (
    <div className="flex flex-col gap-1">
      <p className="text-sm">
        {missing.length === 0 ? "Every part holds something." : `Still missing: ${missing.map(missingLabel).join(", ")}.`}
      </p>
      <Muted>This says which parts hold something. It does not say that the facts are enough for a piece of advice.</Muted>
    </div>
  );
}

/**
 * adviser-portal-advice "Fact find": the four parts of a version of a fact find, in the order of the read, with the
 * sums of the lines as the server gives them. Nothing is subtracted and nothing is folded here (AV4).
 */
export function FactFindParts({ factFind }: { factFind: Parts }) {
  const { situation, needs, experience, goals, totals } = factFind;
  return (
    <>
      <StatedPart title="Financial situation" part={situation}>
        {situation && situation.lines.length > 0 ? (
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>What</TableHead>
                <TableHead>Kind</TableHead>
                <TableHead numeric>Amount</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {situation.lines.map((line, index) => (
                <TableRow key={index}>
                  <TableCell className="whitespace-normal">{line.name}</TableCell>
                  <TableCell>{lineKindLabel(line.kind)}</TableCell>
                  <TableCell numeric>{statedAmount(line.amount, line.currency)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        ) : null}
        {situation?.savingsPerYear ? (
          <p className="text-sm">
            {`Can put aside in a year: ${statedAmount(situation.savingsPerYear.amount, situation.savingsPerYear.currency)}`}
          </p>
        ) : null}
        {situation?.note ? <Prose>{situation.note}</Prose> : null}
      </StatedPart>
      {totals.length > 0 ? (
        <Part title="Sums of the lines">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Currency</TableHead>
                <TableHead numeric>Income</TableHead>
                <TableHead numeric>Spending</TableHead>
                <TableHead numeric>Assets</TableHead>
                <TableHead numeric>Debts</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {totals.map((total) => (
                <TableRow key={total.currency}>
                  <TableCell>{total.currency}</TableCell>
                  <TableCell numeric>{statedAmount(total.income, total.currency)}</TableCell>
                  <TableCell numeric>{statedAmount(total.spending, total.currency)}</TableCell>
                  <TableCell numeric>{statedAmount(total.assets, total.currency)}</TableCell>
                  <TableCell numeric>{statedAmount(total.debts, total.currency)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </Part>
      ) : null}
      <StatedPart title="Needs" part={needs}>
        {needs ? <Prose>{needs.text}</Prose> : null}
      </StatedPart>
      <StatedPart title="Investment experience" part={experience}>
        {experience ? <Prose>{experience.text}</Prose> : null}
      </StatedPart>
      <StatedPart title="Goals" part={goals}>
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Goal</TableHead>
              <TableHead>Importance</TableHead>
              <TableHead numeric>{"Amount in today's money"}</TableHead>
              <TableHead>By</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {goals?.items.map((goal) => (
              <TableRow key={goal.id}>
                <TableCell className="whitespace-normal">{goal.name}</TableCell>
                <TableCell>{importanceLabel(goal.importance)}</TableCell>
                <TableCell numeric>{goal.amount ? statedAmount(goal.amount.amount, goal.amount.currency) : "—"}</TableCell>
                <TableCell>{goal.targetDate ?? "—"}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </StatedPart>
    </>
  );
}
