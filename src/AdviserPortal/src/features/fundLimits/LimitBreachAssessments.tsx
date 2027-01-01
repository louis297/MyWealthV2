import { DetailItem, Muted, Section, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { FirmText } from "@/features/fundLimits/FirmText";
import type { LimitBreach, LimitBreachAssessment } from "@/features/fundLimits/fundLimitsApi";
import { notStated, outcomeWords, waitsForAssessment } from "@/features/fundLimits/fundLimitText";
import { waitsClass } from "@/features/managedFunds/fundText";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

function Assessment({ assessment }: { assessment: LimitBreachAssessment }) {
  const texts: [string, string | null][] = [
    ["Cause", assessment.cause],
    ["Reason", assessment.reason],
    ["Steps to correct", assessment.correctionSteps],
    ["Steps against a recurrence", assessment.preventionSteps],
    ["Time frame for steps not yet taken", assessment.timeframe],
  ];
  return (
    <li>
      <Card>
        <CardContent className="flex flex-col gap-3">
          <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-sm">
            <h3 className="font-medium">{outcomeWords[assessment.outcome] ?? assessment.outcome}</h3>
            {assessment.current ? <StatusBadge status="Current" tone="neutral" /> : null}
            <span>{`Aware on ${assessment.awareOn}`}</span>
          </div>
          <dl className="grid gap-4">
            {texts.map(([label, words]) => (
              <DetailItem key={label} label={label}><FirmText>{words ?? notStated}</FirmText></DetailItem>
            ))}
          </dl>
          {assessment.reportedOn === null ? null : <p className="text-sm">{`Reported outside the platform on ${assessment.reportedOn}`}</p>}
          <Muted>{`${assessment.by.name}, ${formatInstant(assessment.at)}`}</Muted>
        </CardContent>
      </Card>
    </li>
  );
}

/** adviser-portal-fund-limits "Assessments" (FL10): every one that was made, in the order of the read, the newest first. */
export function LimitBreachAssessments({ breach }: { breach: LimitBreach }) {
  return (
    <Section title="Assessments">
      <Muted>
        An assessment is your firm&apos;s statement about this breach. Each one is kept beside every later one and is never changed. The
        platform reports nothing to anyone: what your firm reports to a supervisor or to a regulator, it sends itself.
      </Muted>
      {breach.assessments.length > 0 ? (
        <ul aria-label="Assessments" className="flex flex-col gap-3">
          {breach.assessments.map((assessment) => <Assessment key={assessment.id} assessment={assessment} />)}
        </ul>
      ) : waitsForAssessment(breach) ? (
        <p className={cn("text-sm", waitsClass)}>Not assessed.</p>
      ) : (
        <Muted>No assessment was made.</Muted>
      )}
    </Section>
  );
}
