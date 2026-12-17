import { useId, useState } from "react";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Textarea } from "@/components/ui/textarea";
import { FieldMessages } from "@/features/dueDiligence/problems";
import type { ReviewReason } from "@/features/review/reviewApi";
import { reasonWords } from "@/features/review/reviewLabels";

/**
 * adviser-portal-due-diligence-review "No update needed": the ticked reasons in words, a required note and the
 * statement the person makes (R25, R28). One person decides (R26), so the dialog says nothing of a second person.
 * The note is held here and nowhere else (RV15).
 */
export function NoUpdateDialog({
  reasons,
  busy,
  noteMessages,
  reasonsMessages,
  onConfirm,
  onClose,
}: {
  reasons: ReviewReason[];
  busy?: boolean;
  noteMessages?: string[];
  reasonsMessages?: string[];
  onConfirm: (note: string) => void;
  onClose: () => void;
}) {
  const id = useId();
  const [text, setText] = useState("");
  const [missing, setMissing] = useState(false);

  function confirm() {
    const trimmed = text.trim();
    if (trimmed.length === 0) {
      setMissing(true);
      return;
    }
    onConfirm(trimmed);
  }

  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>No update needed</DialogTitle>
          <DialogDescription>
            You are stating that you reviewed what the firm holds about this customer and that nothing needs to be
            updated. This sets no rating and verifies nothing. If something must change, change the record instead.
          </DialogDescription>
        </DialogHeader>
        <div className="flex flex-col gap-1 text-sm">
          <p className="font-medium">The reasons it closes</p>
          <ul className="list-disc pl-5">
            {reasons.map((reason) => (
              <li key={reason.id} className="break-words">
                {reasonWords(reason)}
              </li>
            ))}
          </ul>
          <FieldMessages messages={reasonsMessages} />
        </div>
        <div className="flex flex-col gap-2">
          <label htmlFor={id} className="text-sm font-medium">
            Note
          </label>
          <p className="text-xs text-muted-foreground">What you looked at and why nothing changes.</p>
          <Textarea
            id={id}
            value={text}
            maxLength={1000}
            aria-invalid={missing}
            onChange={(event) => {
              setText(event.target.value);
              setMissing(false);
            }}
          />
          {missing ? <p className="text-sm text-destructive">Enter a note.</p> : null}
          <FieldMessages messages={noteMessages} />
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={onClose} disabled={busy}>
            Cancel
          </Button>
          <Button onClick={confirm} disabled={busy}>
            No update needed
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
