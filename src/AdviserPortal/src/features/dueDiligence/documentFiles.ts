import { dueDiligencePath, type IdentityDocument } from "@/features/dueDiligence/dueDiligenceApi";

// adviser-portal-due-diligence "What stays in the browser" DB2: a full document number and the bytes of a copy are
// not held by the portal's cache of reads. Each is fetched by a call of its own here, held in the state of the
// component that shows it, and dropped when that component goes. Neither call is ever sent when a page opens: each
// is recorded by the server with the person's name.

/** The outcome of a call of this file: what it answered, or the status and problem `code` of a refusal. */
export type FileCall<T> =
  | { ok: true; value: T }
  | { ok: false; status: number; code?: string; detail?: string; errorKeys: string[] };

async function refusal(response: Response): Promise<FileCall<never>> {
  try {
    const body = (await response.json()) as { code?: string; detail?: string; errors?: Record<string, string[]> };
    const detail = body.detail ?? Object.values(body.errors ?? {}).flat()[0];
    return { ok: false, status: response.status, code: body.code, detail, errorKeys: Object.keys(body.errors ?? {}) };
  } catch {
    return { ok: false, status: response.status, errorKeys: [] };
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

/**
 * `POST …/documents/{documentId}/files`: one file, its bytes as the body and its type as `Content-Type` (due-diligence-
 * evidence R16, R17). It is not a form and carries no file name.
 */
export async function uploadCopy(customerId: string, documentId: string, file: File): Promise<FileCall<{ id: string }>> {
  const response = await fetch(`/api${dueDiligencePath(customerId)}/documents/${documentId}/files`, {
    method: "POST",
    credentials: "include",
    headers: { "Content-Type": file.type, "X-MyWealth-Request": "1", Accept: "application/json" },
    // The bytes, at most the limit of the read (10 MB); the same in every browser and in the tests.
    body: await file.arrayBuffer(),
  });
  if (!response.ok) {
    return refusal(response);
  }
  return { ok: true, value: (await response.json()) as { id: string } };
}

/** `GET …/files/{fileId}/content`: the bytes of a copy, never kept by the browser's cache. */
export async function fetchCopy(customerId: string, documentId: string, fileId: string): Promise<FileCall<ArrayBuffer>> {
  const response = await fetch(`/api${dueDiligencePath(customerId)}/documents/${documentId}/files/${fileId}/content`, {
    credentials: "include",
    cache: "no-store",
  });
  if (!response.ok) {
    return refusal(response);
  }
  return { ok: true, value: await response.arrayBuffer() };
}
