/** The status of a failed RTK Query call. */
export function problemStatusOf(error: unknown): number | string | undefined {
  return typeof error === "object" && error !== null && "status" in error
    ? (error as { status: number | string }).status
    : undefined;
}

/** FA14: an unknown or other-tenant id is a 404, shown as "Not found". */
export function isNotFound(error: unknown) {
  return problemStatusOf(error) === 404;
}
