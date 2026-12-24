import { useState } from "react";
import { Link, useParams } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type Assessment,
  type RiskProfile,
  useGetAssessmentQuery,
  useGetRiskProfileQuery,
  useWithdrawAssessmentMutation,
} from "@/features/advice/adviceApi";
import { assessmentState, countsFor, questionKindLabel } from "@/features/advice/adviceLabels";
import { adviceRoute, newAssessmentRoute, Part, Prose, useMayWriteAdvice } from "@/features/advice/adviceParts";
import { AssessmentLines } from "@/features/advice/RiskProfileSection";
import { isNotFound, problemsOf } from "@/features/dueDiligence/problems";
import { TextDialog } from "@/features/dueDiligence/TextDialog";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

function AnswersTable({ answers }: { answers: Assessment["answers"] }) {
  return (
    <Table>
      <TableHeader>
        <TableRow>
          <TableHead>Question</TableHead>
          <TableHead>Answer</TableHead>
          <TableHead>What the question does</TableHead>
          <TableHead>What the answer counts for</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {answers.map((item) => (
          <TableRow key={item.question}>
            <TableCell className="whitespace-normal">{`${item.question}. ${item.text}`}</TableCell>
            <TableCell className="whitespace-normal">{item.answerText}</TableCell>
            <TableCell>{questionKindLabel(item.kind)}</TableCell>
            <TableCell>{countsFor(item.kind, item.score, item.ceiling)}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}

/**
 * AV20: what the withdrawal of `assessment` does to the risk profile of the Customer, from the assessments in the order
 * of the read, which is the order the current one is taken in (risk-profiles R27, R29). Nothing while they are not read.
 */
function afterWithdrawal(assessment: Assessment, riskProfile: RiskProfile | undefined): string[] {
  if (!riskProfile) {
    return [];
  }
  if (!assessment.current) {
    return ["The customer's risk profile does not change: it does not come from this assessment."];
  }
  const next = riskProfile.assessments.find((line) => !line.withdrawn && line.id !== assessment.id);
  return [
    next
      ? `After this, the customer's risk profile is ${next.profile}, from the assessment of ${next.statedOn}.`
      : "After this, the customer has no risk profile.",
  ];
}

/**
 * adviser-portal-advice "The page of one assessment" (AV14, AV19): the answers a Customer gave, what they give by the
 * firm's table, what a person set, and the withdrawal. A withdrawn one is recorded again from here.
 */
export function AssessmentPage() {
  const { id = "", assessmentId = "" } = useParams();
  const mayWrite = useMayWriteAdvice();
  const read = useGetAssessmentQuery({ customerId: id, assessmentId }, { refetchOnMountOrArgChange: true });
  // Only for the dialog of a person who may withdraw: a role that reads sends no call for it (AV15).
  const riskProfile = useGetRiskProfileQuery(id, { skip: !mayWrite, refetchOnMountOrArgChange: true });
  const [withdraw, withdrawing] = useWithdrawAssessmentMutation();
  const [asking, setAsking] = useState(false);
  const [messages, setMessages] = useState<string[]>([]);
  const assessment = read.data;

  if (!assessment) {
    return <Muted>{isNotFound(read.error) ? "Not found" : read.isError ? "The assessment could not be read." : "Loading…"}</Muted>;
  }

  async function onWithdraw(note: string) {
    setMessages([]);
    try {
      await withdraw({ customerId: id, assessmentId, note }).unwrap();
      setAsking(false);
    } catch (error: unknown) {
      setMessages(problemsOf(error).general);
    }
  }

  function ask(open: boolean) {
    setMessages([]);
    setAsking(open);
  }

  const { withdrawn } = assessment;
  return (
    <Section
      title={`Assessment of ${assessment.statedOn}`}
      actions={
        !mayWrite ? null : withdrawn ? (
          <Link to={newAssessmentRoute(id, assessment.id)} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>
            Record again
          </Link>
        ) : (
          <Button type="button" variant="outline" size="sm" onClick={() => ask(true)}>
            Withdraw
          </Button>
        )
      }
    >
      <p className="text-sm text-muted-foreground">{assessmentState(assessment)}</p>
      <Card>
        <CardContent className="flex flex-col gap-3">
          <AssessmentLines assessment={assessment} />
          {assessment.note ? (
            <Part title="Anything else that was said">
              <Prose>{assessment.note}</Prose>
            </Part>
          ) : null}
          <p className="text-xs text-muted-foreground">
            {`Recorded ${formatInstant(assessment.recordedAt)}${assessment.recordedBy ? ` by ${assessment.recordedBy.name}` : ""}`}
          </p>
          {withdrawn ? (
            <p className="max-w-prose text-sm break-words whitespace-pre-line">
              {`Withdrawn ${formatInstant(withdrawn.at)}${withdrawn.by ? ` by ${withdrawn.by.name}` : ""}: ${withdrawn.note}`}
            </p>
          ) : null}
        </CardContent>
      </Card>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <AnswersTable answers={assessment.answers} />
        </CardContent>
      </Card>
      <p className="text-sm">
        <Link to={adviceRoute(id)} className={recordLinkClass}>
          Back to Advice
        </Link>
      </p>
      <TextDialog
        open={asking}
        title="Withdraw this assessment"
        label="Note"
        sentence="Withdraw an assessment that was recorded by mistake: for the wrong customer, with a wrong answer, or twice. It stays on the file as withdrawn, and the customer no longer reads it. A withdrawal cannot be taken back."
        details={[
          ...afterWithdrawal(assessment, riskProfile.data),
          'To correct it, withdraw it and then choose "Record again": the form opens with these answers.',
        ]}
        confirmLabel="Withdraw"
        busy={withdrawing.isLoading}
        messages={messages}
        onConfirm={(note) => void onWithdraw(note)}
        onClose={() => ask(false)}
      />
    </Section>
  );
}
