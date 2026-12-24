import { useId, useState } from "react";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Textarea } from "@/components/ui/textarea";
import { FieldMessages } from "@/features/dueDiligence/problems";

/**
 * adviser-portal-due-diligence point 6: Decline, Return, Restrict, Lift and Withdraw are one required text each, in a
 * dialog. The text is held here and nowhere else.
 */
export function TextDialog({
  open,
  title,
  label,
  sentence,
  details = [],
  confirmLabel,
  busy,
  messages = [],
  onConfirm,
  onClose,
}: {
  open: boolean;
  title: string;
  /** "Note" or "Reason". */
  label: string;
  sentence?: string;
  /** More sentences under the first, each a paragraph of its own: what the action leads to. */
  details?: string[];
  confirmLabel: string;
  busy?: boolean;
  /** Why the last call was refused, for a dialog that stays open until it succeeds. */
  messages?: string[];
  onConfirm: (text: string) => void;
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
          <DialogTitle>{title}</DialogTitle>
          {sentence ? <DialogDescription>{sentence}</DialogDescription> : null}
          {details.map((detail) => (
            <p key={detail} className="text-xs/relaxed text-muted-foreground">
              {detail}
            </p>
          ))}
        </DialogHeader>
        <div className="flex flex-col gap-2">
          <label htmlFor={id} className="text-sm font-medium">
            {label}
          </label>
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
          {missing ? <p className="text-sm text-destructive">Enter a {label.toLowerCase()}.</p> : null}
          <FieldMessages messages={messages} />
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
