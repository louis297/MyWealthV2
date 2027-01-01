import { fireEvent, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { json, problem } from "@/test/fees";
import { balancesReport, customerStatement, renderFundTaxReports, returnReport, statementReport } from "@/test/fundTaxReports";
import { page, queriesTo, requestsOf, sentTo, tableRows } from "@/test/managedFunds";
import { newSchedule, reportRows, runReport } from "@/test/reports";
import { reportableTaxYears, taxYearLabel } from "@/shared/time/taxYears";

const [latest, before] = reportableTaxYears();
const form = () => screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
const batch = (overrides: Record<string, unknown> = {}) => ({
  id: "b-1", reportId: statementReport.id, reportName: statementReport.name, parameters: { taxYear: 2028 }, triggerKind: "Manual",
  triggeredBy: { id: "u-1", name: "Alex Admin" }, scheduleId: null, created: "2028-05-20T10:00:00Z", startedAt: "2028-05-20T10:00:01Z", status: "Completed",
  customers: 5, queued: 0, running: 0, succeeded: 5, failed: 0, ...overrides,
});

describe("The batch of the Fund Tax Statement (adviser-portal-fund-tax-statements TS35)", () => {
  it("is listed after the reports that take a batch, for every unit holder of the tax year", async () => {
    renderFundTaxReports("/reports");

    expect((await reportRows()).map(([name, , whom]) => [name, whom])).toEqual([
      [balancesReport.name, "An adviser's book"], [returnReport.name, "The firm"], [customerStatement.name, "Customers who have it on"],
      [statementReport.name, "Every unit holder of the tax year"],
    ]);
  });

  it("asks for one tax year, sends it alone, and shows the batch under the form", async () => {
    const { requests } = renderFundTaxReports("/reports", { "POST /reports/batches": () => json({ id: "b-1" }, 202), "/reports/batches/b-1": batch() });

    await runReport(statementReport.name);
    expect(await optionsOf("Tax year")).toEqual(reportableTaxYears().map(taxYearLabel));
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    expect(screen.queryByLabelText("Period")).not.toBeInTheDocument();
    expect(within(form()).getByText(
      "One Fund Tax Statement is made for each customer who has a tax line of a managed fund in this tax year, whatever is set under Automatic reports. The batch is refused while a fund of the firm that attributed income in the tax year is not final for it. The platform stores the statements and sends none.",
    )).toBeInTheDocument();
    expect(within(form()).getByLabelText("Tax year")).toHaveTextContent(taxYearLabel(latest));
    await chooseOption("Tax year", taxYearLabel(before), within(form()));
    fireEvent.click(within(form()).getByRole("button", { name: "Generate now" }));
    const under = await screen.findByRole("region", { name: "Batch" });
    expect(await within(under).findByText("5 of 5 made")).toBeInTheDocument();
    expect(within(under).getByText(statementReport.name)).toBeInTheDocument();
    expect(within(under).getByRole("link", { name: "Open batch" })).toHaveAttribute("href", "/reports/batches/b-1");
    expect(await sentTo(requests, "POST", "/reports/batches")).toEqual({ reportId: statementReport.id, parameters: { taxYear: before } });
    expect(requestsOf(requests, "POST", "/reports/request")).toEqual([]);
  });

  const refused = `The tax of North Balanced Fund for tax year ${latest} is not applied through 31 March ${latest} yet.`;
  it.each([
    ["the message of a 400", 400, { errors: { taxYear: [refused] } }, refused], ["a sentence for another failure", 500, {}, "The batch could not be made."],
  ])("shows %s at the form", async (_case, status, body, words) => {
    renderFundTaxReports("/reports", { "POST /reports/batches": () => problem(status, body) });

    await runReport(statementReport.name);
    await screen.findByLabelText("Tax year");
    fireEvent.click(within(form()).getByRole("button", { name: "Generate now" }));
    expect(await within(form()).findByText(words)).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Batch" })).not.toBeInTheDocument();
  });

  it("is not offered by New schedule", async () => {
    renderFundTaxReports("/reports/schedules");

    const schedule = within(await newSchedule());
    const options = await optionsOf("Report", schedule);
    expect(options).toContain("Customer Statement, for the customers who have it on");
    expect(options.filter((name) => name?.includes(statementReport.name))).toEqual([]);
  });
});

describe("A batch of a tax year (adviser-portal-fund-tax-statements TS36)", () => {
  const ofPeriod = batch({ id: "b-2", reportId: customerStatement.id, reportName: customerStatement.name, parameters: { from: "2028-01-01", to: "2028-03-31" } });

  it("is in the tab Batches with its tax year, and the report in the select", async () => {
    const { requests } = renderFundTaxReports("/reports/batches", { "/reports/batches": page([batch(), ofPeriod]) });

    const batches = await screen.findByRole("table", { name: "Batches" });
    expect(tableRows(batches).slice(1).map(([report, period]) => [report, period])).toEqual([
      [statementReport.name, "Tax year 2028"], [customerStatement.name, "2028-01-01 to 2028-03-31"],
    ]);
    expect(await optionsOf("Report")).toEqual(["All", customerStatement.name, statementReport.name]);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    await chooseOption("Report", statementReport.name);
    await screen.findByRole("table", { name: "Batches" });
    expect(queriesTo(requests, "/reports/batches").at(-1)).toMatchObject({ reportId: statementReport.id });
  });

  it("shows its tax year in the header of its page", async () => {
    renderFundTaxReports("/reports/batches/b-1", { "/reports/batches/b-1": batch(), "/reports/batches/b-1/items": page([]) });

    expect(await screen.findByRole("heading", { level: 1, name: statementReport.name })).toBeInTheDocument();
    expect(screen.getByText("Tax year 2028")).toBeInTheDocument();
  });
});
