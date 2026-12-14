import { useState } from "react";
import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  useGetDueDiligenceQuery,
  useGetEvidenceQuery,
  useGetSubmissionsQuery,
  type DueDiligenceRecord,
  type Evidence,
  type IdentityDocument,
} from "@/features/dueDiligence/dueDiligenceApi";
import { changeStatus, documentTypeLabel, recordStatus, riskRatingLabel } from "@/features/dueDiligence/dueDiligenceLabels";
import {
  AttentionText,
  documentRoute,
  Line,
  ParticularsBlock,
  RelationshipBlock,
  SubmissionLines,
  submissionRoute,
  VerificationsTable,
} from "@/features/dueDiligence/dueDiligenceParts";
import { roles } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/** DB5: the reads of the tab are read again each time the tab is opened. */
const fresh = { refetchOnMountOrArgChange: true } as const;

/**
 * adviser-portal-due-diligence "The tab Due diligence": the status card, the particulars, the relationship, the
 * evidence and the submissions of the record of a Customer.
 */
export function CustomerDueDiligenceTab() {
  const { id = "" } = useParams();
  const me = useAppSelector((state) => state.session.currentUser);
  const isTenantAdmin = me?.role === roles.tenantAdmin;
  const [submissionsPage, setSubmissionsPage] = useState(1);
  const record = useGetDueDiligenceQuery(id, { skip: !id, ...fresh });
  const evidence = useGetEvidenceQuery(id, { skip: !id, ...fresh });
  const submissions = useGetSubmissionsQuery({ customerId: id, page: submissionsPage }, { skip: !id, ...fresh });

  if (record.isError || evidence.isError) {
    return <Muted>The due diligence record could not be read.</Muted>;
  }
  if (!record.data || !evidence.data) {
    return <Muted>Loading…</Muted>;
  }

  const data = record.data;
  const hasRecord = data.status !== "None";
  return (
    <div className="flex flex-col gap-6">
      <StatusCard customerId={id} record={data} />
      <Particulars customerId={id} record={data} evidence={evidence.data} />
      <EvidenceSection customerId={id} record={data} evidence={evidence.data} />
      {hasRecord && submissions.data ? (
        <Section title="Submissions">
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Number</TableHead>
                    <TableHead>Status</TableHead>
                    <TableHead>Submitted</TableHead>
                    <TableHead>Decided</TableHead>
                    {isTenantAdmin ? <TableHead>Risk rating</TableHead> : null}
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {submissions.data.items.map((item) => {
                    const status = recordStatus(item.status);
                    return (
                      <TableRow key={item.number}>
                        <TableCell>
                          <Link to={submissionRoute(id, item.number)} className={recordLinkClass}>
                            {item.number}
                          </Link>
                        </TableCell>
                        <TableCell>
                          <StatusBadge status={status.word} tone={status.tone} />
                        </TableCell>
                        <TableCell>
                          {item.submittedBy && item.submittedAt
                            ? `${item.submittedBy.name}, ${formatInstant(item.submittedAt)}`
                            : null}
                        </TableCell>
                        <TableCell>
                          {item.decision
                            ? `${item.decision.outcome} by ${item.decision.by.name} on ${formatInstant(item.decision.at)}`
                            : item.discarded
                              ? `Discarded by ${item.discarded.by.name} on ${formatInstant(item.discarded.at)}`
                              : null}
                        </TableCell>
                        {isTenantAdmin ? (
                          <TableCell>{item.decision?.riskRating ? riskRatingLabel(item.decision.riskRating) : null}</TableCell>
                        ) : null}
                      </TableRow>
                    );
                  })}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          <Pager page={submissionsPage} pageSize={20} totalCount={submissions.data.totalCount} onPage={setSubmissionsPage} />
        </Section>
      ) : null}
    </div>
  );
}

