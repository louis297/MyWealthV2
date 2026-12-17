import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, Messages, Muted, recordLinkClass, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  useGetDocumentReadsQuery,
  useGetEvidenceQuery,
  useRemoveCopyMutation,
  useRemoveDocumentMutation,
  type DocumentCopy,
  type IdentityDocument,
} from "@/features/dueDiligence/dueDiligenceApi";
import { CopyUpload } from "@/features/dueDiligence/CopyUpload";
import { CopyViewer } from "@/features/dueDiligence/CopyViewer";
import { fetchFullDocument } from "@/features/dueDiligence/documentFiles";
import { documentTypeLabel, fileKindLabel } from "@/features/dueDiligence/dueDiligenceLabels";
import { AttentionText, dueDiligenceRoute } from "@/features/dueDiligence/dueDiligenceParts";
import { problemsOf } from "@/features/dueDiligence/problems";
import { readsWholeFirm } from "@/features/session/roles";
import { problemCode } from "@/shared/api/problem";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/** The size of a file: "2.4 MB", "840 KB". A megabyte is 1,048,576 bytes, as the limit of an upload is. */
export function fileSize(bytes: number): string {
  if (bytes >= 1048576) {
    return `${(bytes / 1048576).toFixed(1)} MB`;
  }
  if (bytes >= 1024) {
    return `${Math.round(bytes / 1024)} KB`;
  }
  return `${bytes} bytes`;
}

/**
 * adviser-portal-due-diligence "An identity document", "The page": the document from the evidence read. Opening it
 * records nothing: the full number and a copy are fetched only when asked for (point 10).
 */
export function IdentityDocumentPage() {
  const { id = "", documentId = "" } = useParams();
  const me = useAppSelector((state) => state.session.currentUser);
  // KY15 R24, the spec of the role ComplianceOfficer: "Who read this" is for the callers who read the whole firm.
  const isTenantAdmin = readsWholeFirm(me?.role);
  const navigate = useNavigate();
  const evidence = useGetEvidenceQuery(id, { skip: !id, refetchOnMountOrArgChange: true });
  const [removeDocument] = useRemoveDocumentMutation();
  const [removeCopy] = useRemoveCopyMutation();
  const [messages, setMessages] = useState<string[]>([]);
  const [viewing, setViewing] = useState<DocumentCopy | null>(null);

  if (evidence.isError) {
    return <Muted>The evidence could not be read.</Muted>;
  }
  if (!evidence.data) {
    return <Muted>Loading…</Muted>;
  }
  const document = evidence.data.parties.flatMap((party) => party.documents).find((item) => item.id === documentId);
  if (!document) {
    return <Muted>Not found</Muted>;
  }

  const supporting = document.group === "Supporting";
  // adviser-portal-due-diligence-identity-checks IC15: a check that waits holds the removal of the document it names (R26).
  const checkWaits = evidence.data.parties
    .flatMap((party) => party.identityChecks ?? [])
    .some((check) => check.status === "Pending" && check.document?.id === document.id);

  async function remove(action: () => Promise<unknown>, after?: () => void) {
    setMessages([]);
    try {
      await action();
      after?.();
    } catch (error: unknown) {
      if (problemCode(error) === "document_in_evidence") {
        void evidence.refetch();
      }
      setMessages(problemsOf(error).general);
    }
  }

  function onRemoveDocument() {
    if (!window.confirm("The document and its copies are removed. This cannot be undone.")) {
      return;
    }
    void remove(
      () => removeDocument({ customerId: id, documentId }).unwrap(),
      () => void navigate(dueDiligenceRoute(id)),
    );
  }

  function onRemoveCopy(copy: DocumentCopy) {
    if (!window.confirm("Remove this copy?")) {
      return;
    }
    void remove(() => removeCopy({ customerId: id, documentId, fileId: copy.id }).unwrap());
  }

  return (
    <div className="flex flex-col gap-6">
      <Messages messages={messages} />
      <Section
        title={documentTypeLabel(document.type)}
        actions={
          document.inEvidence ? null : checkWaits ? (
            <span className="text-sm text-muted-foreground">An identity check of this document waits for its answer. Cancel the check first.</span>
          ) : (
            <Button type="button" variant="destructive" size="sm" onClick={onRemoveDocument}>
              Remove document
            </Button>
          )
        }
      >
        <Card>
          <CardContent className="flex flex-col gap-4">
            <DetailGrid>
              <DetailItem label="Description">{document.description ?? "None"}</DetailItem>
              <DetailItem label="Issued by">{document.issuingCountryName ?? "None"}</DetailItem>
              {/* adviser-portal-due-diligence-enhanced ED11: a supporting document takes no number. */}
              {supporting ? null : (
                <DetailItem label="Number">
                  <DocumentNumber customerId={id} document={document} />
                </DetailItem>
              )}
              <DetailItem label="Issue date">{document.issueDate ?? "None"}</DetailItem>
              <DetailItem label="Expiry date">
                {document.expiryDate ? `${document.expiryDate}${document.expired ? " (expired)" : ""}` : "None"}
              </DetailItem>
              <DetailItem label="Certification">
                {document.certification
                  ? `Certified by ${document.certification.certifierName}, ${document.certification.capacity}, on ${document.certification.certifiedOn}`
                  : "None"}
              </DetailItem>
            </DetailGrid>
            <p className="text-xs text-muted-foreground">
              Recorded by {document.recordedBy.name} on {formatInstant(document.recordedAt)}
            </p>
            {document.inEvidence ? <p className="text-sm">A verification rests on this document.</p> : null}
            {supporting ? null : <SameNumber document={document} />}
            {document.inEvidence ? (
              <p className="text-sm text-muted-foreground">A verification rests on this document, so it and its copies stay.</p>
            ) : null}
          </CardContent>
        </Card>
      </Section>
      <Section title="Copies">
        {document.copies.length === 0 ? <Muted>No copy added.</Muted> : null}
        {document.copies.length > 0 ? (
          <p className="text-xs text-muted-foreground">Opening a copy is recorded with your name.</p>
        ) : null}
        <ul className="flex flex-col gap-2">
          {document.copies.map((copy) => (
            <li key={copy.id} className="flex flex-wrap items-center gap-3 text-sm">
              <span>{fileKindLabel(copy.contentType)}</span>
              <span className="text-muted-foreground">{fileSize(copy.sizeBytes)}</span>
              <span className="text-muted-foreground">
                Added by {copy.uploadedBy.name} on {formatInstant(copy.uploadedAt)}
              </span>
              <Button type="button" variant="outline" size="sm" onClick={() => setViewing(copy)}>
                Open
              </Button>
              {document.inEvidence ? null : (
                <Button type="button" variant="outline" size="sm" onClick={() => onRemoveCopy(copy)}>
                  Remove
                </Button>
              )}
            </li>
          ))}
        </ul>
        {!evidence.data.upload.enabled ? (
          <p className="text-sm text-muted-foreground">
            This site does not take copies of documents. Record the document here and keep the copy in your firm's own files.
          </p>
        ) : document.copies.length < 10 ? (
          <CopyUpload
            customerId={id}
            documentId={document.id}
            upload={evidence.data.upload}
            onStored={() => void evidence.refetch()}
          />
        ) : null}
        {viewing ? (
          <CopyViewer customerId={id} documentId={document.id} copy={viewing} onClose={() => setViewing(null)} />
        ) : null}
      </Section>
      {isTenantAdmin ? <DocumentReads customerId={id} document={document} /> : null}
    </div>
  );
}

