import { Link, useParams } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  noPerson,
  useGetDueDiligenceQuery,
  useGetEvidenceQuery,
  useGetSubmissionQuery,
  type SubmissionItem,
} from "@/features/dueDiligence/dueDiligenceApi";
import { levelLabel, partyKindLabel, partyName, standingLines } from "@/features/dueDiligence/dueDiligenceLabels";
import {
  dueDiligenceRoute,
  EntityParticularsBlock,
  LevelBlock,
  Line,
  ParticularsBlock,
  partyRoute,
  RelationshipBlock,
  StatusWord,
  SubmissionLines,
  VerificationsTable,
} from "@/features/dueDiligence/dueDiligenceParts";

/**
 * adviser-portal-due-diligence-entities "One submission": the related parties that were in it, with what each was and
 * its note. A name is a link while the party is still on the record, in the current submission or former.
 */
function RelatedPartiesThen({
  customerId,
  parties,
  onRecord,
}: {
  customerId: string;
  parties: SubmissionItem["parties"];
  onRecord: (partyId: string) => boolean;
}) {
  const related = parties.filter((party) => party.role === "Related");
  if (related.length === 0) {
    return null;
  }
  return (
    <Section title="Related parties">
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Name</TableHead>
                <TableHead>What it is</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {related.map((party) => (
                <TableRow key={party.id}>
                  <TableCell className="min-w-40 whitespace-normal">
                    {onRecord(party.id) ? (
                      <Link to={partyRoute(customerId, party.id)} className={recordLinkClass}>
                        {partyName(party)}
                      </Link>
                    ) : (
                      <span>{partyName(party)}</span>
                    )}
                    <span className="block text-xs text-muted-foreground">{partyKindLabel(party.kind)}</span>
                  </TableCell>
                  <TableCell className="min-w-56 whitespace-normal">
                    {standingLines(party).map((line) => (
                      <span key={line} className="block">
                        {line}
                      </span>
                    ))}
                    {party.note ? (
                      <span className="block text-xs text-muted-foreground [word-break:normal] break-words">{party.note}</span>
                    ) : null}
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
    </Section>
  );
}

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
  // due-diligence-entities R6: every decided submission has the kind the record has.
  const record = useGetDueDiligenceQuery(id, { skip: !id });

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
          {item.parties
            .filter((party) => party.role === "Customer")
            .map((party) =>
              party.entity ? (
                <EntityParticularsBlock key={party.id} holderKind={record.data?.holderKind ?? null} entity={party.entity} />
              ) : (
                <ParticularsBlock key={party.id} holderKind={record.data?.holderKind ?? "Individual"} person={party.person ?? noPerson} />
              ),
            )}
          <RelatedPartiesThen
            customerId={id}
            parties={item.parties}
            onRecord={(partyId) => parties.some((party) => party.id === partyId)}
          />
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
              <VerificationsTable customerId={id} verifications={restsOn} documents={documents} checks={parties.flatMap((party) => party.identityChecks ?? [])} />
            ) : (
              <Muted>Loading…</Muted>
            )}
          </Section>
        </>
      )}
    </div>
  );
}
