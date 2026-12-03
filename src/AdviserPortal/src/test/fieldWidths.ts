// adviser-portal-control-widths "Tests": read the control widths of a form or a filter bar as pairs of label and
// data-width, never as a class or a size. A segmented field is as wide as its words and is not read.

function fieldsOf(root: ParentNode): Element[] {
  return Array.from(root.querySelectorAll("[data-slot=field]")).filter(
    (field) => field.querySelector("[role=radiogroup]") === null,
  );
}

function labelOf(field: Element): string {
  return field.querySelector("[data-slot=field-label]")?.textContent?.trim() ?? "";
}

/** Every field of `root` as [label, data-width], in the order of the page. */
export function fieldWidths(root: ParentNode): [string, string | null][] {
  return fieldsOf(root).map((field) => [labelOf(field), field.getAttribute("data-width")]);
}

/** The fields of `root` that are not `standard`, by label (CW2). An empty object: every field is standard. */
export function notStandard(root: ParentNode): Record<string, string | null> {
  return Object.fromEntries(fieldWidths(root).filter(([, width]) => width !== "standard"));
}

function fieldLabelled(root: ParentNode, label: string): Element {
  const field = fieldsOf(root).find((item) => labelOf(item) === label);
  if (!field) {
    throw new Error(`No field labelled "${label}". Fields: ${fieldsOf(root).map(labelOf).join(", ")}`);
  }
  return field;
}

/**
 * The labels of the fields of each field-row of `root`, and the words of the buttons of the row after them (CW4).
 */
export function fieldRows(root: ParentNode): string[][] {
  return Array.from(root.querySelectorAll("[data-slot=field-row]")).map((row) =>
    Array.from(row.children).map((child) =>
      child.matches("[data-slot=field]") ? labelOf(child) : (child.textContent?.trim() ?? ""),
    ),
  );
}

/** Whether the fields labelled `labels` share one field-row (CW4). */
export function inOneRow(root: ParentNode, labels: string[]): boolean {
  const rows = labels.map((label) => fieldLabelled(root, label).closest("[data-slot=field-row]"));
  return rows[0] !== null && rows.every((row) => row === rows[0]);
}

/** The words of the buttons of each form-actions of `root`, in their order (CW5). */
export function formActions(root: ParentNode): string[][] {
  return Array.from(root.querySelectorAll("[data-slot=form-actions]")).map((actions) =>
    Array.from(actions.querySelectorAll("button, a")).map((button) => button.textContent?.trim() ?? ""),
  );
}

/**
 * The filter bar of `root` (CW3): the labels of its fields that are not direct children of the bar, and its fields
 * that are not `standard`. A bar that meets CW3 with every field standard reads `{ wrapped: [], notStandard: {} }`.
 */
export function filterBar(root: ParentNode): { wrapped: string[]; notStandard: Record<string, string | null> } {
  const bar = root.querySelector("[data-slot=filter-bar]");
  if (!bar) {
    return { wrapped: ["(no filter-bar)"], notStandard: {} };
  }
  return {
    wrapped: fieldsOf(bar).filter((field) => field.parentElement !== bar).map(labelOf),
    notStandard: notStandard(bar),
  };
}
