import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { problem } from "@/test/fees";
import { breachesCall, breachRow, fewInvestors, L, largeInvestor, limitedFund, recordedBreach, renderLimits } from "@/test/fundLimits";
import { F, page, pathOf, queriesTo, tableRows } from "@/test/managedFunds";

const waits = "text-status-attention-foreground";
const table = () => screen.findByRole("table", { name: "Breaches" });
const withRows = (...rows: unknown[]) => ({ [breachesCall]: page(rows) });

describe("The tab Breaches (adviser-portal-fund-limits FL6 to FL8)", () => {
  it("shows a measured breach with its measures and its range and a recorded one with its title, in the order of the read", async () => {
    const { requests } = renderLimits(L, withRows(
      fewInvestors(), largeInvestor(), recordedBreach(), breachRow(),
      recordedBreach({ id: "b5", title: "Recorded by mistake", status: "Withdrawn", days: null }),
      breachRow({ id: "b6", category: "ListedProperty", outcome: "NotMaterial" }),
    ));

    expect(tableRows(await table())).toEqual([
      ["Limit", "Group", "Status", "First day", "Last day", "Days", "Measured", "Assessment"],
      ["Number of investorsMeasured by the platform", "PIE requirement", "Open", "2027-12-29", "2028-05-14", "138", "First 5, furthest 4, last 9Range At least 20", "Not assessed"],
      [
        "Largest investor, share of the unitsMeasured by the platform", "PIE requirement", "Open", "2027-12-29", "2028-05-14", "138",
        "First 40.0000%, furthest 50.0000%, last 49.2206%Range At most 20%", "Not assessed",
      ],
      ["Shareholding in KORU Limited above 20%Recorded by a person", "PIE requirement", "Open", "2028-05-02", "Not ended", "15", "", "Not assessed"],
      [
        "Australasian equities, share of the assetsMeasured by the platform", "Investment policy limit", "Ended", "2028-05-08", "2028-05-11", "4",
        "First 50.19%, furthest 50.70%, last 50.53%Range 35% to 50%", "Assessed as materialaware on 2028-05-10",
      ],
      ["Recorded by mistakeRecorded by a person", "PIE requirement", "Withdrawn", "2028-05-02", "", "", "", ""],
      [
        "Listed property, share of the assetsMeasured by the platform", "Investment policy limit", "Ended", "2028-05-08", "2028-05-11", "4",
        "First 50.19%, furthest 50.70%, last 50.53%Range 35% to 50%", "Assessed as not materialaware on 2028-05-10",
      ],
    ]);
    expect(screen.getByRole("link", { name: "Number of investors" })).toHaveAttribute("href", `${L}/breaches/${fewInvestors().id}`);
    expect(requests.map(pathOf)).toEqual([F, breachesCall]);
  });

  it("has the tone of something that waits on an open breach and on one that nobody assessed, and no good tone", async () => {
    renderLimits(L, withRows(fewInvestors(), breachRow()));

    const [, first, second] = within(await table()).getAllByRole("row");
    expect(within(first).getByText("Open")).toHaveAttribute("data-tone", "attention");
    expect(within(first).getByText("Not assessed")).toHaveClass(waits);
    expect(within(second).getByText("Ended")).toHaveAttribute("data-tone", "neutral");
    expect(within(second).getByText("Assessed as material")).not.toHaveClass(waits);
  });

  it.each([
    ["RequirementNotMet", "Assessed: the requirement was not met"],
    ["ExceptionApplies", "Assessed: an exception applies"],
  ])("says the outcome %s in words", async (outcome, words) => {
    renderLimits(L, withRows(recordedBreach({ assessed: true, outcome, awareOn: "2028-05-16" })));

    expect(within(await table()).getByText(words)).toBeInTheDocument();
  });

  it("says what a breach is, that it stops nothing, and what the platform measures", async () => {
    renderLimits(L, withRows(breachRow()));

    expect(await screen.findByText(
      "A breach is the stretch of days on which the platform measured a limit outside its range, or a breach that a person of your firm recorded. A breach stops nothing: no order, application, redemption or price is refused or held because of one.",
    )).toBeInTheDocument();
    expect(screen.getByText(
      "The platform measures the ranges of the target investment mix, the number of investors and the largest investor's share of the units. Every other limit is your firm's to watch.",
    )).toBeInTheDocument();
  });

  it("opens on the breaches that are open and ended, and sends each filter and keeps it in the address", async () => {
    const { requests, router } = renderLimits(L, { [breachesCall]: page([breachRow()], 45) });
    await table();
    expect(screen.getByRole("combobox", { name: "Status" })).toHaveTextContent("Open and ended");
    expect(queriesTo(requests, breachesCall)).toEqual([{ status: "Open,Ended", page: "1", pageSize: "20" }]);

    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, breachesCall).at(-1)).toEqual({ status: "Open,Ended", page: "2", pageSize: "20" }));
    await chooseOption("Group", "PIE requirement");
    await waitFor(() => expect(queriesTo(requests, breachesCall).at(-1)).toEqual({ status: "Open,Ended", group: "PieRequirement", page: "1", pageSize: "20" }));
    await chooseOption("Status", "Withdrawn");
    await chooseOption("Source", "Recorded by a person");
    await chooseOption("Assessment", "Not assessed");
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2028-04-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2028-06-30" } });
    await waitFor(() => expect(queriesTo(requests, breachesCall).at(-1)).toEqual({
      status: "Withdrawn", group: "PieRequirement", source: "Recorded", assessed: "false", from: "2028-04-01", to: "2028-06-30", page: "1", pageSize: "20",
    }));
    expect(Object.fromEntries(new URLSearchParams(router.state.location.search))).toEqual({
      status: "Withdrawn", group: "PieRequirement", source: "Recorded", assessed: "false", from: "2028-04-01", to: "2028-06-30",
    });
    expect(screen.getByText("Breaches that were outside on a day of this period.")).toBeInTheDocument();
  });

  it.each([
    ["?status=All", "All", {}],
    ["?status=Open", "Open", { status: "Open" }],
    ["?status=Ended", "Ended", { status: "Ended" }],
    ["?assessed=false", "Open and ended", { status: "Open,Ended", assessed: "false" }],
    ["?assessed=true", "Open and ended", { status: "Open,Ended", assessed: "true" }],
  ])("reads the filters of the address %s", async (search, status, sent) => {
    const { requests } = renderLimits(`${L}${search}`, withRows(breachRow()));
    await table();

    expect(screen.getByRole("combobox", { name: "Status" })).toHaveTextContent(new RegExp(`^${status}$`));
    expect(queriesTo(requests, breachesCall)).toEqual([{ ...sent, page: "1", pageSize: "20" }]);
  });

  it("says that the fund has no breach, and that none is in a filter", async () => {
    const { unmount } = renderLimits(L, withRows());
    expect(await screen.findByText("This fund has no breach.")).toBeInTheDocument();
    unmount();

    renderLimits(`${L}?status=Withdrawn`, withRows());
    expect(await screen.findByText("No breach is in this filter.")).toBeInTheDocument();
  });

  it("shows the message of a refused day at its field, and a read that failed in a sentence", async () => {
    const { unmount } = renderLimits(`${L}?from=2028-06-30&to=2028-04-01`, { [breachesCall]: () => problem(400, { errors: { From: ["From must not be after To."] } }) });
    const message = await screen.findByText("From must not be after To.");
    expect(message.closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("From"));
    unmount();

    renderLimits(L, { [breachesCall]: () => new Response("", { status: 500 }) });
    expect(await screen.findByText("The breaches could not be read.")).toBeInTheDocument();
  });

  it.each([["Open", {}], ["Closed", { status: "Closed", isActive: false }]])("offers a TenantAdmin to record a breach and the report on an %s fund (FL8)", async (_status, overrides) => {
    renderLimits(L, { [F]: limitedFund(overrides), ...withRows(breachRow()) });
    await table();

    expect(screen.getByRole("link", { name: "Record a breach" })).toHaveAttribute("href", `${L}/breaches/new`);
    expect(screen.getByRole("link", { name: "Limit Breach Report" })).toHaveAttribute("href", "/reports");
  });

  it("offers a ComplianceOfficer neither (FL8)", async () => {
    renderLimits(L, withRows(breachRow()), officer());
    await table();

    expect(screen.queryByRole("link", { name: "Record a breach" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Limit Breach Report" })).not.toBeInTheDocument();
  });
});
