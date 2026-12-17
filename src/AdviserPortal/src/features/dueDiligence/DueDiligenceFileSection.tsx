import { useId, useState } from "react";
import { useAppDispatch, useAppSelector } from "@/app/hooks";
import { Muted, Section, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { useGetEvidenceQuery } from "@/features/dueDiligence/dueDiligenceApi";
import { dueDiligenceFileName, makeDueDiligenceFile, saveThroughBrowser } from "@/features/dueDiligence/documentFiles";
import { FieldMessages } from "@/features/dueDiligence/problems";
import { useGetFileExportsQuery, type FileExport } from "@/features/dueDiligence/relationshipApi";
import { holdsCompliancePermissions } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";
import { api } from "@/shared/api/api";

type Outcome =
  | { state: "idle" }
  | { state: "making" }
  | { state: "made" }
  | { state: "refused"; fields: Record<string, string[]>; failure: string | null; detail: string | null };

/**
 * adviser-portal-due-diligence-file "Make the file": a reason and the choice of copies. The file is made in the request
 * and saved through the browser; the page shows none of it (point 3). Each making is recorded by the server with the
 * reason, so the list of files made is read again when the dialog closes.
 */
function MakeFileDialog({ customerId, uploadEnabled, onClose }: { customerId: string; uploadEnabled: boolean; onClose: () => void }) {
  const id = useId();
  const [reason, setReason] = useState("");
  const [copies, setCopies] = useState(false);
  const [outcome, setOutcome] = useState<Outcome>({ state: "idle" });
  const making = outcome.state === "making";

  async function make() {
    setOutcome({ state: "making" });
    const answer = await makeDueDiligenceFile(customerId, { copies: uploadEnabled && copies, reason: reason.trim() });
    if (answer.ok) {
      saveThroughBrowser(answer.value.bytes, answer.value.contentType, dueDiligenceFileName(customerId, answer.value.contentType));
      setOutcome({ state: "made" });
      return;
    }
    const errors = answer.errors ?? {};
    const known = ["Reason", "Copies"];
    const fields = Object.fromEntries(Object.entries(errors).filter(([key]) => known.includes(key)));
    const failure = Object.keys(fields).length > 0 ? null : "The file was not made.";
    setOutcome({ state: "refused", fields, failure, detail: failure ? (answer.detail ?? null) : null });
  }

  const fields = outcome.state === "refused" ? outcome.fields : {};
  return (
    <Dialog open onOpenChange={(next) => (next || making ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>Make the file</DialogTitle>
          <DialogDescription>
            The file holds everything your firm holds about this customer for due diligence: every submission, rating, hit, review, restriction and alert.
            It holds no suspicion record and no full document number.
          </DialogDescription>
        </DialogHeader>
        {outcome.state === "made" ? (
          <p className="text-sm">
            The file was made. It is in your browser's downloads. It is now outside the platform: keep it and hand it on as your firm's rules say.
          </p>
        ) : (
          <>
            <div className="flex flex-col gap-1">
              <TextField id={`${id}-reason`} width="long" label="Reason" maxLength={500} value={reason} onChange={(event) => setReason(event.target.value)} />
              <p className="text-xs text-muted-foreground">For whom the file is made, or why.</p>
              <FieldMessages messages={fields.Reason} />
            </div>
            {uploadEnabled ? (
              <div className="flex flex-col gap-1">
                <div className="flex items-center gap-2 text-sm">
                  <input
                    id={`${id}-copies`}
                    type="checkbox"
                    className="size-4 accent-primary"
                    checked={copies}
                    onChange={(event) => setCopies(event.target.checked)}
                  />
                  <label htmlFor={`${id}-copies`}>With the copies of the documents</label>
                </div>
                {copies ? (
                  <p className="text-xs text-muted-foreground">
                    The file is then an archive with each copy beside it. Putting a copy in is recorded as a read of that copy, with your name.
                  </p>
                ) : null}
              </div>
            ) : (
              <p className="text-sm text-muted-foreground">This site holds no copies of documents.</p>
            )}
            <FieldMessages messages={fields.Copies} />
            <p className="text-xs text-muted-foreground">The platform keeps no file. It records that you made one, when and why.</p>
            {outcome.state === "refused" && outcome.failure ? (
              <div className="text-sm text-destructive">
                <p>{outcome.failure}</p>
                {outcome.detail ? <p>{outcome.detail}</p> : null}
              </div>
            ) : null}
            {making ? <p className="text-sm">Making the file…</p> : null}
          </>
        )}
        <DialogFooter>
          {outcome.state === "made" ? (
            <Button onClick={onClose}>Done</Button>
          ) : (
            <>
              <Button variant="outline" onClick={onClose} disabled={making}>
                Cancel
              </Button>
              <Button onClick={() => void make()} disabled={making}>
                Make the file
              </Button>
            </>
          )}
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

function CopiesCell({ row }: { row: FileExport }) {
  if (!row.copies) {
    return <>Without copies</>;
  }
  return (
    <>
      <span className="block">{`${row.copiesIncluded} copies`}</span>
      {row.copiesMissing > 0 ? <span className="block text-xs text-muted-foreground">{`${row.copiesMissing} could not be read`}</span> : null}
    </>
  );
}

/**
 * adviser-portal-due-diligence-file "Files made": newest first, a row of a reliance file too, since the read returns
 * both forms (point 6).
 */
function FilesMade({ customerId }: { customerId: string }) {
  const [page, setPage] = useState(1);
  const rows = useGetFileExportsQuery({ customerId, page }, { refetchOnMountOrArgChange: true });
  if (!rows.data) {
    return rows.isError ? <Muted>The files made could not be read.</Muted> : <Muted>Loading…</Muted>;
  }
  if (rows.data.items.length === 0) {
    return <Muted>No file was made for this customer.</Muted>;
  }
  return (
    <>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Made</TableHead>
                <TableHead>File</TableHead>
                <TableHead>Reason</TableHead>
                <TableHead>Copies</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {rows.data.items.map((row) => (
                <TableRow key={row.id}>
                  <TableCell>
                    <span className="block">{formatInstant(row.madeAt)}</span>
                    <span className="block text-xs text-muted-foreground">{row.madeBy.name}</span>
                  </TableCell>
                  <TableCell className="min-w-48 whitespace-normal">
                    {row.form === "Reliance" ? (
                      <>
                        <span className="block">{`For another firm: ${row.arrangement?.firmName ?? ""}`}</span>
                        {row.requestedOn ? <span className="block text-xs text-muted-foreground">{`asked for on ${row.requestedOn}`}</span> : null}
                      </>
                    ) : row.form === "Whole" ? (
                      "The whole file"
                    ) : (
                      row.form
                    )}
                  </TableCell>
                  <TableCell className="min-w-48 max-w-md whitespace-normal break-words">{row.reason}</TableCell>
                  <TableCell className="min-w-40 whitespace-normal">
                    <CopiesCell row={row} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <Pager page={page} pageSize={20} totalCount={rows.data.totalCount} onPage={setPage} />
    </>
  );
}

/**
 * adviser-portal-due-diligence-file "The due diligence file": for a holder of the set of permissions
 * (`compliancePermissions`), whatever the role (KY15 R24). Every other caller sees no section and sends no call of it (DF6).
 */
export function DueDiligenceFileSection({ customerId }: { customerId: string }) {
  const me = useAppSelector((state) => state.session.currentUser);
  const dispatch = useAppDispatch();
  const evidence = useGetEvidenceQuery(customerId, { skip: !customerId });
  const [open, setOpen] = useState(false);
  if (!holdsCompliancePermissions(me)) {
    return null;
  }
  return (
    <Section
      title="Due diligence file"
      actions={
        <Button type="button" variant="outline" size="sm" onClick={() => setOpen(true)}>
          Make the file
        </Button>
      }
    >
      <FilesMade customerId={customerId} />
      <p className="text-xs text-muted-foreground">A row says that the platform made a file. It does not say that the file was received.</p>
      {open ? (
        <MakeFileDialog
          customerId={customerId}
          uploadEnabled={evidence.data?.upload.enabled ?? false}
          onClose={() => {
            setOpen(false);
            dispatch(api.util.invalidateTags([{ type: "DueDiligenceFileExport", id: customerId }]));
          }}
        />
      ) : null}
    </Section>
  );
}
