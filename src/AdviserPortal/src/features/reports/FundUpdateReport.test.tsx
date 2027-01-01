import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { json, problem } from "@/test/fees";
import { renderFundTaxReports, run } from "@/test/fundTaxReports";
import { limitBreachReport } from "@/test/fundLimits";
import { fundUpdateReport, quarterRow, U, updatedFund } from "@/test/fundUpdates";
import { fundId, fundName, page, queriesTo, sentTo } from "@/test/managedFunds";
import { newSchedule, reportRows, runReport } from "@/test/reports";

const growthId = "f0f0f0f0-0000-0000-0000-000000000002";
const growthUpdates = `/managed-funds/${growthId}/fund-updates`;
const growth = updatedFund({ id: growthId, name: "Example Growth Fund", status: "Closed", isActive: false });
const withoutUnit = updatedFund({ id: "f0f0f0f0-0000-0000-0000-000000000003", name: "Example Cash Fund", unit: null });
const notReady = quarterRow({ quarterEnd: "2028-06-30", ready: false, notReady: "NotDealt" });
const ofFirm = (reports: unknown[]) => (request: Request) => json(new URL(request.url).searchParams.get("scope") === "Tenant" ? reports : []);
const world = {
  "/reports": ofFirm([fundUpdateReport]),
  "/managed-funds": page([withoutUnit, updatedFund(), growth]),
  [U]: page([notReady, quarterRow(), quarterRow({ quarterEnd: "2027-12-31" })]),
  [growthUpdates]: page([quarterRow({ quarterEnd: "2027-09-30" })]),
  "POST /reports/request": () => json({ id: "e-1" }, 202),
};
const form = () => screen.getByRole("button", { name: "Generate now" }).closest("form") as HTMLElement;
const generate = () => within(form()).getByRole("button", { name: "Generate now" });
const shut = () => fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
const figures = () => within(form()).getByRole("link", { name: "Figures and release of this quarter end" });

