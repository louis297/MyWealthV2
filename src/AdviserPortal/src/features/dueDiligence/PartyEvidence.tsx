import { useState } from "react";
import { Link } from "react-router";
import { Messages, Muted, recordLinkClass, Section } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  useWithdrawVerificationMutation,
  type DueDiligenceRecord,
  type EvidenceParty,
  type IdentityCheckProvider,
  type IdentityDocument,
  type Verification,
} from "@/features/dueDiligence/dueDiligenceApi";
import { documentTypeLabel } from "@/features/dueDiligence/dueDiligenceLabels";
import { AttentionText, documentRoute, dueDiligenceRoute, VerificationsTable } from "@/features/dueDiligence/dueDiligenceParts";
import { IdentityChecksSection } from "@/features/dueDiligence/IdentityChecks";
import { problemsOf } from "@/features/dueDiligence/problems";
import { TextDialog } from "@/features/dueDiligence/TextDialog";
import { submittedSentence } from "@/features/dueDiligence/VerificationForm";
import { cn } from "cn";

type DocumentGroup = "identity" | "supporting" | "entity";

/**
 * adviser-portal-due-diligence "Evidence of identity", for one party: its tables of documents by group with their
 * buttons, and its verifications. adviser-portal-due-diligence-entities "Evidence": an entity shows the entity table
 * first and the identity table only when it holds such a document; a person shows the entity table when it holds one.
 * `forParty` puts the party in the address of each form; a `former` party has no button and no action.
 */
export function PartyEvidence({
  customerId,
  record,
  party,
  provider,
  forParty = false,
  former = false,
}: {
  customerId: string;
  record: DueDiligenceRecord;
  party: EvidenceParty;
  /** due-diligence-identity-checks R32: the firm's identity check connection, from the evidence read. */
  provider: IdentityCheckProvider | null | undefined;
  forParty?: boolean;
  former?: boolean;
}) {
  const [withdrawing, setWithdrawing] = useState<Verification | null>(null);
  const [sendWithdraw, withdrawState] = useWithdrawVerificationMutation();
  const [messages, setMessages] = useState<string[]>([]);
  // due-diligence-decision R8: no verification is recorded or withdrawn while the record is submitted.
  const submitted = record.submission?.status === "Submitted";

  async function withdraw(reason: string) {
    if (!withdrawing) {
      return;
    }
    setMessages([]);
    try {
      await sendWithdraw({ customerId, verificationId: withdrawing.id, reason }).unwrap();
      setWithdrawing(null);
    } catch (error: unknown) {
      setWithdrawing(null);
      setMessages(problemsOf(error).general);
    }
  }

  const entityDocuments = party.documents.filter((item) => item.group === "Entity");
  const identityDocuments = party.documents.filter((item) => item.group === "Identity");
  const isEntity = party.kind === "Entity";
  const partyParam = forParty ? party.id : undefined;
  const recordButton = (group: DocumentGroup) =>
    former ? null : <RecordDocument customerId={customerId} documents={party.documents} group={group} partyId={partyParam} />;
  const entityTable = (
    <Section title="Entity and authority documents" actions={recordButton("entity")}>
      <SupportingDocumentsTable customerId={customerId} documents={entityDocuments} empty="No entity document." />
    </Section>
  );
  // adviser-portal-due-diligence-entities "A former party": its verifications as they are, and no verification is recorded on it.
  const closed = submitted || former;
  return (
    <div className="flex flex-col gap-4">
      <Messages messages={messages} />
      <TextDialog
        open={withdrawing !== null}
        title="Withdraw the verification"
        label="Reason"
        sentence="A withdrawn verification stays on the record and cannot be put back."
        confirmLabel="Withdraw"
        busy={withdrawState.isLoading}
        onConfirm={(reason) => void withdraw(reason)}
        onClose={() => setWithdrawing(null)}
      />
      {isEntity ? entityTable : null}
      {!isEntity || identityDocuments.length > 0 ? (
        <Section title="Identity documents" actions={recordButton("identity")}>
          <DocumentsTable customerId={customerId} documents={identityDocuments} />
        </Section>
      ) : null}
      <Section title="Supporting documents" actions={recordButton("supporting")}>
        <SupportingDocumentsTable customerId={customerId} documents={party.documents.filter((item) => item.group === "Supporting")} />
      </Section>
      {!isEntity && entityDocuments.length > 0 ? entityTable : null}
      <Section
        title="Verifications"
        actions={
          closed ? null : (
            <Link
              to={dueDiligenceRoute(customerId, partyParam ? `/verifications/new?party=${partyParam}` : "/verifications/new")}
              className={cn(buttonVariants({ variant: "outline", size: "sm" }))}
            >
              Record a verification
            </Link>
          )
        }
      >
        {submitted ? <p className="text-sm text-muted-foreground">{submittedSentence}</p> : null}
        <VerificationsTable
          customerId={customerId}
          verifications={party.verifications}
          documents={party.documents}
          checks={party.identityChecks ?? []}
          completeHref={
            // adviser-portal-due-diligence-identity-checks "Found while writing": a link may be completed while the record
            // is submitted; a former party has no action.
            former
              ? undefined
              : (item) => dueDiligenceRoute(customerId, `/verifications/${item.id}/link${partyParam ? `?party=${partyParam}` : ""}`)
          }
          receiptHref={
            // adviser-portal-due-diligence-reliance: the records may be requested and received while the record is
            // submitted, since each adds a fact and changes no cover (R20); a former party has no action.
            former
              ? undefined
              : (item) => dueDiligenceRoute(customerId, `/verifications/${item.id}/records${partyParam ? `?party=${partyParam}` : ""}`)
          }
          action={
            closed
              ? undefined
              : (item) =>
                  item.withdrawn ? null : (
                    <Button type="button" variant="outline" size="sm" onClick={() => setWithdrawing(item)}>
                      Withdraw
                    </Button>
                  )
          }
        />
      </Section>
      {/* adviser-portal-due-diligence-identity-checks IC1: a third table of the evidence of a person; an entity has none. */}
      {isEntity ? null : (
        <IdentityChecksSection customerId={customerId} record={record} party={party} provider={provider} forParty={forParty} former={former} />
      )}
    </div>
  );
}


