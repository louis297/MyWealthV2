import { DownloadLink } from "@/features/accounts/DownloadLink";
import { downloadExecution } from "@/features/reports/reportDownload";

/** C100: the link of a trade document that was made; nothing for any other status. */
export function TradeDocumentLink({ name, document }: { name: string; document?: { executionId: string; status: string } | null }) {
  if (document?.status !== "Succeeded") {
    return null;
  }

  return <DownloadLink name={name} download={() => downloadExecution(document.executionId)} />;
}
