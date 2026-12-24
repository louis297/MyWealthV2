import { type FormEvent, useState } from "react";
import { useNavigate, useParams, useSearchParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { ErrorNotice, FormActions, Messages, Muted, Section, SelectField, TextField } from "@/components/portal";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Switch } from "@/components/ui/switch";
import {
  type Assessment,
  type RiskOutcome,
  type RiskQuestion,
  type RiskQuestionnaire,
  useGetAssessmentQuery,
  useGetRiskQuestionnaireVersionQuery,
  usePreviewRiskOutcomeMutation,
  useRecordAssessmentMutation,
} from "@/features/advice/adviceApi";
import { countsFor, questionKindLabel } from "@/features/advice/adviceLabels";
import { adviceRoute, assessmentRoute, OutcomeLines, today, WritersOnly } from "@/features/advice/adviceParts";
import { text, TextAreaField } from "@/features/dueDiligence/formFields";
import { FieldMessages, isNotFound, noProblems, type Problems, problemsOf } from "@/features/dueDiligence/problems";
import { useGetRiskQuestionnaireQuery } from "@/features/portfolios/portfoliosApi";

/** The answer chosen to each question, by the numbers of the version. */
type Answers = Record<number, number>;

const textMaxLength = 1000;
const fieldNames = ["StatedOn", "Answers", "Profile", "Reason", "Note", "QuestionnaireVersion", "Version"];

function Question({
  question,
  chosen,
  showCounts,
  onChoose,
}: {
  question: RiskQuestion;
  chosen: number | undefined;
  showCounts: boolean;
  onChoose: (answer: number) => void;
}) {
  return (
    <fieldset className="flex flex-col gap-2">
      <legend className="mb-2 max-w-prose text-sm font-medium">{`${question.number}. ${question.text}`}</legend>
      {showCounts ? <p className="text-xs text-muted-foreground">{questionKindLabel(question.kind)}</p> : null}
      {question.answers.map((answer) => {
        const id = `assessment-question-${question.number}-answer-${answer.number}`;
        return (
          <div key={answer.number} className="flex items-start gap-2 text-sm">
            <input
              id={id}
              type="radio"
              name={`assessment-question-${question.number}`}
              className="mt-0.5 size-4 shrink-0 accent-primary"
              checked={chosen === answer.number}
              aria-describedby={showCounts ? `${id}-counts` : undefined}
              onChange={() => onChoose(answer.number)}
            />
            <label htmlFor={id}>{answer.text}</label>
            {showCounts ? (
              <span id={`${id}-counts`} className="shrink-0 text-xs leading-5 text-muted-foreground">
                {countsFor(question.kind, answer.score, answer.ceiling)}
              </span>
            ) : null}
          </div>
        );
      })}
    </fieldset>
  );
}

/** The answers of an assessment that the version still asks for, as the form holds them. */
function answersOf(assessment: Assessment, questionnaire: RiskQuestionnaire): Answers {
  const asked = new Set(questionnaire.questions.map((question) => question.number));
  return Object.fromEntries(assessment.answers.filter((item) => asked.has(item.question)).map((item) => [item.question, item.answer]));
}

/**
 * The form for one version of the questionnaire. A new version starts it again, with nothing chosen. With `again`, a
 * withdrawn assessment of that version, it starts from the day, the answers and the note of that assessment (AV19); the
 * profile is set again from what the corrected answers give.
 */
