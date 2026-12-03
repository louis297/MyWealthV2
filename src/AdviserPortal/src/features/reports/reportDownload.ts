/** Downloads the PDF of a run that has succeeded. False when the server does not send it ("Download not available."). */
export async function downloadExecution(id: string): Promise<boolean> {
  const response = await fetch(`/api/reports/executions/${id}/download`, { credentials: "include" });
  if (!response.ok) {
    return false;
  }
  const bytes = await response.arrayBuffer();
  const blob = new Blob([bytes], { type: response.headers.get("Content-Type") ?? "application/pdf" });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = "report.pdf";
  document.body.appendChild(link);
  link.click();
  link.remove();
  return true;
}
