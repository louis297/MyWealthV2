import type { ReactNode } from "react";
import { useAppSelector } from "@/app/hooks";
import { Muted } from "@/components/portal";
import { aboveCeilingLabel, departureLabel, numbersInWords, offListLabel } from "@/features/advice/adviceLabels";
import type { RiskOutcome } from "@/features/advice/adviceApi";
import { localDay } from "@/features/dueDiligence/dueDiligenceLabels";
import { canWriteAdvice } from "@/features/session/roles";

/** The routes under the tab Advice of a Customer. */
export function adviceRoute(customerId: string, rest = "") {
  return `/customers/${customerId}/advice${rest}`;
}

export function assessmentRoute(customerId: string, assessmentId: string) {
  return adviceRoute(customerId, `/risk-profile/assessments/${assessmentId}`);
}

/** The form that records an assessment; with `again`, the withdrawn assessment whose answers it starts from (AV19). */
export function newAssessmentRoute(customerId: string, again?: string) {
  return adviceRoute(customerId, `/risk-profile/new${again ? `?from=${again}` : ""}`);
}

export function recordRoute(customerId: string, recordId: string) {
  return adviceRoute(customerId, `/records/${recordId}`);
}

export function factFindVersionRoute(customerId: string, number: number) {
  return adviceRoute(customerId, `/fact-find/versions/${number}`);
}

/** Today where the person sits, as a date field takes it. */
export function today() {
  return localDay(new Date().toISOString());
}

/** adviser-portal-advice "Routes": a TenantAdmin and an Adviser may write; a ComplianceOfficer reads. */
export function useMayWriteAdvice() {
  return canWriteAdvice(useAppSelector((state) => state.session.currentUser?.role));
}

/** A form of the tab: for a role that only reads, the sentence in its place, and no call. */
export function WritersOnly({ children }: { children: ReactNode }) {
  return useMayWriteAdvice() ? children : <Muted>Your role reads this and does not change it.</Muted>;
}

/** A text a person typed, with its line breaks. */
export function Prose({ children }: { children: string }) {
  return <p className="max-w-prose text-sm break-words whitespace-pre-line">{children}</p>;
}

/** A part of a section, with its own heading. */
export function Part({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-2">
      <h3 className="text-sm font-medium">{title}</h3>
      {children}
    </div>
  );
}

/** What the answers give by the firm's own table, in two sentences. */
export function OutcomeLines({ outcome }: { outcome: Pick<RiskOutcome, "score" | "scoreProfile" | "ceiling" | "ceilingFrom"> }) {
  return (
    <>
      <p className="text-sm">
        {`The answers add up to ${outcome.score}, which your firm's table reads as ${outcome.scoreProfile}.`}
      </p>
      {outcome.ceiling ? (
        <p className="text-sm">
          {`${outcome.ceilingFrom.length === 1 ? "Answer" : "Answers"} ${numbersInWords(outcome.ceilingFrom)} ${
            outcome.ceilingFrom.length === 1 ? "sets" : "set"
          } a ceiling of ${outcome.ceiling}.`}
        </p>
      ) : null}
    </>
  );
}

/** What a person of the firm set beside what the answers give. Each line only when it applies, and none has a tone. */
export function DepartureLines({
  assessment,
}: {
  assessment: { departure: string; aboveCeiling: boolean; profileOnList: boolean; reason: string | null };
}) {
  const departure = departureLabel(assessment.departure);
  return (
    <>
      {departure ? <p className="text-sm">{departure}</p> : null}
      {assessment.aboveCeiling ? <p className="text-sm">{aboveCeilingLabel}</p> : null}
      {assessment.profileOnList ? null : <p className="text-sm">{offListLabel}</p>}
      {assessment.reason ? (
        <div className="flex flex-col gap-1">
          <p className="text-xs text-muted-foreground">Why another profile was set</p>
          <Prose>{assessment.reason}</Prose>
        </div>
      ) : null}
    </>
  );
}