function AssessmentForm({
  customerId,
  tenantId,
  questionnaire,
  again,
  onStartAgain,
}: {
  customerId: string;
  tenantId: string;
  questionnaire: RiskQuestionnaire;
  again?: Assessment;
  onStartAgain?: () => void;
}) {
  const navigate = useNavigate();
  const [preview, previewing] = usePreviewRiskOutcomeMutation();
  const [record, recording] = useRecordAssessmentMutation();
  const [statedOn, setStatedOn] = useState(() => again?.statedOn ?? today());
  const [answers, setAnswers] = useState<Answers>(() => (again ? answersOf(again, questionnaire) : {}));
  const [showCounts, setShowCounts] = useState(false);
  // The outcome with the answers it was worked out from: with any other answers there is no outcome (AV11).
  const [workedOut, setWorkedOut] = useState<{ answers: Answers; outcome: RiskOutcome } | null>(null);
  const [profile, setProfile] = useState("");
  const [reason, setReason] = useState("");
  const [note, setNote] = useState(again?.note ?? "");
  const [problems, setProblems] = useState<Problems>(noProblems);

  const outcome = workedOut?.answers === answers ? workedOut.outcome : null;
  const complete = questionnaire.questions.every((question) => answers[question.number] !== undefined);
  const choices = questionnaire.questions
    .filter((question) => answers[question.number] !== undefined)
    .map((question) => ({ question: question.number, answer: answers[question.number] }));
  const departs = outcome !== null && profile !== outcome.workedOutProfile;
  const changed = [...(problems.fields.QuestionnaireVersion ?? []), ...(problems.fields.Version ?? [])].length > 0;

  async function onWorkOut() {
    setProblems(noProblems);
    try {
      const result = await preview({ tenantId, version: questionnaire.version, answers: choices }).unwrap();
      setWorkedOut({ answers, outcome: result });
      setProfile(result.workedOutProfile);
    } catch (error: unknown) {
      setProblems(problemsOf(error, fieldNames));
    }
  }

  async function onRecord(event: FormEvent) {
    event.preventDefault();
    if (!outcome) {
      return;
    }
    if (departs && text(reason) === null) {
      setProblems({ fields: { Reason: ["Say why you set another profile."] }, general: [] });
      return;
    }
    setProblems(noProblems);
    try {
      const { id } = await record({
        customerId,
        body: {
          questionnaireVersion: questionnaire.version,
          statedOn: text(statedOn),
          answers: choices,
          // AV12: the worked-out profile is the server's to set, and it takes no reason.
          profile: departs ? profile : null,
          reason: departs ? text(reason) : null,
          note: text(note),
        },
      }).unwrap();
      void navigate(assessmentRoute(customerId, id));
    } catch (error: unknown) {
      setProblems(problemsOf(error, fieldNames));
    }
  }

  return (
    <form className="flex flex-col gap-6" onSubmit={(event) => void onRecord(event)}>
      {again ? (
        <Alert>
          <AlertDescription>
            {`You are recording again the assessment of ${again.statedOn}, which was withdrawn. These are the questions of version ${questionnaire.version} of your firm's questionnaire (${questionnaire.name}), which it answered. Correct what was wrong, work it out and record it.`}
          </AlertDescription>
        </Alert>
      ) : null}
      {questionnaire.starting ? (
        <Alert>
          <AlertDescription>
            This is the example questionnaire that comes with the platform. Nobody has tested whether it measures anything.
            Your firm can have its own written.
          </AlertDescription>
        </Alert>
      ) : null}
      <div className="flex flex-col gap-2">
        <TextField
          id="assessment-stated-on"
          width="short"
          type="date"
          label="The customer gave these answers on"
          value={statedOn}
          onChange={(event) => setStatedOn(event.target.value)}
        />
        <FieldMessages messages={problems.fields.StatedOn} />
      </div>
      <div className="flex items-center gap-2 text-sm">
        <Switch id="assessment-show-counts" aria-labelledby="assessment-show-counts-label" checked={showCounts} onCheckedChange={setShowCounts} />
        <span id="assessment-show-counts-label">Show what each answer counts for</span>
      </div>
      {questionnaire.questions.map((question) => (
        <Question
          key={question.number}
          question={question}
          chosen={answers[question.number]}
          showCounts={showCounts}
          onChoose={(answer) => setAnswers((previous) => ({ ...previous, [question.number]: answer }))}
        />
      ))}
      <FieldMessages messages={problems.fields.Answers} />
      <div>
        <Button type="button" variant="outline" disabled={!complete || previewing.isLoading} onClick={() => void onWorkOut()}>
          Work out
        </Button>
      </div>
      {outcome ? (
        <div className="flex flex-col gap-4">
          <div className="flex flex-col gap-1" role="status">
            <OutcomeLines outcome={outcome} />
          </div>
          <div className="flex flex-col gap-2">
            <SelectField id="assessment-profile" label="The profile you set" value={profile} onChange={(event) => setProfile(event.target.value)}>
              {questionnaire.profiles.map((item) => (
                <SelectItem key={item.name} value={item.name}>
                  {item.name}
                </SelectItem>
              ))}
            </SelectField>
            <FieldMessages messages={problems.fields.Profile} />
            <Muted>
              The platform works out a profile from your firm&apos;s own table. You set the profile, and you may set another
              with a reason.
            </Muted>
          </div>
          {departs ? (
            <TextAreaField
              id="assessment-reason"
              label="Why you set another profile"
              maxLength={textMaxLength}
              value={reason}
              messages={problems.fields.Reason}
              onChange={setReason}
            />
          ) : null}
        </div>
      ) : null}
      <TextAreaField
        id="assessment-note"
        label="Anything else that was said"
        hint="For a company or a trust, say who answered."
        maxLength={textMaxLength}
        value={note}
        messages={problems.fields.Note}
        onChange={setNote}
      />
      {changed && again ? (
        // risk-profiles R21: an earlier version takes answers up to the day the version after it was written.
        <ErrorNotice>
          {`Answers of this day are not recorded on version ${questionnaire.version}: your firm wrote the next version of its questionnaire before that day. Check the day.`}
        </ErrorNotice>
      ) : null}
      {changed && !again ? (
        <div className="flex flex-col items-start gap-2">
          <ErrorNotice>Your firm&apos;s questionnaire changed while this form was open. Start again with the new questions.</ErrorNotice>
          <Button type="button" variant="outline" onClick={onStartAgain}>
            Start again
          </Button>
        </div>
      ) : null}
      <Messages messages={problems.general} />
      <FormActions>
        <Button type="submit" disabled={!outcome || recording.isLoading}>
          Record
        </Button>
        <Button
          type="button"
          variant="outline"
          onClick={() => void navigate(again ? assessmentRoute(customerId, again.id) : adviceRoute(customerId))}
        >
          Cancel
        </Button>
      </FormActions>
    </form>
  );
}

