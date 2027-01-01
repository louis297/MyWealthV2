import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { limitBreachReport, limitedFund } from "@/test/fundLimits";
import { balancesReport, renderFundTaxReports, run } from "@/test/fundTaxReports";
import { fundId, fundName, page, queriesTo, requestsOf, sentTo } from "@/test/managedFunds";
import { newSchedule, reportRows, runReport } from "@/test/reports";

const growthId = "f0f0f0f0-0000-0000-0000-000000000002";
const growth = limitedFund({
  id: growthId, name: "Example Growth Fund", status: "Closed", isActive: false, startDate: "2027-09-30", limitsCheckedThrough: "2027-12-31",
});
const register = { ...limitBreachReport, id: "register", code: "due-diligence-register", name: "Due Diligence Register" };
const byScope = (reports: Record<string, unknown[]>) => (request: Request) => json(reports[new URL(request.url).searchParams.get("scope") ?? ""] ?? []);
const world = {
  "/reports": byScope({ Tenant: [limitBreachReport], Book: [balancesReport] }), "/managed-funds": page([limitedFund(), growth]),
  "POST /reports/request": () => json({ id: "e-1" }, 202),
};
const oneFund = (overrides: Record<string, unknown> = {}) => ({ ...world, "/managed-funds": page([limitedFund(overrides)]) });
const form = () => screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
const generate = () => within(form()).getByRole("button", { name: "Generate now" });
const shut = () => fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });

describe("The form of the Limit Breach Report on /reports (adviser-portal-fund-limits FL28)", () => {
  it("asks for a fund and a quarter that its limits are checked through, the newest at first, and sends both", async () => {
    const { requests } = renderFundTaxReports("/reports", world);

    await runReport(limitBreachReport.name);
    expect((await reportRows()).find(([name]) => name === limitBreachReport.name)).toContain("The firm");
    await screen.findByLabelText("Fund");
    expect(await optionsOf("Fund")).toEqual(["Select a fund", fundName, "Example Growth Fund (closed)"]);
    shut();
    expect(screen.queryByLabelText("Quarter ended")).not.toBeInTheDocument();
    expect(generate()).toBeDisabled();
    await chooseOption("Fund", fundName, within(form()));
    expect(await optionsOf("Quarter ended")).toEqual(["2028-03-31", "2027-12-31", "2027-09-30"]);
    shut();
    expect(within(form()).getByLabelText("Quarter ended")).toHaveTextContent("2028-03-31");
    expect(within(form()).getByText(
      "The report prints the breaches of the investment policy limits of the quarter, and each assessment as it is when the report is made. A breach with no assessment is printed as not assessed. It prints no PIE requirement. Your firm sends what it downloads: the platform sends nothing.",
    )).toBeInTheDocument();
    await chooseOption("Quarter ended", "2027-12-31", within(form()));
    fireEvent.click(generate());
    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sentTo(requests, "POST", "/reports/request")).toEqual({
      reportId: limitBreachReport.id, parameters: { managedFundId: fundId, quarterEnd: "2027-12-31" },
    });
    expect(queriesTo(requests, "/managed-funds")).toEqual([{ pageSize: "100" }]);
  });

  it("has the newest quarter of another fund that is chosen after", async () => {
    const { requests } = renderFundTaxReports("/reports", world);

    await runReport(limitBreachReport.name);
    await screen.findByLabelText("Fund");
    await chooseOption("Fund", fundName, within(form()));
    await chooseOption("Quarter ended", "2027-09-30", within(form()));
    await chooseOption("Fund", "Example Growth Fund (closed)", within(form()));
    expect(await optionsOf("Quarter ended")).toEqual(["2027-12-31", "2027-09-30"]);
    shut();
    fireEvent.click(generate());
    await screen.findByRole("region", { name: "Run queued" });
    expect(await sentTo(requests, "POST", "/reports/request")).toMatchObject({ parameters: { managedFundId: growthId, quarterEnd: "2027-12-31" } });
  });

  it.each([["no quarter end yet", "2027-09-29"], ["no day", null]])("does not generate for a fund that is checked through %s", async (_case, limitsCheckedThrough) => {
    renderFundTaxReports("/reports", oneFund({ limitsCheckedThrough }));

    await runReport(limitBreachReport.name);
    expect(await screen.findByText(`The limits of ${fundName} are not checked through a quarter end yet.`)).toBeInTheDocument();
    expect(screen.queryByLabelText("Quarter ended")).not.toBeInTheDocument();
    expect(generate()).toBeDisabled();
  });

  it("says that the firm has no managed fund, and that the funds could not be read", async () => {
    const { unmount } = renderFundTaxReports("/reports", { ...world, "/managed-funds": page([]) });
    await runReport(limitBreachReport.name);
    expect(await screen.findByText("Your firm has no managed fund.")).toBeInTheDocument();
    expect(screen.queryByLabelText("Fund")).not.toBeInTheDocument();
    expect(generate()).toBeDisabled();
    unmount();

    renderFundTaxReports("/reports", { ...world, "/managed-funds": () => problem(500, {}) });
    await runReport(limitBreachReport.name);
    expect(await screen.findByText("The funds could not be read.")).toBeInTheDocument();
  });

  it("shows a refusal at the form in the server's words", async () => {
    const message = `The limits of ${fundName} are not checked through 2028-03-31 yet.`;
    renderFundTaxReports("/reports", { ...oneFund(), "POST /reports/request": () => problem(400, { errors: { quarterEnd: [message] } }) });

    await runReport(limitBreachReport.name);
    await screen.findByLabelText("Quarter ended");
    fireEvent.click(generate());
    expect(await within(form()).findByText(message)).toBeInTheDocument();
  });
});