/**
 * The button of a table of documents, which opens the form for its group; at the limit of 20 documents of both groups
 * together (due-diligence-enhanced R21), its sentence in the place of the button.
 */
function RecordDocument({
  customerId,
  documents,
  group,
  partyId,
}: {
  customerId: string;
  documents: IdentityDocument[];
  group: DocumentGroup;
  partyId?: string;
}) {
  if (documents.length >= 20) {
    return <span className="text-sm text-muted-foreground">A party holds at most 20 documents.</span>;
  }
  return (
    <Link
      to={dueDiligenceRoute(customerId, `/documents/new?group=${group}${partyId ? `&party=${partyId}` : ""}`)}
      className={cn(buttonVariants({ variant: "outline", size: "sm" }))}
    >
      {group === "identity"
        ? "Record an identity document"
        : group === "entity"
          ? "Record an entity document"
          : "Record a supporting document"}
    </Link>
  );
}

/** The type as a link to the page of the document, with its description under it. */
function DocumentCell({ customerId, document }: { customerId: string; document: IdentityDocument }) {
  return (
    <TableCell>
      <Link to={documentRoute(customerId, document.id)} className={recordLinkClass}>
        {documentTypeLabel(document.type)}
      </Link>
      {document.description ? <span className="block text-xs text-muted-foreground">{document.description}</span> : null}
    </TableCell>
  );
}

/** adviser-portal-due-diligence-enhanced "Evidence": a supporting document has no number, expiry or same number. */
function SupportingDocumentsTable({
  customerId,
  documents,
  empty = "No supporting document.",
}: {
  customerId: string;
  documents: IdentityDocument[];
  empty?: string;
}) {
  if (documents.length === 0) {
    return <Muted>{empty}</Muted>;
  }
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table>
          <TableHeader>
            <TableRow>
              <TableHead>Document</TableHead>
              <TableHead>Issued by</TableHead>
              <TableHead>Issued</TableHead>
              <TableHead>Copies</TableHead>
              <TableHead>In evidence</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {documents.map((document) => (
              <TableRow key={document.id}>
                <DocumentCell customerId={customerId} document={document} />
                <TableCell>{document.issuingCountryName}</TableCell>
                <TableCell>{document.issueDate}</TableCell>
                <TableCell>{document.copies.length}</TableCell>
                <TableCell>{document.inEvidence ? "Yes" : null}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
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
                <DocumentCell customerId={customerId} document={document} />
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