describe("The form of the Fund Update on /reports (adviser-portal-fund-update UP34)", () => {
  it("asks for a fund with a unit and one of its quarter ends, the latest ready one at first", async () => {
    const { requests } = renderFundTaxReports("/reports", world);

    await runReport(fundUpdateReport.name);
    expect((await reportRows()).find(([name]) => name === fundUpdateReport.name)).toContain("The firm");
    await screen.findByLabelText("Fund");
    expect(await optionsOf("Fund")).toEqual(["Select a fund", fundName, "Example Growth Fund (closed)"]);
    shut();
    expect(generate()).toBeDisabled();
    await chooseOption("Fund", fundName, within(form()));
    await screen.findByLabelText("Quarter end");
    expect(await optionsOf("Quarter end")).toEqual(["2028-06-30, not ready", "2028-03-31", "2027-12-31"]);
    shut();
    expect(within(form()).getByLabelText("Quarter end")).toHaveTextContent("2028-03-31");
    expect(figures()).toHaveAttribute("href", `${U}/2028-03-31`);
    fireEvent.click(generate());
    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect(await sentTo(requests, "POST", "/reports/request")).toEqual({
      reportId: fundUpdateReport.id, parameters: { managedFundId: fundId, quarterEnd: "2028-03-31" },
    });
    expect(queriesTo(requests, "/managed-funds")).toEqual([{ pageSize: "100" }]);
    expect(queriesTo(requests, U)).toEqual([{ pageSize: "100" }]);
  });

  it("says what a quarter end that is not ready waits for, and does not generate it", async () => {
    renderFundTaxReports("/reports", { ...world, "/managed-funds": page([updatedFund()]) });

    await runReport(fundUpdateReport.name);
    await screen.findByLabelText("Quarter end");
    await waitFor(() => expect(generate()).toBeEnabled());
    await chooseOption("Quarter end", "2028-06-30, not ready", within(form()));
    expect(within(form()).getByText("The dealing of the fund is not done through this day yet.")).toBeInTheDocument();
    expect(generate()).toBeDisabled();
    expect(figures()).toHaveAttribute("href", `${U}/2028-06-30`);
  });

  it("has the latest ready quarter end of another fund that is chosen after", async () => {
    const { requests } = renderFundTaxReports("/reports", world);

    await runReport(fundUpdateReport.name);
    await screen.findByLabelText("Fund");
    await chooseOption("Fund", fundName, within(form()));
    await screen.findByLabelText("Quarter end");
    await chooseOption("Quarter end", "2027-12-31", within(form()));
    await chooseOption("Fund", "Example Growth Fund (closed)", within(form()));
    await waitFor(() => expect(within(form()).getByLabelText("Quarter end")).toHaveTextContent("2027-09-30"));
    fireEvent.click(generate());
    await screen.findByRole("region", { name: "Run queued" });
    expect(await sentTo(requests, "POST", "/reports/request")).toMatchObject({ parameters: { managedFundId: growthId, quarterEnd: "2027-09-30" } });
  });

  it.each([
    ["no ready quarter end", [notReady], "The dealing of the fund is not done through this day yet."],
    ["no quarter end", [], "No quarter of this fund has ended yet."],
  ])("does not generate for a fund with %s", async (_case, quarters, words) => {
    renderFundTaxReports("/reports", { ...world, "/managed-funds": page([updatedFund()]), [U]: page(quarters) });

    await runReport(fundUpdateReport.name);
    expect(await screen.findByText(words)).toBeInTheDocument();
    expect(generate()).toBeDisabled();
  });

  it("says that no fund has a unit", async () => {
    renderFundTaxReports("/reports", { ...world, "/managed-funds": page([withoutUnit]) });

    await runReport(fundUpdateReport.name);
    expect(await screen.findByText("Your firm has no managed fund with a unit.")).toBeInTheDocument();
    expect(screen.queryByLabelText("Fund")).not.toBeInTheDocument();
    expect(generate()).toBeDisabled();
  });

  it("shows a refusal at the form in the server's words", async () => {
    const message = `The dealing of ${fundName} is not done through 2028-03-31 yet.`;
    renderFundTaxReports("/reports", {
      ...world, "/managed-funds": page([updatedFund()]), "POST /reports/request": () => problem(400, { errors: { quarterEnd: [message] } }),
    });

    await runReport(fundUpdateReport.name);
    await screen.findByLabelText("Quarter end");
    await waitFor(() => expect(generate()).toBeEnabled());
    fireEvent.click(generate());
    expect(await within(form()).findByText(message)).toBeInTheDocument();
  });

  it("is not offered by New schedule", async () => {
    const scheduled = { ...fundUpdateReport, id: "fum", code: "funds-under-management", name: "Funds Under Management", allowedTriggers: ["manual", "scheduled"] };
    renderFundTaxReports("/reports/schedules", { ...world, "/reports": ofFirm([fundUpdateReport, scheduled]) });

    const offered = await optionsOf("Report", within(await newSchedule()));
    expect(offered).toContain(scheduled.name);
    expect(offered).not.toContain(fundUpdateReport.name);
  });

  it("names the fund and the quarter end in History, by the report and not by its parameters", async () => {
    const of = (report: typeof fundUpdateReport, id: string, managedFundId: string, quarterEnd: string) => run(report, { id, parameters: { managedFundId, quarterEnd } });
    renderFundTaxReports("/reports/history", {
      ...world,
      "/reports": ofFirm([fundUpdateReport, limitBreachReport]),
      "/reports/executions": (request: Request) =>
        page(new URL(request.url).searchParams.get("scope") === "Tenant"
          ? [of(fundUpdateReport, "r-1", fundId, "2028-03-31"), of(fundUpdateReport, "r-2", "gone", "2027-12-31"), of(limitBreachReport, "r-3", fundId, "2027-09-30")]
          : []),
    });

    await screen.findByLabelText("For");
    await chooseOption("For", "The firm");
    const history = await screen.findByRole("table", { name: "History" });
    expect(await within(history).findByText(`${fundName}, quarter to 2028-03-31`)).toBeInTheDocument();
    expect(within(history).getByText("Quarter to 2027-12-31")).toBeInTheDocument();
    // The Limit Breach Report has the same two parameters, and words of its own (adviser-portal-fund-limits FL29).
    expect(within(history).getByText(`${fundName}, quarter ended 2027-09-30`)).toBeInTheDocument();
  });
});
