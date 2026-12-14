import { useParams } from "react-router";
import { Muted, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { useGetEvidenceQuery, useGetSubmissionQuery } from "@/features/dueDiligence/dueDiligenceApi";
import {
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
            <SubmissionLines submission={item} />
          </CardContent>
        </Card>
      </Section>
      {discarded ? (
        <Muted>This submission was discarded. What it held was not kept.</Muted>
      ) : (
        <>
          {item.parties.map((party) => (
            <ParticularsBlock key={party.id} holderKind={party.kind === "Person" ? "Individual" : party.kind} person={party.person} />
          ))}
          <RelationshipBlock relationship={item.relationship} />
          <Section title="It rests on">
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
