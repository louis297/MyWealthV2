import { useState } from "react";
import { recordLinkClass } from "@/components/portal";
import { downloadExecution } from "@/features/reports/reportDownload";

/** C100: the link of a trade document that was made; nothing for any other status. */
export function TradeDocumentLink({ name, document }: { name: string; document?: { executionId: string; status: string } | null }) {
  const [unavailable, setUnavailable] = useState(false);
  if (document?.status !== "Succeeded") {
    return null;
  }

  return (
    <p className="text-xs">
      <button
        type="button"
        className={recordLinkClass}
        onClick={() => void downloadExecution(document.executionId).then((ok) => setUnavailable(!ok))}
      >
        {name}
      </button>
      {unavailable ? <span className="text-muted-foreground">{" Download not available."}</span> : null}
    </p>
  );
}
