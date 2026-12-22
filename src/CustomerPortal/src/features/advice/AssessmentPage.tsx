import { useParams } from "react-router";
import { Page, PageHeading, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type MyAssessment, useGetMyAssessmentQuery } from "@/features/advice/adviceApi";
import { numbersInWords } from "@/features/advice/adviceLabels";
import { DepartureLines, NoAnswer, Prose } from "@/features/advice/adviceParts";

/** The answers that set the limit, by the numbers of their questions. */
function limitSentence({ ceiling, ceilingFrom }: MyAssessment) {
  return ceilingFrom.length === 1
    ? `Your answer to question ${ceilingFrom[0]} sets a limit of ${ceiling}.`
    : `Your answers to questions ${numbersInWords(ceilingFrom)} set a limit of ${ceiling}.`;
}

/** customer-portal-advice C113: one assessment of the Customer's own. No answer shows what it counts for. */
export function AssessmentPage() {
  const { assessmentId = "" } = useParams();
  const { data: assessment, error } = useGetMyAssessmentQuery(assessmentId);

  if (!assessment || error) {
    return <NoAnswer error={error} />;
  }

  return (
    <Page>
      <PageHeading title={`Your answers of ${assessment.statedOn}`} />
      <Section title={assessment.profile}>
        <Card>
          <CardContent className="flex flex-col gap-3">
            {assessment.profileDescription ? <Prose>{assessment.profileDescription}</Prose> : null}
            <p className="text-sm">
              {`Your answers add up to ${assessment.score}, which the firm's table reads as ${assessment.scoreProfile}.`}
            </p>
            {assessment.ceiling ? <p className="text-sm">{limitSentence(assessment)}</p> : null}
            <DepartureLines assessment={assessment} />
            {assessment.note ? <Prose>{assessment.note}</Prose> : null}
          </CardContent>
        </Card>
      </Section>
      <Section title="Your answers">
        <Card>
          <CardContent>
            <Table aria-label="Your answers">
              <TableHeader>
                <TableRow>
                  <TableHead>Question</TableHead>
                  <TableHead>Your answer</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {assessment.answers.map((answer) => (
                  <TableRow key={answer.question}>
                    <TableCell className="whitespace-normal">{`${answer.question}. ${answer.text}`}</TableCell>
                    <TableCell className="whitespace-normal">
                      {answer.answerText}
                      {assessment.ceilingFrom.includes(answer.question) ? (
                        <span className="mt-1 block text-xs text-muted-foreground">This answer sets the limit.</span>
                      ) : null}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      </Section>
    </Page>
  );
}
