import { useId, useState } from "react";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Textarea } from "@/components/ui/textarea";
import { FieldMessages } from "@/features/dueDiligence/problems";

/**
 * adviser-portal-due-diligence-screening "The actions on a hit": a dialog with a note, required or not, the sentences
 * of the action, and the messages the server gave for the note. The note is held here and nowhere else (SC19).
 */
export function NoteDialog({
  open,
  title,
  hint,
  sentences,
  required,
  confirmLabel,
  busy,
  noteMessages,
  onConfirm,
  onClose,
}: {
  open: boolean;
  title: string;
  /** What the note is for, under its label. */
  hint?: string;
  sentences: string[];
  required: boolean;
  confirmLabel: string;
  busy?: boolean;
  noteMessages?: string[];
  onConfirm: (note: string | null) => void;
  onClose: () => void;
}) {
  const id = useId();
  const [text, setText] = useState("");
  const [missing, setMissing] = useState(false);

  function close() {
    setText("");
    setMissing(false);
    onClose();
  }

  function confirm() {
    const trimmed = text.trim();
    if (required && trimmed.length === 0) {
      setMissing(true);
      return;
    }
    onConfirm(trimmed.length === 0 ? null : trimmed);
  }

  return (
    <Dialog open={open} onOpenChange={(next) => (next ? undefined : close())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          {sentences.map((sentence) => (
            <DialogDescription key={sentence}>{sentence}</DialogDescription>
          ))}
        </DialogHeader>
        <div className="flex flex-col gap-2">
          <label htmlFor={id} className="text-sm font-medium">
            {required ? "Note" : "Note (optional)"}
          </label>
          {hint ? <p className="text-xs text-muted-foreground">{hint}</p> : null}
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
          <Button variant="outline" onClick={close} disabled={busy}>
            Cancel
          </Button>
          <Button onClick={confirm} disabled={busy}>
            {confirmLabel}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
