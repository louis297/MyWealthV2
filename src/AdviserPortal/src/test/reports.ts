import { fireEvent, screen, within } from "@testing-library/react";
import { chooseOption } from "@/test/chooseOption";

/**
 * adviser-portal-page-structure PS20: the rows of a list of reports, each as its cells in order. The list is the table
 * named `name` ("Reports" by default).
 */
export async function reportRows(name = "Reports"): Promise<string[][]> {
  const table = await screen.findByRole("table", { name });
  return within(table)
    .getAllByRole("row")
    .slice(1)
    .map((row) => within(row).getAllByRole("cell").map((cell) => cell.textContent ?? ""));
}

/** PS20: follows "Run" in the row of the report named `report`, in the list of reports named `name`. */
export async function runReport(report: string, name = "Reports") {
  const table = await screen.findByRole("table", { name });
  const row = within(table)
    .getAllByRole("row")
    .find((item) => within(item).queryAllByRole("cell")[0]?.textContent === report);
  if (!row) {
    throw new Error(`No report "${report}" in the list "${name}".`);
  }
  fireEvent.click(within(row).getByRole("button", { name: "Run" }));
}

/**
 * PS21: opens the form of a new schedule with "New schedule", and chooses its report there when one is named. The form
 * is returned.
 */
export async function newSchedule(report?: string): Promise<HTMLElement> {
  fireEvent.click(await screen.findByRole("button", { name: "New schedule" }));
  const form = (await screen.findByRole("button", { name: "Create schedule" })).closest("form") as HTMLElement;
  if (report) {
    await chooseOption("Report", report, within(form));
  }
  return form;
}
