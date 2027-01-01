import { fireEvent, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { adviser, feeUser, json, problem } from "@/test/fees";
import { exitNoticeReport, renderFundTaxReports, reportsCustomerId, run, statementReport, transactionsReport } from "@/test/fundTaxReports";
import { page, requestsOf, sentTo } from "@/test/managedFunds";
import { newSchedule, reportRows, runReport } from "@/test/reports";
import { reportableTaxYears, taxYearLabel } from "@/shared/time/taxYears";

const path = `/customers/${reportsCustomerId}/reports`;
const [latest, before] = reportableTaxYears();
const form = () => screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
const generate = () => fireEvent.click(within(form()).getByRole("button", { name: "Generate now" }));
const queued = () => json({ id: "e-1" }, 202);

describe("The Fund Tax Statement on the customer page (adviser-portal-fund-tax-statements TS33)", () => {
  it.each([["a TenantAdmin", feeUser()], ["an Adviser", adviser()]])("asks %s for one tax year and sends it", async (_who, me) => {
    const { requests } = renderFundTaxReports(path, { "POST /reports/request": queued }, me);

    await runReport(statementReport.name);
    expect(await optionsOf("Tax year")).toEqual(reportableTaxYears().map(taxYearLabel));
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    expect(within(form()).getByText(
      "The statement lists the income that managed funds attributed to this customer in the tax year, with the rate, the tax and the credits. It is made once the tax of each of those funds is applied through the end of the tax year. Until then the request is refused, and the message names the fund.",
    )).toBeInTheDocument();
    expect(within(form()).getByLabelText("Tax year")).toHaveTextContent(taxYearLabel(latest));
    await chooseOption("Tax year", taxYearLabel(before), within(form()));
    generate();
    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sentTo(requests, "POST", "/reports/request")).toEqual({
      reportId: statementReport.id, parameters: { customerId: reportsCustomerId, taxYear: before },
    });
  });

  it("says nothing of a closed tax year, and does not read the close date", async () => {
    const { requests } = renderFundTaxReports(path, { "/tenant": { closedThrough: `${latest}-03-31` } });

    await runReport(statementReport.name);
    await screen.findByLabelText("Tax year");
    expect(form()).not.toHaveTextContent(/closed/);
    expect(requests.filter((request) => /tenant/.test(new URL(request.url).pathname))).toEqual([]);
  });

  const notApplied = `The tax of North Balanced Fund for tax year ${latest} is not applied through 31 March ${latest} yet.`;
  it.each([
    ["the message of a 400", 400, { errors: { taxYear: [notApplied] } }, notApplied],
    ["a sentence for a 404", 404, {}, "Report is not available."],
    ["a sentence for another failure", 500, {}, "The report could not be queued."],
  ])("shows %s at the form", async (_case, status, body, words) => {
    renderFundTaxReports(path, { "POST /reports/request": () => problem(status, body) });

    await runReport(statementReport.name);
    await screen.findByLabelText("Tax year");
    generate();
    expect(await within(form()).findByText(words)).toBeInTheDocument();
    expect(screen.queryByRole("region", { name: "Run queued" })).not.toBeInTheDocument();
  });

  it("is not offered by New schedule, and its runs name the tax year", async () => {
    renderFundTaxReports(path, { "/reports/executions": page([run(statementReport, { parameters: { customerId: reportsCustomerId, taxYear: 2028 } })]) });

    const history = await screen.findByRole("table", { name: "History" });
    expect(within(history).getByText("Tax year 2028")).toBeInTheDocument();
    const options = await optionsOf("Report", within(await newSchedule()));
    expect(options).toContain(transactionsReport.name);
    expect(options).not.toContain(statementReport.name);
  });
});

describe("The lists of the customer page (adviser-portal-page-structure PS20, PS25)", () => {
  it("do not say whom a report is for, which is this customer", async () => {
    const schedule = {
      id: "s-1", reportId: transactionsReport.id, reportName: transactionsReport.name, scope: "Customer", cron: "0 6 1 * *", timezone: "Pacific/Auckland", parameters: { period: "LastMonth" },
      isActive: true, everyCustomer: false, nextFireAt: null, rowVersion: "AAAS",
    };
    renderFundTaxReports(path, { "/reports/schedules": [schedule] });

    const headers = (table: HTMLElement) => within(table).getAllByRole("columnheader").map((header) => header.textContent);
    expect(headers(await screen.findByRole("table", { name: "Reports" }))).toEqual(["Report", "What it shows", ""]);
    expect(headers(await screen.findByRole("table", { name: "Schedules" }))).not.toContain("For");
  });
});

describe("The Fund Exit Notice, which an event makes (adviser-portal-fund-tax-statements TS34)", () => {
  it("is in no list of the customer page", async () => {
    const { requests } = renderFundTaxReports(path);

    expect((await reportRows()).map(([name]) => name)).toEqual([statementReport.name, transactionsReport.name, "Customer Statement"]);
    const history = (await screen.findByRole("heading", { name: "History" })).closest("section") as HTMLElement;
    const historyOptions = await optionsOf("Report", within(history));
    expect(historyOptions).toContain(statementReport.name);
    expect(historyOptions).not.toContain(exitNoticeReport.name);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    expect(await optionsOf("Report", within(await newSchedule()))).not.toContain(exitNoticeReport.name);
    expect(screen.queryByText(exitNoticeReport.name)).not.toBeInTheDocument();
    expect(requestsOf(requests, "GET", "/reports").length).toBeGreaterThan(0);
  });
});
