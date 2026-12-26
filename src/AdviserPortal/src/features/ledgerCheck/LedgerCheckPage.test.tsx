import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { LedgerCheckPage } from "@/features/ledgerCheck/LedgerCheckPage";
import {
  check,
  checkPath,
  costDiffers,
  e2,
  fault,
  m1,
  noRow,
  tenant,
  tenantPath,
} from "@/features/ledgerCheck/ledgerFixtures";
import type { LedgerCheck } from "@/features/ledgerCheck/ledgerApi";
import { feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { fundId, fundName, ofFund } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

function path(request: Request) {
  return new URL(request.url).pathname;
}

function server(answer: LedgerCheck | Response | (() => Response | Promise<Response>), closedThrough: string | null = null): Handler {
  return (request) => {
    if (request.method === "GET" && path(request) === `/api${tenantPath}`) {
      return json(tenant(closedThrough));
    }
    if (request.method === "GET" && path(request) === `/api${checkPath}`) {
      if (typeof answer === "function") {
        return answer();
      }
      return answer instanceof Response ? answer : json(answer);
    }
    return undefined;
  };
}

function renderPage(handler: Handler, address = "/ledger-check", me = feeUser()) {
  return renderFees(
    me,
    [
      { path: "/ledger-check", element: <LedgerCheckPage /> },
      { path: "/elsewhere", element: <p>Elsewhere</p> },
    ],
    address,
    handler,
  );
}

describe("LedgerCheckPage", () => {
  beforeEach(() => {
    stubBrowser("/ledger-check");
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it("reads the Tenant item and then the check with its id, and shows the head (LC2, LC18)", async () => {
    let release: () => void = () => undefined;
    const pending = new Promise<void>((resolve) => {
      release = resolve;
    });
    const { requests } = renderPage(
      server(async () => {
        await pending;
        return json(check());
      }, "2026-03-31"),
    );

    expect(await screen.findByText("Checking the ledger…")).toBeInTheDocument();
    release();

    expect(await screen.findByText("Read 2026-11-29 15:10. 4 holdings, 4 accounts and 0 unit registers checked.")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Ledger check" })).toBeInTheDocument();
    expect(
      screen.getByText(
        "The check works out the cost of every holding again in date order and follows the cash of every account. It changes nothing.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByText("All accounts")).toBeInTheDocument();
    expect(screen.getByText("Closed through 2026-03-31 UTC.")).toBeInTheDocument();
    // adviser-portal-page-structure PS29: the records are the tab Replay records, not a link of the line under the note.
    const tabs = screen.getByRole("navigation", { name: "Ledger check pages" });
    expect(within(tabs).getAllByRole("link").map((link) => [link.textContent, link.getAttribute("href")])).toEqual([
      ["Check", "/ledger-check"],
      ["Replay records", "/ledger-replays"],
    ]);
    expect(within(tabs).getByRole("link", { name: "Check" })).toHaveAttribute("aria-current", "page");
    expect(screen.queryByRole("link", { name: "Ledger replay records" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Period close" })).toHaveAttribute("href", "/period-close");
    expect(requestsTo(requests, "GET", tenantPath)).toHaveLength(1);
    const checks = requestsTo(requests, "GET", checkPath);
    expect(checks).toHaveLength(1);
    expect(new URL(checks[0].url).search).toBe("");
    expect(requests.indexOf(requestsTo(requests, "GET", tenantPath)[0])).toBeLessThan(requests.indexOf(checks[0]));
    expect(requests.every((request) => new URL(request.url).pathname.startsWith("/api/"))).toBe(true);
  });

  it("says that no period is closed when the Tenant has no close date (LC2)", async () => {
    renderPage(server(check()));

    expect(await screen.findByText("No period is closed.")).toBeInTheDocument();
  });

  it("says that the ledger agrees and shows no table (LC2)", async () => {
    renderPage(server(check({ agrees: true, holdings: [], accounts: [] })));

    expect(
      await screen.findByText("The ledger agrees: no holding differs and no cash balance was below 0."),
    ).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });

  it("names the accounts whose units differ, and what to do (adviser-portal-managed-funds FU41)", async () => {
    renderPage(server(check({
      checked: { holdings: 1, accounts: 1, unitRegisters: 1 },
      holdings: [],
      accounts: [],
      unitRegisters: [{
        managedFund: { id: fundId, name: fundName }, instrument: { id: "d9", symbol: "EXBF" }, account: m1,
        registerUnits: 1250.5, holdingQuantity: 1000, difference: 250.5,
      }],
    })));

    expect(await screen.findByText("Read 2026-11-29 15:10. 1 holding, 1 account and 1 unit register checked.")).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Unit registers that differ" })).toBeInTheDocument();
    expect(
      screen.getByText(
        "The unit register of a fund and the holdings of its unit do not agree for these accounts. The price of the fund is held until they do. Tell the platform team: nothing on this page repairs it.",
      ),
    ).toBeInTheDocument();
    const table = screen.getByRole("table", { name: "Unit registers that differ" });
    expect(within(table).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Fund", "Unit", "Account", "Units on the register", "Units held", "Difference",
    ]);
    const row = within(table).getAllByRole("row")[1];
    expect(within(row).getAllByRole("cell").map((cell) => cell.textContent)).toEqual([fundName, "EXBF", "M1", "1,250.5000", "1,000.0000", "250.5000"]);
    expect(within(row).getByRole("link", { name: fundName })).toHaveAttribute("href", `/managed-funds/${fundId}`);
    expect(within(row).getByRole("link", { name: "M1" })).toHaveAttribute("href", `/accounts/${m1.id}`);
    expect(numericColumns(table)).toEqual(numericOnly(["Units on the register", "Units held", "Difference"]));
  });

  it("shows no section of unit registers with no difference, and names the fund of a fund account (adviser-portal-managed-funds FU41)", async () => {
    const account = { ...m1, customerId: null, ...ofFund };
    renderPage(server(check({ holdings: [costDiffers({ account })], accounts: [{ ...check().accounts[0], account }] })));

    const funds = await screen.findAllByRole("link", { name: fundName });
    expect(funds.map((link) => link.getAttribute("href"))).toEqual([`/managed-funds/${fundId}`, `/managed-funds/${fundId}`]);
    expect(screen.queryByRole("heading", { name: "Unit registers that differ" })).not.toBeInTheDocument();
  });

  it("reads the check again on Check again and on a new open of the page (LC3)", async () => {
    const { requests, router } = renderPage(server(check()));
    await screen.findByText("Read 2026-11-29 15:10. 4 holdings, 4 accounts and 0 unit registers checked.");

    fireEvent.click(screen.getByRole("button", { name: "Check again" }));
    await waitFor(() => expect(requestsTo(requests, "GET", checkPath)).toHaveLength(2));

    await router.navigate("/elsewhere");
    await screen.findByText("Elsewhere");
    await router.navigate("/ledger-check");
    await waitFor(() => expect(requestsTo(requests, "GET", checkPath)).toHaveLength(3));
  });

  it("groups the holdings by Account in the order of the answer, with their columns (LC4)", async () => {
    renderPage(
      server(
        check({
          holdings: [
            costDiffers(),
            costDiffers({ instrument: { ...costDiffers().instrument, id: "i9", symbol: "BB2", name: "Bravo Two" }, projectionAgrees: false, projection: { quantity: 230, cost: 1600 } }),
            noRow(),
          ],
          accounts: [],
        }),
      ),
    );

    const e2Group = await screen.findByRole("table", { name: "Holdings of E2" });
    const e4Group = screen.getByRole("table", { name: "Holdings of E4" });
    expect(screen.getAllByRole("table").map((table) => table.getAttribute("aria-label")).slice(0, 2)).toEqual([
      "Holdings of E2",
      "Holdings of E4",
    ]);
    expect(within(e2Group).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Instrument",
      "Status",
      "Stored",
      "Holdings row",
      "In date order",
      "Difference",
      "Sales that differ",
      "",
    ]);
    const rows = within(e2Group).getAllByRole("row").slice(1);
    const first = within(rows[0]).getAllByRole("cell").map((cell) => cell.textContent);
    expect(first.slice(0, 7)).toEqual([
      "BBBBravo Corp",
      "Cost differs",
      "230 / 1,581.25 USD",
      "230 / 1,581.25 USD",
      "230 / 1,495.00 USD",
      "86.25 USD too high",
      "2",
    ]);
    expect(within(rows[0]).getByRole("link", { name: "Records" })).toHaveAttribute(
      "href",
      `/ledger-replays?accountId=${e2.id}&instrumentId=${costDiffers().instrument.id}`,
    );
    const second = within(rows[1]).getAllByRole("cell").map((cell) => cell.textContent);
    expect(second[1]).toBe("Cost differsHoldings row differs from the legs");
    expect(within(rows[1]).getByText("230 / 1,600.00 USD")).toHaveClass("text-destructive");
    const e4Row = within(e4Group).getAllByRole("row")[1];
    expect(within(e4Row).getByText("No row")).toBeInTheDocument();
    expect(within(e4Row).getByText("450.00 USD too low")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "E2" })).toHaveAttribute("href", `/accounts/${e2.id}`);
  });

  it("shows a difference of 0 and none (LC4)", async () => {
    renderPage(server(check({ holdings: [costDiffers({ costDifference: 0 }), fault()], accounts: [] })));

    expect(await screen.findByText("0.00 USD")).toBeInTheDocument();
    const e3Row = within(screen.getByRole("table", { name: "Holdings of E3" })).getAllByRole("row")[1];
    expect(within(e3Row).getAllByRole("cell")[5].textContent).toBe("—");
  });

  it("shows a fault with its step, its label and a link to the Transaction, and a walk with no cost (LC5)", async () => {
    renderPage(server(check({ holdings: [fault()], accounts: [] })));

    const table = await screen.findByRole("table", { name: "Holdings of E3" });
    const row = within(table).getAllByRole("row")[1];
    expect(within(row).getByText("Fault at step 1: A sale or a transfer out with nothing held")).toHaveClass(
      "text-destructive",
    );
    expect(within(row).getByRole("link", { name: "Open" })).toHaveAttribute(
      "href",
      "/transactions/t3000002-0000-0000-0000-000000000002",
    );
    expect(within(row).getByText("30 / Not known")).toBeInTheDocument();
  });

  it.each([
    ["NegativeQuantity", "The quantity is below 0"],
    ["NegativeCost", "The cost is below 0"],
    ["CostWithoutQuantity", "Cost is left with no quantity"],
  ])("labels the fault %s (LC5)", async (kind, label) => {
    renderPage(server(check({ holdings: [fault({ fault: { ...fault().fault!, kind, sequence: 2 } })], accounts: [] })));

    expect(await screen.findByText(`Fault at step 2: ${label}`)).toBeInTheDocument();
  });

  it("has numeric cells in the count of sales that differ and in the figures of the steps (adviser-portal-page-pass PP4)", async () => {
    renderPage(server(check({ holdings: [costDiffers()], accounts: [] })));

    const holdings = await screen.findByRole("table", { name: "Holdings of E2" });
    expect(numericColumns(holdings)).toEqual(numericOnly(["Sales that differ"]));
    fireEvent.click(screen.getByRole("button", { name: "Show the 2 steps" }));
    const steps = screen.getByRole("table", { name: "Steps of BBB in E2" });
    expect(numericColumns(steps)).toEqual(numericOnly(["Quantity", "Stored cost", "Should carry", "Quantity after", "Cost after"]));
  });

  it("shows the steps of a holding when opened, every one with its marks (LC7)", async () => {
    renderPage(server(check({ holdings: [costDiffers(), fault()], accounts: [] })));

    await screen.findByRole("table", { name: "Holdings of E2" });
    expect(screen.queryByRole("table", { name: "Steps of BBB in E2" })).not.toBeInTheDocument();
    expect(screen.getByText("2 legs of a reversed transaction and its reversal are left out.")).toBeInTheDocument();

    fireEvent.click(screen.getAllByRole("button", { name: "Show the 2 steps" })[0]);
    const steps = screen.getByRole("table", { name: "Steps of BBB in E2" });
    expect(within(steps).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Step",
      "Booked",
      "Type",
      "Transaction",
      "Quantity",
      "Stored cost",
      "Should carry",
      "Quantity after",
      "Cost after",
      "Note",
    ]);
    const rows = within(steps).getAllByRole("row").slice(1);
    expect(within(rows[0]).getAllByRole("cell").map((cell) => cell.textContent)).toEqual([
      "1",
      "2026-03-02 14:00",
      "Buy",
      "Open",
      "100",
      "1,000.00 USD",
      "—",
      "100",
      "1,000.00 USD",
      "",
    ]);
    expect(within(rows[1]).getAllByRole("cell").map((cell) => cell.textContent)).toEqual([
      "2",
      "2026-03-10 14:00",
      "Sell",
      "Open",
      "-40",
      "-400.00 USD",
      "-520.00 USD",
      "160",
      "2,077.1429 USD",
      "Differs",
    ]);
    expect(within(rows[1]).getByRole("link", { name: "Open" })).toHaveAttribute(
      "href",
      "/transactions/t2000002-0000-0000-0000-000000000002",
    );

    fireEvent.click(screen.getByRole("button", { name: "Show the 2 steps" }));
    const faultSteps = within(screen.getByRole("table", { name: "Steps of CCC in E3" })).getAllByRole("row").slice(1);
    const faultCells = within(faultSteps[0]).getAllByRole("cell").map((cell) => cell.textContent);
    expect(faultCells[8]).toBe("—");
    expect(faultCells[9]).toBe("Fault");
  });

  it("sends accountId, says the scope and links back to all accounts (LC11)", async () => {
    const { requests } = renderPage(server(check({ accountId: e2.id, holdings: [costDiffers()], accounts: [] })), `/ledger-check?accountId=${e2.id}`);

    expect(await screen.findByText("Account E2 only")).toBeInTheDocument();
    const checks = requestsTo(requests, "GET", checkPath);
    expect(new URL(checks[0].url).searchParams.get("accountId")).toBe(e2.id);
    expect(screen.getByRole("link", { name: "All accounts" })).toHaveAttribute("href", "/ledger-check");
    expect(screen.getByRole("link", { name: "Only this account" })).toHaveAttribute("href", `/ledger-check?accountId=${e2.id}`);
  });

  it("leaves out an accountId that is not a GUID (LC11)", async () => {
    const { requests } = renderPage(server(check()), "/ledger-check?accountId=not-a-guid");

    await screen.findByText("Read 2026-11-29 15:10. 4 holdings, 4 accounts and 0 unit registers checked.");
    expect(screen.getByText("All accounts")).toBeInTheDocument();
    expect(new URL(requestsTo(requests, "GET", checkPath)[0].url).search).toBe("");
  });

  it("shows the sentence of a 404 (LC11)", async () => {
    renderPage(server(problem(404, { title: "Not found" })), `/ledger-check?accountId=${e2.id}`);

    expect(await screen.findByText("The account was not found.")).toBeInTheDocument();
  });

  it("shows the sentence of a 403 and of any other failure, and has no Repair action (LC12)", async () => {
    const { requests } = renderPage(server(problem(403, {})));

    expect(await screen.findByText("Only a firm administrator can see the ledger check.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /repair/i })).not.toBeInTheDocument();
    expect(requests.some((request) => request.method === "POST")).toBe(false);
  });

  it("shows the sentence of a failed read with Check again (LC12)", async () => {
    renderPage(server(problem(500, {})));

    expect(await screen.findByText("The ledger check could not be read. Try again.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Check again" })).toBeInTheDocument();
  });

  it("offers no Repair action next to a cost that differs (LC12)", async () => {
    const { requests } = renderPage(server(check()));

    await screen.findByRole("table", { name: "Holdings of E2" });
    expect(screen.queryByRole("button", { name: /repair/i })).not.toBeInTheDocument();
    expect(requests.some((request) => request.method === "POST")).toBe(false);
  });
});
