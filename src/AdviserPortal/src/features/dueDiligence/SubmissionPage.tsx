import { Link, useParams } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { noPerson, useGetEvidenceQuery, useGetSubmissionQuery } from "@/features/dueDiligence/dueDiligenceApi";
import { levelLabel } from "@/features/dueDiligence/dueDiligenceLabels";
import {
  dueDiligenceRoute,
  LevelBlock,
  Line,
  ParticularsBlock,
  RelationshipBlock,
  StatusWord,
  SubmissionLines,
  VerificationsTable,
} from "@/features/dueDiligence/dueDiligenceParts";

function isStatus(error: unknown, status: number) {
  return typeof error === "object" && error !== null && "status" in error && error.status === status;
}

/**
 * adviser-portal-due-diligence "One submission": what the record held when it was submitted, and what was decided on
 * it, with the verifications it rests on in their state of today. It writes nothing.
 */
export function SubmissionPage() {
  const { id = "", number = "" } = useParams();
  const submissionNumber = Number(number);
  const valid = Number.isInteger(submissionNumber) && submissionNumber > 0;
  const submission = useGetSubmissionQuery({ customerId: id, number: submissionNumber }, { skip: !id || !valid });
  const evidence = useGetEvidenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });

  if (!valid || isStatus(submission.error, 404)) {
    return <Muted>Not found</Muted>;
  }
  if (submission.isError) {
    return <Muted>The submission could not be read.</Muted>;
  }
  if (!submission.data) {
    return <Muted>Loading…</Muted>;
  }

  const item = submission.data;
  const discarded = item.status === "Discarded";
  const parties = evidence.data?.parties ?? [];
  const documents = parties.flatMap((party) => party.documents);
  const restsOn = item.restsOn
    .map((verificationId) => parties.flatMap((party) => party.verifications).find((candidate) => candidate.id === verificationId))
    .filter((verification) => verification !== undefined);

  return (
    <div className="flex flex-col gap-6">
      <Section title={`Submission ${item.number}`}>
        <Card>
          <CardContent className="flex flex-col gap-2">
            <div className="flex flex-wrap gap-1">
              <StatusWord status={item.status} />
            </div>
            {item.level ? <Line>Level: {levelLabel(item.level)}</Line> : null}
            <SubmissionLines submission={item} />
          </CardContent>
        </Card>
      </Section>
      {discarded ? (
        <Muted>This submission was discarded. What it held was not kept.</Muted>
      ) : (
        <>
          {item.parties.map((party) => (
            <ParticularsBlock key={party.id} holderKind={party.kind === "Person" ? "Individual" : party.kind} person={party.person ?? noPerson} />
          ))}
          <RelationshipBlock relationship={item.relationship} />
          {/* adviser-portal-due-diligence-enhanced ED16: the content, without the indicators of today. */}
          {item.level ? <LevelBlock level={item.level} enhanced={item.enhanced ?? null} /> : null}
          <Section title="It rests on">
            {/* adviser-portal-due-diligence-review "One submission": the reasons it answers, in words on the Review page. */}
            {item.answers.length > 0 ? (
              <p className="text-sm">
                {item.answers.length === 1 ? "It answers 1 review reason." : `It answers ${item.answers.length} review reasons.`}{" "}
                <Link to={dueDiligenceRoute(id, "/review")} className={recordLinkClass}>
                  Review
                </Link>
              </p>
            ) : null}
            {evidence.data ? (
              <VerificationsTable customerId={id} verifications={restsOn} documents={documents} />
            ) : (
              <Muted>Loading…</Muted>
            )}
          </Section>
        </>
      )}
    </div>
  );
}
