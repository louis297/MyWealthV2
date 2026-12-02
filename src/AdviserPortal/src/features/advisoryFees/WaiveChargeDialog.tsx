import { useState } from "react";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Textarea } from "@/components/ui/textarea";

/** FA24: the dialog of Waive. The note is required, 1 to 500 characters. */
export function WaiveChargeDialog({
  open,
  amount,
  noteErrors,
  busy,
  onConfirm,
  onClose,
}: {
  open: boolean;
  /** "64.38 NZD": the unpaid amount of the charge the page holds. */
  amount: string;
  /** A 400 at `Note` (FA25). */
  noteErrors: string[];
  busy: boolean;
  onConfirm: (note: string) => void;
  onClose: () => void;
}) {
  const [note, setNote] = useState("");
  const [missing, setMissing] = useState(false);

  function close() {
    setNote("");
    setMissing(false);
    onClose();
  }

  function confirm() {
    const trimmed = note.trim();
    if (trimmed.length === 0) {
      setMissing(true);
      return;
    }
    onConfirm(trimmed);
  }

  return (
    <Dialog open={open} onOpenChange={(next) => (next ? undefined : close())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{`Waive ${amount}?`}</DialogTitle>
          <DialogDescription>
            The firm gives this amount up. No transaction is written, and a waiver cannot be undone.
          </DialogDescription>
        </DialogHeader>
        <div className="flex flex-col gap-2">
          <label htmlFor="waive-note" className="text-sm font-medium">
            Why is it waived?
          </label>
          <Textarea
            id="waive-note"
            value={note}
            maxLength={500}
            aria-invalid={missing || noteErrors.length > 0}
            onChange={(event) => {
              setNote(event.target.value);
              setMissing(false);
            }}
          />
          {missing ? <p className="text-sm text-destructive">Enter a note.</p> : null}
          {noteErrors.map((message) => (
            <p key={message} className="text-sm text-destructive">
              {message}
            </p>
          ))}
        </div>
        <DialogFooter>
          <Button variant="outline" onClick={close} disabled={busy}>
            Cancel
          </Button>
          <Button onClick={confirm} disabled={busy}>
            Confirm
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
