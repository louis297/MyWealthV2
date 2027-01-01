/** Downloads the PDF of an execution that has succeeded. False when the server does not send it. */
export function downloadExecution(id: string): Promise<boolean> {
  return download(`/reports/executions/${id}/download`, "report.pdf");
}

/** customer-portal-advice C125: the PDF of one of the customer's own advice records. */
export function downloadAdviceDocument(recordId: string): Promise<boolean> {
  return download(`/users/me/advice-records/${recordId}/document`, `advice-${recordId.slice(0, 8)}.pdf`);
}

/** customer-portal-fund-tax C157: the released fund update of a quarter, under the name that the server gives it (fund-update R43):
 * the BFF does not pass the name on. A replacement has the address of the document before it, so the browser keeps neither. */
export function downloadFundUpdate({ managedFundId, symbol }: { managedFundId: string; symbol: string }, quarterEnd: string): Promise<boolean> {
  return download(
    `/dealing-funds/${managedFundId}/fund-updates/${quarterEnd}/download`,
    `fund-update-${symbol.replace(/[^A-Za-z0-9]/g, "")}-${quarterEnd}.pdf`,
    "no-store",
  );
}

async function download(path: string, name: string, cache?: RequestCache): Promise<boolean> {
  const response = await fetch(`/api${path}`, { credentials: "include", cache }).catch(() => null);
  if (!response?.ok) {
    return false;
  }
  const bytes = await response.arrayBuffer();
  const blob = new Blob([bytes], { type: response.headers.get("Content-Type") ?? "application/pdf" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = name;
  document.body.appendChild(link);
  link.click();
  link.remove();
  URL.revokeObjectURL(url);
  return true;
}

/** C7, C100: a report a person asks for. One made by an event only (the Trade Confirmation) is found on the trade. */
export function runsByPerson(item: { allowedTriggers: string[] }): boolean {
  return item.allowedTriggers.includes("manual") || item.allowedTriggers.includes("scheduled");
}
