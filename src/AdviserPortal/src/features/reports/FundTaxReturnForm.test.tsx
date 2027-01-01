import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { adviser, json, problem } from "@/test/fees";
import { openTaxYear, taxedFund, taxYearsCall, taxYearSummary } from "@/test/fundTax";
import { balancesReport, renderFundTaxReports, returnReport, run, statementReport } from "@/test/fundTaxReports";
import { fundId, fundName, page, queriesTo, sentTo } from "@/test/managedFunds";
import { newSchedule, reportRows, runReport } from "@/test/reports";
import { taxYearLabel } from "@/shared/time/taxYears";

const growthId = "f0f0f0f0-0000-0000-0000-000000000002";
const growth = taxedFund({ id: growthId, name: "Example Growth Fund", status: "Closed", isActive: false });
const untaxed = taxedFund({ id: "f0f0f0f0-0000-0000-0000-000000000003", name: "Example Cash Fund", multiRatePieFrom: null });
const notStarted = taxYearSummary({ taxYear: 2030, through: null, final: false });
const world = {
  "/managed-funds": page([untaxed, taxedFund(), growth]),
  [taxYearsCall]: page([notStarted, openTaxYear({ taxYear: 2029, through: "2028-12-31" }), taxYearSummary()]),
  [`/managed-funds/${growthId}/tax-years`]: page([taxYearSummary({ taxYear: 2027 })]),
};
const form = () => screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
const generate = () => within(form()).getByRole("button", { name: "Generate now" });
const shut = () => fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });

describe("The Fund Tax Return Report (adviser-portal-fund-tax-statements TS37)", () => {
  it("is asked for with a fund with tax settings and one of its tax years that has an applied quarter", async () => {
    const { requests } = renderFundTaxReports("/reports", { ...world, "POST /reports/request": () => json({ id: "e-1" }, 202) });

    await runReport(returnReport.name);
    await screen.findByLabelText("Fund");
    expect(await optionsOf("Fund")).toEqual(["Select a fund", fundName, "Example Growth Fund"]);
    shut();
    expect(generate()).toBeDisabled();
    await chooseOption("Fund", fundName, within(form()));
    await screen.findByLabelText("Tax year");
    expect(await optionsOf("Tax year")).toEqual([`${taxYearLabel(2029)}, not final`, taxYearLabel(2028)]);
    shut();
    expect(within(form()).getByLabelText("Tax year")).toHaveTextContent(`${taxYearLabel(2029)}, not final`);
    expect(within(form()).getByText(
      "The report prints the figures of each applied quarter and, once the year is final, of the year, with the files that were made. It names no customer. The platform sends it to nobody.",
    )).toBeInTheDocument();
    expect(queriesTo(requests, "/managed-funds")).toEqual([{ pageSize: "100" }]);
    expect(queriesTo(requests, taxYearsCall)).toEqual([{ pageSize: "100" }]);
    await chooseOption("Tax year", taxYearLabel(2028), within(form()));
    fireEvent.click(generate());
    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sentTo(requests, "POST", "/reports/request")).toEqual({ reportId: returnReport.id, parameters: { managedFundId: fundId, taxYear: 2028 } });
  });

  it("has the latest tax year of another fund that is chosen after", async () => {
    const { requests } = renderFundTaxReports("/reports", { ...world, "POST /reports/request": () => json({ id: "e-1" }, 202) });

    await runReport(returnReport.name);
    await screen.findByLabelText("Fund");
    await chooseOption("Fund", fundName, within(form()));
    await screen.findByLabelText("Tax year");
    await chooseOption("Tax year", taxYearLabel(2028), within(form()));
    await chooseOption("Fund", growth.name, within(form()));
    await waitFor(() => expect(within(form()).getByLabelText("Tax year")).toHaveTextContent(taxYearLabel(2027)));
    fireEvent.click(generate());
    await screen.findByRole("region", { name: "Run queued" });
    expect(await sentTo(requests, "POST", "/reports/request")).toMatchObject({ parameters: { managedFundId: growthId, taxYear: 2027 } });
  });

  it("says that no fund has tax settings", async () => {
    renderFundTaxReports("/reports", { ...world, "/managed-funds": page([untaxed]) });

    await runReport(returnReport.name);
    expect(await screen.findByText("No fund of the firm has tax settings.")).toBeInTheDocument();
    expect(screen.queryByLabelText("Fund")).not.toBeInTheDocument();
    expect(generate()).toBeDisabled();
  });

  it("says that no quarter of the fund is applied, for the only fund, which is chosen", async () => {
    renderFundTaxReports("/reports", { ...world, "/managed-funds": page([taxedFund()]), [taxYearsCall]: page([notStarted]) });

    await runReport(returnReport.name);
    expect(await screen.findByText("No quarter of this fund is applied yet.")).toBeInTheDocument();
    expect(screen.getByLabelText("Fund")).toHaveTextContent(fundName);
    expect(screen.queryByLabelText("Tax year")).not.toBeInTheDocument();
    expect(generate()).toBeDisabled();
  });

  it.each(["The managed fund was not found.", "No quarter of tax year 2029 is applied for this fund."])("shows at the form: %s", async (message) => {
    renderFundTaxReports("/reports", { ...world, "POST /reports/request": () => problem(400, { errors: { taxYear: [message] } }) });

    await runReport(returnReport.name);
    await screen.findByLabelText("Fund");
    await chooseOption("Fund", fundName, within(form()));
    await screen.findByLabelText("Tax year");
    fireEvent.click(generate());
    expect(await within(form()).findByText(message)).toBeInTheDocument();
  });

  it("names the fund in History, and the tax year alone for a fund that is not in the list", async () => {
    const of = (id: string, managedFundId: string) => run(returnReport, { id, parameters: { managedFundId, taxYear: 2028 } });
    renderFundTaxReports("/reports/history", {
      ...world,
      "/reports/executions": (request: Request) =>
        page(new URL(request.url).searchParams.get("scope") === "Tenant" ? [of("r-1", fundId), of("r-2", "gone")] : []),
    });

    await screen.findByLabelText("For");
    await chooseOption("For", "The firm");
    const history = await screen.findByRole("table", { name: "History" });
    expect(await within(history).findByText(`Tax year 2028, ${fundName}`)).toBeInTheDocument();
    expect(within(history).getByText("Tax year 2028")).toBeInTheDocument();
  });

  it("is not offered by New schedule", async () => {
    renderFundTaxReports("/reports/schedules", world);

    expect(await optionsOf("Report", within(await newSchedule()))).not.toContain(returnReport.name);
  });
});

describe("Who sees the two reports of a fund's tax on /reports (adviser-portal-fund-tax-statements TS38)", () => {
  it("is no Adviser, who reads the reports of a book only", async () => {
    const { requests } = renderFundTaxReports("/reports", world, adviser());

    expect((await reportRows()).map(([name]) => name)).toEqual([balancesReport.name]);
    expect(queriesTo(requests, "/reports")).toEqual([{ scope: "Book" }]);
  });

  it("is no ComplianceOfficer, who reads what the server lists for the firm and no report of a customer", async () => {
    const register = { ...returnReport, id: "reg", code: "due-diligence-register", name: "Due Diligence Register" };
    const { requests } = renderFundTaxReports("/reports", { ...world, "/reports": [register] }, officer());

    expect((await reportRows()).map(([name]) => name)).toEqual([register.name]);
    expect(screen.queryByText(statementReport.name)).not.toBeInTheDocument();
    expect(queriesTo(requests, "/reports")).toEqual([{ scope: "Tenant" }]);
  });
});
