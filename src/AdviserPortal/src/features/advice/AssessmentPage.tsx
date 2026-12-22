import { Link, useParams } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type Assessment, useGetAssessmentQuery } from "@/features/advice/adviceApi";
import { assessmentState, countsFor, questionKindLabel } from "@/features/advice/adviceLabels";
import { adviceRoute, Part, Prose } from "@/features/advice/adviceParts";
import { AssessmentLines } from "@/features/advice/RiskProfileSection";
import { isNotFound } from "@/features/dueDiligence/problems";
import { formatInstant } from "@/shared/time/instant";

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
 * adviser-portal-advice "The page of one assessment" (AV14): the answers a Customer gave, what they give by the firm's
 * table, what a person set, and the withdrawal.
 */
export function AssessmentPage() {
  const { id = "", assessmentId = "" } = useParams();
  const read = useGetAssessmentQuery({ customerId: id, assessmentId }, { refetchOnMountOrArgChange: true });
  const assessment = read.data;

  if (!assessment) {
    return <Muted>{isNotFound(read.error) ? "Not found" : read.isError ? "The assessment could not be read." : "Loading…"}</Muted>;
  }

  const { withdrawn } = assessment;
  return (
    <Section title={`Assessment of ${assessment.statedOn}`}>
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
    </Section>
  );
}