function CurrentQuestionnaire({ customerId }: { customerId: string }) {
  const tenantId = useAppSelector((state) => state.session.currentUser?.tenantId ?? "");
  const read = useGetRiskQuestionnaireQuery(tenantId, { skip: !tenantId, refetchOnMountOrArgChange: true });
  const [started, setStarted] = useState(0);

  if (!read.data || read.isFetching) {
    return <Muted>{read.isError ? "The questionnaire of your firm could not be read." : "Loading…"}</Muted>;
  }

  return (
    <Card>
      <CardContent>
        <AssessmentForm
          key={started}
          customerId={customerId}
          tenantId={tenantId}
          questionnaire={read.data}
          onStartAgain={() => {
            setStarted((count) => count + 1);
            void read.refetch();
          }}
        />
      </CardContent>
    </Card>
  );
}

/** AV19: the form for a withdrawn assessment that is recorded again, with the version of the questionnaire it answered. */
function WithdrawnAssessment({ customerId, assessmentId }: { customerId: string; assessmentId: string }) {
  const tenantId = useAppSelector((state) => state.session.currentUser?.tenantId ?? "");
  const read = useGetAssessmentQuery({ customerId, assessmentId }, { refetchOnMountOrArgChange: true });
  const assessment = read.data;
  const version = useGetRiskQuestionnaireVersionQuery(
    { tenantId, number: assessment?.questionnaireVersion ?? 0 },
    { skip: !tenantId || !assessment?.withdrawn },
  );

  if (!assessment) {
    return <Muted>{isNotFound(read.error) ? "Not found" : read.isError ? "The assessment could not be read." : "Loading…"}</Muted>;
  }
  if (!assessment.withdrawn) {
    return <Muted>This assessment is in force. Withdraw it before you record it again.</Muted>;
  }
  if (!version.data) {
    return <Muted>{version.isError ? "The questionnaire of your firm could not be read." : "Loading…"}</Muted>;
  }

  return (
    <Card>
      <CardContent>
        <AssessmentForm customerId={customerId} tenantId={tenantId} questionnaire={version.data} again={assessment} />
      </CardContent>
    </Card>
  );
}

/**
 * adviser-portal-advice "The form that records an assessment" (AV10 to AV13, AV19). What was chosen is held here and
 * nowhere else, and is gone when the form is left (AV16). `?from=` names a withdrawn assessment to record again; the
 * address holds its id and nothing of its answers.
 */
export function AssessmentFormPage() {
  const { id = "" } = useParams();
  const [search] = useSearchParams();
  const from = search.get("from");
  return (
    <Section title={from ? "Record the assessment again" : "Record an assessment"}>
      <WritersOnly>
        {from ? <WithdrawnAssessment customerId={id} assessmentId={from} /> : <CurrentQuestionnaire customerId={id} />}
      </WritersOnly>
    </Section>
  );
}
