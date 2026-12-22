import { Link } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type Assessment, type AssessmentLine, type RiskProfile, useGetRiskProfileQuery } from "@/features/advice/adviceApi";
import { assessmentState, departureLabel } from "@/features/advice/adviceLabels";
import { adviceRoute, assessmentRoute, DepartureLines, OutcomeLines, useMayWriteAdvice } from "@/features/advice/adviceParts";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/**
 * adviser-portal-advice "Risk profile" (AV8): the profile a person of the firm set, what it was read from, and what the
 * answers give, for the section and for the page of an assessment.
 */
export function AssessmentLines({
  assessment,
  answersLink,
}: {
  assessment: Assessment;
  /** The page of the assessment, from the section only. */
  answersLink?: string;
}) {
  return (
    <>
      <div className="flex flex-col gap-1">
        <p className="text-sm font-medium">Risk profile: {assessment.profile}</p>
        {assessment.profileDescription ? <Muted>{assessment.profileDescription}</Muted> : null}
      </div>
      <p className="text-sm">
        {`From the answers the customer gave on ${assessment.statedOn}, to version ${assessment.questionnaireVersion} of your firm's questionnaire (${assessment.questionnaireName}).`}
        {answersLink ? (
          <>
            {" "}
            <Link to={answersLink} className={recordLinkClass}>
              The answers
            </Link>
          </>
        ) : null}
      </p>
      <OutcomeLines outcome={assessment} />
      <DepartureLines assessment={assessment} />
    </>
  );
}

function AssessmentsTable({ customerId, assessments }: { customerId: string; assessments: AssessmentLine[] }) {
  return (
    <div className="flex flex-col gap-2">
      <h3 className="text-sm font-medium">Assessments</h3>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Said on</TableHead>
                <TableHead>Profile</TableHead>
                <TableHead>Compared with the answers</TableHead>
                <TableHead>Recorded</TableHead>
                <TableHead>Status</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {assessments.map((item) => (
                <TableRow key={item.id}>
                  <TableCell>
                    <Link to={assessmentRoute(customerId, item.id)} className={recordLinkClass}>
                      {item.statedOn}
                    </Link>
                  </TableCell>
                  <TableCell>{item.profile}</TableCell>
                  <TableCell>{departureLabel(item.departure)}</TableCell>
                  <TableCell>{formatInstant(item.recordedAt)}</TableCell>
                  <TableCell>{assessmentState(item)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </div>
  );
}

function CurrentProfile({ customerId, riskProfile }: { customerId: string; riskProfile: RiskProfile }) {
  const { current, currentQuestionnaireVersion } = riskProfile;
  if (!current) {
    return <Muted>No risk profile yet.</Muted>;
  }
  return (
    <Card>
      <CardContent className="flex flex-col gap-3">
        <AssessmentLines assessment={current} answersLink={assessmentRoute(customerId, current.id)} />
        {current.questionnaireVersion === currentQuestionnaireVersion ? null : (
          <p className="text-sm">
            {`Your firm's questionnaire is now version ${currentQuestionnaireVersion}. This assessment answers version ${current.questionnaireVersion}.`}
          </p>
        )}
      </CardContent>
    </Card>
  );
}

/** adviser-portal-advice "Risk profile" (AV8, AV9): the profile in force and every assessment, the withdrawn ones too. */
export function RiskProfileSection({ customerId }: { customerId: string }) {
  const mayWrite = useMayWriteAdvice();
  const read = useGetRiskProfileQuery(customerId, { skip: !customerId, refetchOnMountOrArgChange: true });

  if (!read.data) {
    return (
      <Section title="Risk profile">
        <Muted>{read.isError ? "The risk profile could not be read." : "Loading…"}</Muted>
      </Section>
    );
  }

  return (
    <Section
      title="Risk profile"
      actions={
        mayWrite ? (
          <Link
            to={adviceRoute(customerId, "/risk-profile/new")}
            className={cn(buttonVariants({ variant: read.data.current ? "outline" : "default", size: "sm" }))}
          >
            Record an assessment
          </Link>
        ) : null
      }
    >
      <CurrentProfile customerId={customerId} riskProfile={read.data} />
      {read.data.assessments.length > 0 ? (
        <AssessmentsTable customerId={customerId} assessments={read.data.assessments} />
      ) : null}
    </Section>
  );
}
