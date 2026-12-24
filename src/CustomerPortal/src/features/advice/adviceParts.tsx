import { type ReactNode, useState } from "react";
import { Muted, Page, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { MyAssessment, ToldParts } from "@/features/advice/adviceApi";
import {
  aboveCeilingSentence,
  departureSentence,
  importanceLabel,
  lineKindLabel,
  statedAmount,
} from "@/features/advice/adviceLabels";

/** A link in a sentence or a list of these pages: underlined, as nothing else says that it is one. */
export const adviceLinkClass = "underline underline-offset-4";

/** A text a person of the firm wrote, with its line breaks. */
export function Prose({ children }: { children: string }) {
  return <p className="max-w-prose text-sm break-words whitespace-pre-line">{children}</p>;
}

/** A section of the page Advice. A read that failed says so in its own section, and the others stay. */
export function AdviceSection<T>({
  title,
  read,
  children,
}: {
  title: string;
  read: { data?: T; isError: boolean };
  children: (data: T) => ReactNode;
}) {
  return (
    <Section title={title}>
      <Card>
        <CardContent className="flex flex-col gap-5">
          {read.isError ? <Muted>This could not be read.</Muted> : read.data ? children(read.data) : <Muted>Loading…</Muted>}
        </CardContent>
      </Card>
    </Section>
  );
}

/** A part of a section under a heading of its own. */
export function Part({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-2">
      <h3 className="text-sm font-medium">{title}</h3>
      {children}
    </div>
  );
}

/** Something long that a reader opens: a button, and what is under it only while it is open. */
export function Fold({ label, children }: { label: string; children: ReactNode }) {
  const [open, setOpen] = useState(false);
  return (
    <div className="flex flex-col gap-3">
      <div>
        <Button type="button" variant="outline" size="sm" aria-expanded={open} onClick={() => setOpen(!open)}>
          {label}
        </Button>
      </div>
      {open ? children : null}
    </div>
  );
}

/** What a page under `/advice` shows while it has no answer: "Not found" for an id that is not the Customer's (C120). */
export function NoAnswer({ error }: { error: unknown }) {
  const missing = typeof error === "object" && error !== null && "status" in error && (error.status === 404 || error.status === 400);
  return (
    <Page>
      <Muted>{missing ? "Not found" : error ? "This could not be read." : "Loading…"}</Muted>
    </Page>
  );
}

/** Why the profile is not the one the answers give, each sentence only when it applies. */
export function DepartureLines({ assessment }: { assessment: Pick<MyAssessment, "departure" | "aboveCeiling" | "reason"> }) {
  const departure = departureSentence(assessment.departure);
  return (
    <>
      {departure ? <p className="text-sm">{departure}</p> : null}
      {assessment.aboveCeiling ? <p className="text-sm">{aboveCeilingSentence}</p> : null}
      {assessment.reason ? <Prose>{`Your adviser's reason: ${assessment.reason}`}</Prose> : null}
    </>
  );
}

function ToldPart({ title, part, children }: { title: string; part: { statedOn: string } | null; children?: ReactNode }) {
  return (
    <Part title={title}>
      {part ? (
        <>
          <p className="text-xs text-muted-foreground">{`You told us on ${part.statedOn}`}</p>
          {children}
        </>
      ) : (
        <Muted>Not recorded yet.</Muted>
      )}
    </Part>
  );
}

/** customer-portal-advice "What you told us": the four parts. No missing part is listed and nothing is added up (C110). */
export function WhatYouToldUs({ told }: { told: ToldParts }) {
  const { situation, needs, experience, goals } = told;
  return (
    <>
      <ToldPart title="Your money" part={situation}>
        {situation && situation.lines.length > 0 ? (
          <Table aria-label="Your money">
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
            {`You can put aside in a year: ${statedAmount(situation.savingsPerYear.amount, situation.savingsPerYear.currency)}`}
          </p>
        ) : null}
        {situation?.note ? <Prose>{situation.note}</Prose> : null}
      </ToldPart>
      <ToldPart title="What you need" part={needs}>
        {needs ? <Prose>{needs.text}</Prose> : null}
      </ToldPart>
      <ToldPart title="What you have invested in before" part={experience}>
        {experience ? <Prose>{experience.text}</Prose> : null}
      </ToldPart>
      <ToldPart title="Your goals" part={goals}>
        <Table aria-label="Your goals">
          <TableHeader>
            <TableRow>
              <TableHead>Goal</TableHead>
              <TableHead>How much it matters</TableHead>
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
      </ToldPart>
    </>
  );
}
