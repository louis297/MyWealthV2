import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { formatInstant } from "@/shared/time/instant";
import { officer } from "@/test/complianceOfficer";
import { feeUser } from "@/test/fees";
import { F, fund, page, pathOf, queriesTo, renderFund, tableRows, unit } from "@/test/managedFunds";
import { A, customerId, dealingFund, dealingSettlement, instruction, instructionId, otherFund, redemption, settlementId } from "@/test/unitDealing";

const path = `${F}/dealing`;
const settlements = `${F}/dealing-settlements`;
const answers = (overrides: Record<string, unknown> = {}) => ({
  [F]: fund({ unit: { ...unit, waitingInstructions: 2 } }),
  "/dealing-funds": page([otherFund(), dealingFund()]),
  "/dealing-instructions": page([instruction(), redemption({ id: "d-2", form: "Units", requestedUnits: 250.25 })]),
  [settlements]: page([dealingSettlement()]),
  ...overrides,
});

describe("The tab Dealing of a fund (adviser-portal-fund-dealing UD20, UD21)", () => {
  it.each([
    ["a TenantAdmin", feeUser()],
    ["a ComplianceOfficer", officer()],
  ])("is the fifth tab for %s, and says what the next instruction would get", async (_who, me) => {
    renderFund(path, answers(), me);

    expect(await screen.findByText(
      `An instruction entered now gets the price of 2026-12-29, with a cut-off at ${formatInstant("2026-12-29T02:00:00Z")}.`,
    )).toBeInTheDocument();
    expect(screen.getByText("Dealt through 2026-12-24.")).toBeInTheDocument();
    const tabs = within(screen.getByRole("navigation", { name: "Fund pages" })).getAllByRole("link");
    expect(tabs.map((tab) => tab.textContent).slice(3, 6)).toEqual(["Register", "Dealing", expect.any(String)]);
    expect(tabs[4]).toHaveAttribute("href", path);
    expect(tabs[4]).toHaveAttribute("aria-current", "page");
  });

  it("lists the instructions that wait, under their number", async () => {
    const { requests } = renderFund(path, answers());

    expect(tableRows(await screen.findByRole("table", { name: "Waiting instructions" }))).toEqual([
      ["Entered", "Kind", "Customer", "Account", "Asked for", "Pricing day"],
      [formatInstant("2026-12-23T20:15:00Z"), "Application", "Mia Robinson", "Mia units", "1,000.00 NZD", "2026-12-24"],
      [formatInstant("2026-12-23T20:15:00Z"), "Redemption", "Mia Robinson", "Mia units", "250.2500 units", "2026-12-24"],
    ]);
    expect(screen.getByText("2 instructions wait for a price.")).toBeInTheDocument();
    const row = within(screen.getByRole("table", { name: "Waiting instructions" }).querySelectorAll("tbody tr")[0] as HTMLElement);
    expect(row.getAllByRole("link").map((link) => link.getAttribute("href"))).toEqual([
      `/dealing-instructions/${instructionId}`, `/customers/${customerId}`, A,
    ]);
    expect(queriesTo(requests, "/dealing-instructions")).toEqual([
      { managedFundId: F.split("/").at(-1), status: "Waiting", page: "1", pageSize: "20" },
    ]);
  });

  it("lists the open dealing settlements, and the completed ones when asked", async () => {
    const { requests } = renderFund(path, answers({
      [settlements]: page([
        dealingSettlement({ direction: "Redemptions", status: "PaymentFailed", failure: "PaymentRejected" }),
        dealingSettlement({ id: "s-2" }),
      ]),
    }));

    const table = await screen.findByRole("table", { name: "Dealing settlements" });
    expect(tableRows(table)).toEqual([
      ["Pricing day", "Direction", "Amount", "Instructions", "Reference", "Status"],
      ["2026-12-22", "Redemptions: the fund pays the client money account", "1,500.00 NZD", "2", "DS-0A1B2C3D4E5F", "Payment failedThe bank rejected the payment"],
      ["2026-12-22", "Applications: the client money account pays the fund", "1,500.00 NZD", "2", "DS-0A1B2C3D4E5F", "Paid, not yet received"],
    ]);
    expect(within(table).getAllByRole("link")[0]).toHaveAttribute("href", `${path}/settlements/${settlementId}`);
    expect(within(table).getByText("Payment failed")).toHaveAttribute("data-tone", "attention");
    expect(screen.getByText(
      "One payment moves the money of all the applications, and one that of all the redemptions, of a pricing day between the client money account and the fund's bank account.",
    )).toBeInTheDocument();
    const box = screen.getByLabelText("Show completed");
    expect(box).not.toBeChecked();
    fireEvent.click(box);
    await waitFor(() => expect(queriesTo(requests, settlements)).toEqual([
      { open: "true", page: "1", pageSize: "20" },
      { page: "1", pageSize: "20" },
    ]));
  });

  it("names a settlement of a compensation, with no number of instructions (adviser-portal-fund-pricing-errors PE33)", async () => {
    renderFund(path, answers({
      [settlements]: page([dealingSettlement({ direction: "Compensation", instructionCount: 0 }), dealingSettlement({ id: "s-2", instructionCount: 0 })]),
    }));

    const [, compensation, applications] = tableRows(await screen.findByRole("table", { name: "Dealing settlements" }));
    expect([compensation[1], compensation[3]]).toEqual(["Compensation: the fund pays the client money account", ""]);
    expect(applications[3]).toBe("0");
  });

  it("says that nothing waits, that no settlement is open and that a closed fund takes no instruction", async () => {
    renderFund(path, answers({
      [F]: fund({ status: "Closed" }), "/dealing-funds": page([]), "/dealing-instructions": page([]), [settlements]: page([]),
    }));

    expect(await screen.findByText("A closed fund takes no instruction.")).toBeInTheDocument();
    expect(await screen.findByText("No instruction waits.")).toBeInTheDocument();
    expect(await screen.findByText("No dealing settlement is open.")).toBeInTheDocument();
  });

  it("says that nobody can deal in a fund with no unit, and reads nothing", async () => {
    const { requests } = renderFund(path, { [F]: fund({ unit: null }) });

    expect(await screen.findByText("This fund has no unit, so nobody can deal in it.")).toBeInTheDocument();
    expect(requests.map(pathOf).filter((asked) => /dealing/.test(asked))).toEqual([]);
  });
});
