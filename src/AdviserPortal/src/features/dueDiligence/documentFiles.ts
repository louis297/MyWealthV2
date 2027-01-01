import { dueDiligencePath, type IdentityDocument } from "@/features/dueDiligence/dueDiligenceApi";

// adviser-portal-due-diligence "What stays in the browser" DB2: a full document number and the bytes of a copy are
// not held by the portal's cache of reads. Each is fetched by a call of its own here, held in the state of the
// component that shows it, and dropped when that component goes. Neither call is ever sent when a page opens: each
// is recorded by the server with the person's name.

/** The outcome of a call of this file: what it answered, or the status and problem `code` of a refusal. */
export type FileCall<T> =
  | { ok: true; value: T }
  | { ok: false; status: number; code?: string; detail?: string; errorKeys: string[]; errors?: Record<string, string[]> };

export async function refusal(response: Response): Promise<FileCall<never>> {
  try {
    const body = (await response.json()) as { code?: string; detail?: string; errors?: Record<string, string[]> };
    const detail = body.detail ?? Object.values(body.errors ?? {}).flat()[0];
    return { ok: false, status: response.status, code: body.code, detail, errorKeys: Object.keys(body.errors ?? {}), errors: body.errors };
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

/**
 * adviser-portal-due-diligence-file "The download": `POST …/due-diligence/file` (due-diligence-file-and-register R15,
 * R16), the bytes of a PDF or of an archive with their type. It is a call of its own and not a read of the store, so
 * nothing of the file stays in the portal once the save has started (DF8, DB2).
 */
export async function makeDueDiligenceFile(
  customerId: string,
  body: { copies: boolean; reason: string },
): Promise<FileCall<{ bytes: ArrayBuffer; contentType: string }>> {
  const response = await fetch(`/api${dueDiligencePath(customerId)}/file`, {
    method: "POST",
    credentials: "include",
    cache: "no-store",
    headers: { "Content-Type": "application/json", "X-MyWealth-Request": "1", Accept: "application/pdf, application/zip, application/json" },
    body: JSON.stringify(body),
  });
  if (!response.ok) {
    return refusal(response);
  }
  return { ok: true, value: { bytes: await response.arrayBuffer(), contentType: response.headers.get("Content-Type") ?? "" } };
}

/**
 * adviser-portal-due-diligence-reliance "Make a file for another firm": due-diligence-reliance R24, the reliance file
 * for an outward arrangement in force, made as the due diligence file is.
 */
export async function makeRelianceFile(
  customerId: string,
  body: { arrangement: string | null; copies: boolean; requestedOn: string | null; reason: string },
): Promise<FileCall<{ bytes: ArrayBuffer; contentType: string }>> {
  const response = await fetch(`/api${dueDiligencePath(customerId)}/reliance-file`, {
    method: "POST",
    credentials: "include",
    cache: "no-store",
    headers: { "Content-Type": "application/json", "X-MyWealth-Request": "1", Accept: "application/pdf, application/zip, application/json" },
    body: JSON.stringify(body),
  });
  if (!response.ok) {
    return refusal(response);
  }
  return { ok: true, value: { bytes: await response.arrayBuffer(), contentType: response.headers.get("Content-Type") ?? "" } };
}

/**
 * The name the portal sets, since the BFF's proxy passes no `Content-Disposition` (point 4): the id of the Customer and
 * the UTC day, `.pdf` or `.zip` by the content type. It holds no name of a person. A reliance file is named
 * `reliance-file-…` (adviser-portal-due-diligence-reliance RL12).
 */
export function dueDiligenceFileName(customerId: string, contentType: string, now: Date = new Date(), prefix = "due-diligence-file"): string {
  const day = now.toISOString().slice(0, 10).replaceAll("-", "");
  return `${prefix}-${customerId}-${day}.${contentType.includes("zip") ? "zip" : "pdf"}`;
}

/** Saves bytes through the browser: an object URL and a link that downloads it, revoked once the save has started. */
export function saveThroughBrowser(bytes: ArrayBuffer, contentType: string, fileName: string) {
  const url = URL.createObjectURL(new Blob([bytes], { type: contentType }));
  const link = document.createElement("a");
  link.href = url;
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(url);
}
