import { useState } from "react";
import { recordLinkClass } from "@/components/portal";

/** A link that saves a file, and says beside itself when the server does not send it (customer-portal C100). */
export function DownloadLink({ name, download }: { name: string; download: () => Promise<boolean> }) {
  const [unavailable, setUnavailable] = useState(false);

  return (
    <p className="text-xs">
      <button type="button" className={recordLinkClass} onClick={() => void download().then((ok) => setUnavailable(!ok))}>
        {name}
      </button>
      {unavailable ? <span className="text-muted-foreground">{" Download not available."}</span> : null}
    </p>
  );
}
