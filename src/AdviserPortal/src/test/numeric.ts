import { within } from "@testing-library/react";

const isNumeric = (cell: Element) => cell.classList.contains("tabular-nums");

/**
 * adviser-portal-page-pass PP4: the names of the headers of a table that are numeric, and the names of the headers
 * over the numeric cells of one of its rows (the first row under the header by default).
 */
export function numericColumns(table: HTMLElement, row = 1) {
  const rows = within(table).getAllByRole("row");
  const headers = Array.from(rows[0].children);
  const cells = Array.from(rows[row].children);
  const name = (cell: Element) => cell.textContent ?? "";
  return {
    headers: headers.filter(isNumeric).map(name),
    cells: headers.filter((_, index) => cells[index] !== undefined && isNumeric(cells[index])).map(name),
  };
}

/** Both lists of `numericColumns` equal to `names`. */
export function numericOnly(names: string[]) {
  return { headers: names, cells: names };
}
