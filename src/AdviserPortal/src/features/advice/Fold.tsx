import { type ReactNode, useState } from "react";
import { Button } from "@/components/ui/button";

/** Something long that a reader opens: a button, and what is under it only while it is open. */
export function Fold({ label, children, onOpen }: { label: string; children: ReactNode; onOpen?: () => void }) {
  const [open, setOpen] = useState(false);
  return (
    <div className="flex flex-col gap-3">
      <div>
        <Button
          type="button"
          variant="outline"
          size="sm"
          aria-expanded={open}
          onClick={() => {
            if (!open) {
              onOpen?.();
            }
            setOpen(!open);
          }}
        >
          {label}
        </Button>
      </div>
      {open ? children : null}
    </div>
  );
}
