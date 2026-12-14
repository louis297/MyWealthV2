import { useEffect, useRef, useState } from "react";
import { Muted } from "@/components/portal";
import { Dialog, DialogContent, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import type { DocumentCopy } from "@/features/dueDiligence/dueDiligenceApi";
import { fetchCopy } from "@/features/dueDiligence/documentFiles";
import { fileKindLabel } from "@/features/dueDiligence/dueDiligenceLabels";

type Shown = { state: "loading" } | { state: "shown"; url: string } | { state: "failed"; message: string };

/**
 * adviser-portal-due-diligence "Viewing a copy" (point 9): the bytes of a copy are fetched for each opening, made into
 * an object URL of the type the evidence read gave, and shown in a dialog with no download control. The URL is
 * revoked and the bytes dropped when the dialog closes and when the page is left.
 */
export function CopyViewer({
  customerId,
  documentId,
  copy,
  onClose,
}: {
  customerId: string;
  documentId: string;
  copy: DocumentCopy;
  onClose: () => void;
}) {
  const [shown, setShown] = useState<Shown>({ state: "loading" });
  const url = useRef<string | null>(null);

  useEffect(() => {
    let live = true;
    void fetchCopy(customerId, documentId, copy.id).then((answer) => {
      if (!live) {
        return;
      }
      if (!answer.ok) {
        setShown({
          state: "failed",
          message:
            answer.code === "document_copy_unavailable"
              ? "This copy is recorded, and its file is missing or damaged. It cannot be shown."
              : (answer.detail ?? "The copy could not be read."),
        });
        return;
      }
      // The type the browser is told is the one the evidence read gave, never one taken from the bytes.
      url.current = URL.createObjectURL(new Blob([answer.value], { type: copy.contentType }));
      setShown({ state: "shown", url: url.current });
    });
    return () => {
      live = false;
      if (url.current) {
        URL.revokeObjectURL(url.current);
        url.current = null;
      }
    };
  }, [customerId, documentId, copy.id, copy.contentType]);

  const title = `Copy, ${fileKindLabel(copy.contentType)}`;
  return (
    <Dialog open onOpenChange={(open) => (open ? undefined : onClose())}>
      <DialogContent className="sm:max-w-4xl">
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
        </DialogHeader>
        {shown.state === "loading" ? <Muted>Loading…</Muted> : null}
        {shown.state === "failed" ? <p className="text-sm text-destructive">{shown.message}</p> : null}
        {shown.state === "shown" && copy.contentType === "application/pdf" ? (
          <iframe title={title} src={shown.url} className="h-[75vh] w-full rounded-md border" />
        ) : null}
        {shown.state === "shown" && copy.contentType !== "application/pdf" ? (
          <img src={shown.url} alt={title} className="max-h-[75vh] w-full object-contain" />
        ) : null}
      </DialogContent>
    </Dialog>
  );
}
