import { type FormEvent, type ReactNode, useState } from "react";
import { Link, Navigate, useNavigate, useParams } from "react-router";
import { DetailGrid, DetailItem, FormActions, Messages, Muted, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { text } from "@/features/dueDiligence/formFields";
import { isNotFound, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { BreachNotFound } from "@/features/fundLimits/BreachNotFound";
import { ChoiceField, FirmTextField } from "@/features/fundLimits/formFields";
import { useFundLimitsPage } from "@/features/fundLimits/FundLimitsOfFundPage";
import { type LimitBreach, useAssessLimitBreachMutation, useGetLimitBreachQuery } from "@/features/fundLimits/fundLimitsApi";
import { daysText, limitWords, measuresText, notAvailable, notEnded, rangeWords } from "@/features/fundLimits/fundLimitText";
import { FormPart } from "@/features/managedFunds/formParts";
import { useMoney } from "@/features/managedFunds/fundText";
import { utcDate } from "@/shared/time/days";
import { cn } from "cn";

/** fund-limits R18: the two outcomes of each group, and how the field of the reason is named with each. */
const outcomes: Record<string, { value: string; words: string; reason: string }[]> = {
  InvestmentPolicy: [
    { value: "Material", words: "Material", reason: "Why the breach is material" },
    { value: "NotMaterial", words: "Not material", reason: "Why the breach is not material" },
  ],
  PieRequirement: [
    { value: "RequirementNotMet", words: "The requirement was not met", reason: "Why the requirement was not met" },
    { value: "ExceptionApplies", words: "An exception applies", reason: "Which exception applies, and why" },
  ],
};

const fieldNames = ["Outcome", "AwareOn", "Cause", "Reason", "CorrectionSteps", "PreventionSteps", "Timeframe", "ReportedOn"];

/** What the platform gives for the judgement, read only. */
function GivenFigures({ breach }: { breach: LimitBreach }) {
  const { money } = useMoney();
  const measures = measuresText(breach);
  const figures: [string, ReactNode][] = [
    ["Limit", limitWords(breach)],
    ["First day", breach.firstDay],
    ["Last day", breach.lastDay ?? notEnded],
    ["Days", breach.days === null ? null : daysText(breach.days)],
    ["Measured", measures],
    ["Range on the first day", measures === null ? null : rangeWords(breach)],
    ["Net asset value on the first day", breach.netAssetValueOnFirstDay === null ? notAvailable : money(breach.netAssetValueOnFirstDay, breach.currency)],
  ];
  return (
    <>
      <Card>
        <CardContent>
          <DetailGrid>
            {figures.map(([label, figure]) => (figure === null ? null : (
              <DetailItem key={label} label={label}><span className="break-normal">{figure}</span></DetailItem>
            )))}
          </DetailGrid>
        </CardContent>
      </Card>
      <Muted>The platform gives these figures and no threshold. What the breach is, your firm says.</Muted>
    </>
  );
}

/** FL14 to FL16. It starts with the values of the current assessment (point 7). */
function AssessmentForm({ breach }: { breach: LimitBreach }) {
  const { fund, base } = useFundLimitsPage();
  const navigate = useNavigate();
  const [assess] = useAssessLimitBreachMutation();
  const start = breach.assessments.find((assessment) => assessment.current);
  const [outcome, setOutcome] = useState(start?.outcome ?? "");
  const [awareOn, setAwareOn] = useState(start?.awareOn ?? "");
  const [cause, setCause] = useState(start?.cause ?? "");
  const [reason, setReason] = useState(start?.reason ?? "");
  const [correctionSteps, setCorrectionSteps] = useState(start?.correctionSteps ?? "");
  const [preventionSteps, setPreventionSteps] = useState(start?.preventionSteps ?? "");
  const [timeframe, setTimeframe] = useState(start?.timeframe ?? "");
  const [reportedOn, setReportedOn] = useState(start?.reportedOn ?? "");
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);
  const { fields } = problems;
  const record = `${base}/breaches/${breach.id}`;
  const offered = outcomes[breach.group] ?? [];
  const today = utcDate();

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setBusy(true);
    try {
      const body = {
        outcome: text(outcome), awareOn: text(awareOn), cause: text(cause), reason: text(reason), correctionSteps: text(correctionSteps),
        preventionSteps: text(preventionSteps), timeframe: text(timeframe), reportedOn: text(reportedOn),
      };
      await assess({ fundId: fund.id, breachId: breach.id, body }).unwrap();
      void navigate(record);
    } catch (error: unknown) {
      setProblems(problemsOf(error, fieldNames));
      setBusy(false);
    }
  }

  return (
    <Card>
      <CardContent>
        <form className="flex flex-col gap-4" noValidate onSubmit={(event) => void onSubmit(event)}>
          <ChoiceField
            name="assessment-outcome" label="Outcome" options={offered} value={outcome} messages={fields.Outcome} onChange={setOutcome}
            hints={outcome === "ExceptionApplies" ? [
              'With this your firm states that the Income Tax Act does not count this failure, for a reason that the platform does not apply. A quarter end then reads the requirement as "Failed; assessed: an exception applies", and it starts no count of two quarter ends.',
            ] : []}
          />
          <FormPart messages={fields.AwareOn} hints={["It may be before the day the platform found the breach."]}>
            <TextField
              id="assessment-aware-on" width="short" type="date" label="The day your firm became aware" min={breach.firstDay} max={today} value={awareOn}
              onChange={(event) => setAwareOn(event.target.value)}
            />
          </FormPart>
          <FirmTextField id="assessment-cause" label="What caused the breach" maxLength={2000} value={cause} messages={fields.Cause} onChange={setCause} />
          <FirmTextField
            id="assessment-reason" label={offered.find(({ value }) => value === outcome)?.reason ?? "Why the outcome is what it is"} maxLength={2000}
            value={reason} messages={fields.Reason} onChange={setReason}
            hints={outcome === "NotMaterial" ? ["The Limit Breach Report prints this reason in its table of the other breaches."] : []}
          />
          <FirmTextField
            id="assessment-correction" label="Steps to correct" maxLength={2000} value={correctionSteps} messages={fields.CorrectionSteps}
            onChange={setCorrectionSteps}
          />
          <FirmTextField
            id="assessment-prevention" label="Steps against a recurrence" maxLength={2000} value={preventionSteps} messages={fields.PreventionSteps}
            onChange={setPreventionSteps}
          />
          <FirmTextField
            id="assessment-timeframe" label="Time frame for steps not yet taken" maxLength={500} value={timeframe} messages={fields.Timeframe}
            onChange={setTimeframe}
            hints={outcome === "Material" ? [
              'The Limit Breach Report prints these three for a breach assessed as material, and "Not stated" for one left empty.',
            ] : []}
          />
          <FormPart
            messages={fields.ReportedOn}
            hints={["The day your firm reported the breach to someone outside. The platform reports nothing."]}
          >
            <TextField
              id="assessment-reported-on" width="short" type="date" label="Reported outside the platform on" min={awareOn || breach.firstDay} max={today}
              value={reportedOn} onChange={(event) => setReportedOn(event.target.value)}
            />
          </FormPart>
          <Muted>
            This adds an assessment. The earlier ones stay as they are, and this one becomes the current one. An assessment changes no check
            and no breach, ends nothing and sends nothing.
          </Muted>
          <Messages messages={problems.general} />
          <FormActions>
            <Button type="submit" disabled={busy}>Save the assessment</Button>
            <Link to={record} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
          </FormActions>
        </form>
      </CardContent>
    </Card>
  );
}

/** adviser-portal-fund-limits "Assess a breach" (FL14 to FL16). */
export function LimitBreachAssessmentFormPage() {
  const { breachId = "" } = useParams();
  const { fund, base } = useFundLimitsPage();
  const { data: breach, error } = useGetLimitBreachQuery({ fundId: fund.id, breachId });

  if (isNotFound(error)) {
    return <BreachNotFound />;
  }
  if (!breach) {
    return <Muted>{error ? "The breach could not be read." : "Loading…"}</Muted>;
  }
  if (breach.status === "Withdrawn") {
    return <Navigate to={`${base}/breaches/${breach.id}`} replace />;
  }
  return (
    <Section title={breach.assessed ? "Assess again" : "Assess the breach"}>
      <GivenFigures breach={breach} />
      <AssessmentForm breach={breach} />
    </Section>
  );
}