describe("The Limit Breach Report in History and Schedules, and who has it (adviser-portal-fund-limits FL29)", () => {
  it("names the fund and the quarter of a run, and the quarter alone of a fund that is not in the list", async () => {
    const of = (id: string, managedFundId: string, quarterEnd: string) => run(limitBreachReport, { id, parameters: { managedFundId, quarterEnd } });
    renderFundTaxReports("/reports/history", {
      ...world,
      "/reports/executions": (request: Request) =>
        page(new URL(request.url).searchParams.get("scope") === "Tenant" ? [of("r-1", fundId, "2028-03-31"), of("r-2", "gone", "2027-12-31")] : []),
    });

    await screen.findByLabelText("For");
    await chooseOption("For", "The firm");
    const history = await screen.findByRole("table", { name: "History" });
    expect(await within(history).findByText(`${fundName}, quarter ended 2028-03-31`)).toBeInTheDocument();
    expect(within(history).getByText("Quarter ended 2027-12-31")).toBeInTheDocument();
  });

  it("is not offered by New schedule", async () => {
    const scheduled = { ...limitBreachReport, id: "fum", code: "funds-under-management", name: "Funds Under Management", allowedTriggers: ["manual", "scheduled"] };
    renderFundTaxReports("/reports/schedules", { ...world, "/reports": byScope({ Tenant: [limitBreachReport, scheduled] }) });

    const offered = await optionsOf("Report", within(await newSchedule()));
    expect(offered).toContain(scheduled.name);
    expect(offered).not.toContain(limitBreachReport.name);
  });

  // The server lists the report to a TenantAdmin only. An Adviser asks for no report of the firm, and a ComplianceOfficer is given the register.
  it.each([
    ["an Adviser", feeUser({ role: "adviser" }), [limitBreachReport], balancesReport.name],
    ["a ComplianceOfficer", officer(), [register], register.name],
  ])("has no row and no form for %s", async (_who, me, ofTheFirm, listed) => {
    const { requests } = renderFundTaxReports("/reports", { ...world, "/reports": byScope({ Tenant: ofTheFirm, Book: [balancesReport] }) }, me);

    await waitFor(async () => expect((await reportRows()).map(([name]) => name)).toEqual(expect.arrayContaining([listed])));
    expect((await reportRows()).map(([name]) => name)).not.toContain(limitBreachReport.name);
    expect(requestsOf(requests, "GET", "/managed-funds")).toHaveLength(0);
  });
});
