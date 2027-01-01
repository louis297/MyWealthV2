import { useState } from "react";
import { saveThroughBrowser } from "@/features/dueDiligence/documentFiles";
import { downloadExecution } from "@/features/reports/reportDownload";

/**
 * The name that fund-update R43 gives the file. The BFF's proxy passes no `Content-Disposition`, so the portal sets it. A Closed fund
 * is not in the read that gives the symbol, and its file goes without one.
 */
export function releasedFileName(symbol: string | null, quarterEnd: string): string {
  return ["fund-update", ...(symbol === null ? [] : [symbol.replace(/[^A-Za-z0-9]/g, "")]), quarterEnd].join("-") + ".pdf";
}

export type ReleasedFund = { managedFundId: string; symbol: string | null };

/**
 * adviser-portal-fund-update UP7: saves the released fund update of a quarter end, for every role by the route under `/dealing-funds`.
 * False when the server does not send it. A replacement has the same address as the document before it, so the browser keeps none.
 */
async function downloadReleased({ managedFundId, symbol }: ReleasedFund, quarterEnd: string): Promise<boolean> {
  const response = await fetch(`/api/dealing-funds/${managedFundId}/fund-updates/${quarterEnd}/download`, {
    credentials: "include",
    cache: "no-store",
  }).catch(() => null);
  if (!response?.ok) {
    return false;
  }
  saveThroughBrowser(await response.arrayBuffer(), "application/pdf", releasedFileName(symbol, quarterEnd));
  return true;
}

/** The download of a page and whether the last one was refused, after which `onRefused` reads again what the page lists. */
export function useReleasedDownload(onRefused?: () => void) {
  const [refused, setRefused] = useState(false);

  async function download(fund: ReleasedFund, quarterEnd: string) {
    setRefused(false);
    if (!(await downloadReleased(fund, quarterEnd))) {
      setRefused(true);
      onRefused?.();
    }
  }

  return { refused, download };
}

/** The download of any document of a fund, released or not, by its execution: for a TenantAdmin. */
export function useDocumentDownload() {
  const [refused, setRefused] = useState(false);

  async function download(executionId: string) {
    setRefused(false);
    setRefused(!(await downloadExecution(executionId)));
  }

  return { refused, download };
}

export const notAvailable = "Download not available.";