/** adviser-portal-due-diligence "The status card". */
function StatusCard({ customerId, record }: { customerId: string; record: DueDiligenceRecord }) {
  const status = recordStatus(record.status);
  const change = record.change ? changeStatus(record.change) : null;
  const current = record.submission;
  return (
    <Section title="Status">
      <Card>
        <CardContent className="flex flex-col gap-2">
          <div className="flex flex-wrap gap-1">
            <StatusBadge status={status.word} tone={status.tone} />
            {change ? <StatusBadge status={change.word} tone={change.tone} /> : null}
          </div>
          {record.status !== "None" && record.since ? <Line>Since {formatInstant(record.since)}</Line> : null}
          {current?.status === "InPreparation" && record.updatedBy && record.updatedAt ? (
            <Line>
              Last changed by {record.updatedBy.name} on {formatInstant(record.updatedAt)}
            </Line>
          ) : null}
          {current ? <SubmissionLines submission={current} /> : null}
          {record.change && record.approved ? (
            <Line>
              Approved on {formatInstant(record.approved.decision.at)} by {record.approved.decision.by.name} (
              <Link to={submissionRoute(customerId, record.approved.number)} className={recordLinkClass}>
                submission {record.approved.number}
              </Link>
              ). It stands until the change is decided.
            </Line>
          ) : null}
          {record.approved?.evidenceWithdrawn ? (
            <Line>
              <AttentionText>
                A verification that the approved record rests on was withdrawn since. Nothing is stopped by this.
              </AttentionText>
            </Line>
          ) : null}
        </CardContent>
      </Card>
    </Section>
  );
}

/** adviser-portal-due-diligence "Particulars and relationship": the content of the current submission. */
function Particulars({ customerId, record, evidence }: { customerId: string; record: DueDiligenceRecord; evidence: Evidence }) {
  if (record.parties.length === 0) {
    return (
      <Section title="Particulars">
        <Muted>No due diligence record yet.</Muted>
      </Section>
    );
  }
  return (
    <>
      {record.change && record.approved ? (
        <p className="text-sm">
          This is the change, not the approved record. The approved record is{" "}
          <Link to={submissionRoute(customerId, record.approved.number)} className={recordLinkClass}>
            submission {record.approved.number}
          </Link>
          .
        </p>
      ) : null}
      {record.parties.map((party) => (
        <ParticularsBlock
          key={party.id}
          holderKind={record.holderKind}
          person={party.person}
          verification={{
            unverified: party.unverified ?? [],
            verifications: evidence.parties.find((item) => item.id === party.id)?.verifications ?? [],
          }}
        />
      ))}
      <RelationshipBlock relationship={record.relationship} />
    </>
  );
}

/** adviser-portal-due-diligence "Evidence of identity". */
function EvidenceSection({ customerId, record, evidence }: { customerId: string; record: DueDiligenceRecord; evidence: Evidence }) {
  if (record.status === "None" || evidence.parties.length === 0) {
    return (
      <Section title="Evidence of identity">
        <Muted>Record the particulars first. Evidence belongs to a record.</Muted>
      </Section>
    );
  }
  return (
    <Section title="Evidence of identity">
      {evidence.parties.map((party) => (
        <div key={party.id} className="flex flex-col gap-4">
          <Section title="Identity documents">
            <DocumentsTable customerId={customerId} documents={party.documents} />
          </Section>
          <Section title="Verifications">
            <VerificationsTable customerId={customerId} verifications={party.verifications} documents={party.documents} />
          </Section>
        </div>
      ))}
    </Section>
  );
}

function DocumentsTable({ customerId, documents }: { customerId: string; documents: IdentityDocument[] }) {
  if (documents.length === 0) {
    return <Muted>No document recorded.</Muted>;
  }
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Document</TableHead>
              <TableHead>Issued by</TableHead>
              <TableHead>Number</TableHead>
              <TableHead>Expires</TableHead>
              <TableHead>Copies</TableHead>
              <TableHead>In evidence</TableHead>
              <TableHead>Same number</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {documents.map((document) => (
              <TableRow key={document.id}>
                <TableCell>
                  <Link to={documentRoute(customerId, document.id)} className={recordLinkClass}>
                    {documentTypeLabel(document.type)}
                  </Link>
                  {document.description ? (
                    <span className="block text-xs text-muted-foreground">{document.description}</span>
                  ) : null}
                </TableCell>
                <TableCell>{document.issuingCountryName}</TableCell>
                <TableCell>{document.number}</TableCell>
                <TableCell>
                  {document.expiryDate ? `${document.expiryDate}${document.expired ? " (expired)" : ""}` : null}
                </TableCell>
                <TableCell>{document.copies.length}</TableCell>
                <TableCell>{document.inEvidence ? "Yes" : null}</TableCell>
                <TableCell>
                  {document.sameNumber.customers.length > 0 || document.sameNumber.elsewhere ? (
                    <AttentionText>Also recorded for another customer</AttentionText>
                  ) : null}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}
