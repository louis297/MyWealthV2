import { useState } from "react";
import { recordLinkClass } from "@/components/portal";
import { downloadExecution } from "@/features/reports/reportDownload";
import type { TradeDocument } from "@/features/reports/reportsApi";
import { waitsClass } from "@/features/managedFunds/fundText";

/**
 * adviser-portal-fund-dealing UD17: the Unit Confirmation of a deal. With none, nothing is said: the portal cannot tell a report
 * that is not granted from one that is not started.
 */
export function UnitConfirmation({ document }: { document: TradeDocument | null | undefined }) {
  const [failed, setFailed] = useState(false);
  if (!document) {
    return null;
  }
  if (document.status === "Failed") {
    return <p className={`text-sm ${waitsClass}`}>The unit confirmation could not be made.</p>;
  }
  if (document.status !== "Succeeded") {
    return <p className="text-muted-foreground text-sm">The unit confirmation is being made.</p>;
  }
  return (
    <div className="flex flex-col gap-1 text-sm">
      <button
        type="button"
        className={`${recordLinkClass} self-start text-left`}
        onClick={() => void downloadExecution(document.executionId).then((done) => setFailed(!done))}
      >
        Unit confirmation
      </button>
      {failed ? <p>Download not available.</p> : null}
    </div>
  );
}