/** The number, masked as sent; "Show number" fetches the full one for each press, and holds it here only. */
function DocumentNumber({ customerId, document }: { customerId: string; document: IdentityDocument }) {
  const [full, setFull] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [failed, setFailed] = useState(false);

  if (document.number === null) {
    return <>None</>;
  }

  async function show() {
    setBusy(true);
    setFailed(false);
    const answer = await fetchFullDocument(customerId, document.id);
    setBusy(false);
    if (answer.ok) {
      setFull(answer.value.number);
    } else {
      setFailed(true);
    }
  }

  return (
    <span className="flex flex-wrap items-center gap-2">
      <span>{full ?? document.number}</span>
      {full === null ? (
        <>
          <Button type="button" variant="outline" size="xs" disabled={busy} onClick={() => void show()}>
            Show number
          </Button>
          <span className="text-xs text-muted-foreground">Showing the number is recorded with your name.</span>
        </>
      ) : (
        <Button type="button" variant="outline" size="xs" onClick={() => setFull(null)}>
          Hide
        </Button>
      )}
      {failed ? <span className="text-xs text-destructive">The number could not be read.</span> : null}
    </span>
  );
}

/** due-diligence-evidence R30: the same number under another Customer of the firm. Nothing is refused by it. */
function SameNumber({ document }: { document: IdentityDocument }) {
  return (
    <>
      {document.sameNumber.customers.map((other) => (
        <p key={other.id} className="text-sm">
          <AttentionText>
            The same document number is recorded for{" "}
            <Link to={dueDiligenceRoute(other.id)} className={recordLinkClass}>
              {other.name}
            </Link>
            .
          </AttentionText>
        </p>
      ))}
      {document.sameNumber.elsewhere ? (
        <p className="text-sm">
          <AttentionText>The same document number is recorded for another customer of the firm.</AttentionText>
        </p>
      ) : null}
    </>
  );
}

/** "Who read this", for a TenantAdmin: the recorded reads of the full number and of a copy, newest first. */
function DocumentReads({ customerId, document }: { customerId: string; document: IdentityDocument }) {
  const [page, setPage] = useState(1);
  const reads = useGetDocumentReadsQuery(
    { customerId, documentId: document.id, page },
    { refetchOnMountOrArgChange: true },
  );

  function what(kind: string, fileId: string | null) {
    if (kind === "Number") {
      return "The number";
    }
    const copy = document.copies.find((item) => item.id === fileId);
    return copy ? `A copy, ${fileKindLabel(copy.contentType)}` : "A copy";
  }

  return (
    <Section title="Who read this">
      {reads.data && reads.data.items.length === 0 ? <Muted>Nobody has read the number or a copy.</Muted> : null}
      {reads.data && reads.data.items.length > 0 ? (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>When</TableHead>
                    <TableHead>Who</TableHead>
                    <TableHead>What</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {reads.data.items.map((read, index) => (
                    <TableRow key={`${read.readAt}-${index}`}>
                      <TableCell>{formatInstant(read.readAt)}</TableCell>
                      <TableCell>{read.readBy.name}</TableCell>
                      <TableCell>{what(read.kind, read.fileId)}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          <Pager page={page} pageSize={20} totalCount={reads.data.totalCount} onPage={setPage} />
        </>
      ) : null}
    </Section>
  );
}
