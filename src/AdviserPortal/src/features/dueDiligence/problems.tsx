import { problemCode, staleRowVersion } from "@/shared/api/problem";

/** The messages of a failed call: `errors` by the name the server gives, and the sentences of no field. */
export type Problems = { fields: Record<string, string[]>; general: string[] };

export const noProblems: Problems = { fields: {}, general: [] };

function statusOf(error: unknown): number | undefined {
  return typeof error === "object" && error !== null && "status" in error && typeof error.status === "number"
    ? error.status
    : undefined;
}

export function isConflict(error: unknown) {
  return statusOf(error) === 409 && (problemCode(error) ?? staleRowVersion) === staleRowVersion;
}

/** A 400: the server read the call and said why it does not take it. */
export function isRefusal(error: unknown) {
  return statusOf(error) === 400;
}

export function isNotFound(error: unknown) {
  return statusOf(error) === 404;
}

/**
 * Splits a problem into the messages of the fields `fieldNames` names and the rest. `errors.Status` and any other key
 * is a sentence of the form; a problem with no `errors` gives its `detail`. A failure that says nothing, such as a call that
 * got no answer, gives a sentence too: what failed is never silent.
 */
export function problemsOf(error: unknown, fieldNames: string[] = []): Problems {
  const fields: Record<string, string[]> = {};
  const general: string[] = [];
  const data =
    typeof error === "object" && error !== null && "data" in error
      ? (error as { data?: { errors?: Record<string, string[]>; detail?: string; title?: string } }).data
      : undefined;
  for (const [key, messages] of Object.entries(data?.errors ?? {})) {
    const field = fieldNames.find((name) => name.toLowerCase() === key.toLowerCase());
    if (field) {
      fields[field] = [...(fields[field] ?? []), ...messages];
    } else {
      general.push(...messages);
    }
  }
  if (!data?.errors && data?.detail) {
    general.push(data.detail);
  }
  if (general.length === 0 && Object.keys(fields).length === 0) {
    general.push(data?.title ?? "The request failed.");
  }
  return { fields, general };
}

/** The messages under a field. */
export function FieldMessages({ messages }: { messages?: string[] }) {
  if (!messages || messages.length === 0) {
    return null;
  }
  return (
    <>
      {messages.map((message) => (
        <p key={message} className="text-sm text-destructive">
          {message}
        </p>
      ))}
    </>
  );
}
