import { dueDiligencePath, type IdentityDocument } from "@/features/dueDiligence/dueDiligenceApi";

// adviser-portal-due-diligence "What stays in the browser" DB2: a full document number and the bytes of a copy are
// not held by the portal's cache of reads. Each is fetched by a call of its own here, held in the state of the
// component that shows it, and dropped when that component goes. Neither call is ever sent when a page opens: each
// is recorded by the server with the person's name.

/** The outcome of a call of this file: what it answered, or the status and problem `code` of a refusal. */
export type FileCall<T> = { ok: true; value: T } | { ok: false; status: number; code?: string; detail?: string };

async function refusal(response: Response): Promise<FileCall<never>> {
  try {
    const body = (await response.json()) as { code?: string; detail?: string; errors?: Record<string, string[]> };
    const detail = body.detail ?? Object.values(body.errors ?? {}).flat()[0];
    return { ok: false, status: response.status, code: body.code, detail };
  } catch {
    return { ok: false, status: response.status };
  }
}

/** `GET …/documents/{documentId}`: the document with its full number (due-diligence-evidence R32). */
export async function fetchFullDocument(customerId: string, documentId: string): Promise<FileCall<IdentityDocument>> {
  const response = await fetch(`/api${dueDiligencePath(customerId)}/documents/${documentId}`, {
    credentials: "include",
    cache: "no-store",
    headers: { Accept: "application/json" },
  });
  if (!response.ok) {
    return refusal(response);
  }
  return { ok: true, value: (await response.json()) as IdentityDocument };
}
