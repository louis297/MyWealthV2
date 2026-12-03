import { screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { accountA, accountSchedule, custodialAccount } from "@/test/advisoryFees";
import { adviser, feeUser, json, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { accountPageRoute } from "@/test/accountPage";

const routes = [accountPageRoute];
const path = `/accounts/${accountA}`;
/** adviser-portal-page-structure PS14: the summary of FA19 and FA20 is at the head of the tab Advisory fee. */
const feeTab = `/accounts/${accountA}/advisory-fee`;

const belowZeroLine =
  "Below 0: the unpaid advisory fee is more than the cash that is not reserved. Nothing can be withdrawn or spent until the fee is paid or waived. Cash coming in is still booked.";
const accruedNote =
  "The daily run adds each day two days later, when the value of that day is stored. A month is billed by the run of the 2nd of the next month (UTC).";
const unpaidOwn =
  "The next daily run takes it from cash that is not reserved. Sell a holding, or ask the customer to pay in.";
const unpaidAssigned =
  "The next daily run takes it from cash that is not reserved. This account follows a portfolio: start a rebalance, and its plan sells enough to pay the fee.";

function serve(
  account: Record<string, unknown>,
  options: { schedule?: unknown; assignment?: unknown } = {},
): Handler {
  return (request) => {
    const url = new URL(request.url);
    if (request.method !== "GET") {
      return undefined;
    }
    if (url.pathname === `/api/accounts/${accountA}`) {
      return json(account);
    }
    if (url.pathname === `/api/accounts/${accountA}/holdings`) {
      return json({ items: [] });
    }
    if (url.pathname === `/api/accounts/${accountA}/advisory-fee-schedule`) {
      return json(options.schedule ?? accountSchedule);
    }
    if (url.pathname === `/api/accounts/${accountA}/portfolio` && options.assignment) {
      return json(options.assignment);
    }
    return undefined;
  };
}

/** The value of the detail labelled `label`. */
function detail(label: string) {
  return screen.getByText(label, { selector: "dt" }).nextElementSibling as HTMLElement;
}

/** The summary at the head of the tab Advisory fee (FA19, FA20). */
async function section() {
  await screen.findByRole("heading", { name: "Charges" });
  const summary = await waitFor(() => {
    const card = document.querySelector("[data-slot=advisory-fee-summary]");
    expect(card).not.toBeNull();
    return card as HTMLElement;
  });
  return within(summary);
}

function noSummary() {
  return document.querySelector("[data-slot=advisory-fee-summary]") === null;
}

function scheduleReads(requests: Request[]) {
  return requestsTo(requests, "GET", `/accounts/${accountA}/advisory-fee-schedule`);
}

describe("the advisory fee on the account page and its tab (adviser-portal-advisory-fees FA18–FA20; page structure PS14)", () => {
  beforeEach(() => {
    stubBrowser(path);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("shows the unpaid fee among the cash figures and explains Available below 0 (FA18)", async () => {
    renderFees(feeUser(), routes, path, serve(custodialAccount()));

    await screen.findByText("Advisory fee unpaid", { selector: "dt" });
    const labels = [...document.querySelectorAll("dt")].map((item) => item.textContent);
    expect(labels.indexOf("Advisory fee unpaid")).toBe(labels.indexOf("Available") - 1);
    expect(detail("Advisory fee unpaid")).toHaveTextContent("195.89 NZD");
    expect(detail("Available")).toHaveTextContent("-195.89 NZD");
    expect(detail("Available")).toHaveTextContent(belowZeroLine);
    expect(detail("Available to withdraw")).toHaveTextContent("0.00 NZD");
  });

  it("shows no line once Available is 0 or above, after the deposit of A (FA18)", async () => {
    renderFees(feeUser(), routes, path, serve(custodialAccount({ cashBalance: 1000, availableCash: 804.11, withdrawableCash: 804.11 })));

    await screen.findByText("Advisory fee unpaid", { selector: "dt" });
    expect(detail("Available")).toHaveTextContent("804.11 NZD");
    expect(screen.queryByText(belowZeroLine)).not.toBeInTheDocument();
  });

  it("shows neither the row nor the section on an External account, and sends no schedule read (FA18, FA19, FA35)", async () => {
    const { requests } = renderFees(
      feeUser(),
      routes,
      path,
      serve({ ...custodialAccount({ custodyMode: "External", unpaidAdvisoryFee: 0, availableCash: 0, advisoryFeeAccruedThrough: null }) }),
    );

    await screen.findByText(/^Cash( balance)?$/, { selector: "dt" });
    expect(screen.queryByText("Advisory fee unpaid")).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Advisory fee" })).not.toBeInTheDocument();
    expect(scheduleReads(requests)).toHaveLength(0);
  });

  it("shows the rate that applies today, the later rates and the link on an Open account (FA19)", async () => {
    renderFees(feeUser(), routes, feeTab, serve(custodialAccount()));

    const fee = await section();
    const rate = await fee.findByRole("link", { name: "1% to 500,000.00 · 0.75% above, a year, since 2027-01-18" });
    expect(rate).toHaveAttribute("href", "/fees/advisory/sch-current");
    expect(
      fee.getByRole("link", { name: "From 2027-02-08: 0.9% to 500,000.00 · 0.7% to 1,000,000.00 · 0.5% above" }),
    ).toHaveAttribute("href", "/fees/advisory/sch-later");
    // The tab is the page of the charges, so the link to it goes.
    expect(screen.queryByRole("link", { name: "Charges and daily amounts" })).not.toBeInTheDocument();
  });

  it("says the account is not charged when no schedule applies today (FA19)", async () => {
    renderFees(feeUser(), routes, feeTab, serve(custodialAccount(), { schedule: { ...accountSchedule, current: null } }));

    const fee = await section();
    expect(await fee.findByText("No advisory fee schedule in NZD. This account is not charged.")).toBeInTheDocument();
  });

  it("shows the accrued amount with its day and note, and the unpaid sentence of an account without a portfolio (FA20)", async () => {
    renderFees(
      feeUser(),
      routes,
      feeTab,
      serve(custodialAccount({ accruedAdvisoryFee: 98.5536, advisoryFeeAccruedThrough: "2027-05-18" })),
    );

    const fee = await section();
    expect(await fee.findByText("98.5536 NZD up to 2027-05-18")).toBeInTheDocument();
    expect(fee.getByText(accruedNote)).toBeInTheDocument();
    expect(fee.getByText("195.89 NZD")).toBeInTheDocument();
    expect(fee.getByText(unpaidOwn)).toBeInTheDocument();
  });

  it("names the rebalance on an account that follows a portfolio, as F (FA20)", async () => {
    renderFees(
      adviser(),
      routes,
      feeTab,
      serve(custodialAccount(), { assignment: { accountId: accountA, portfolioId: "p1", status: "Active", rebalance: null } }),
    );

    const fee = await section();
    expect(await fee.findByText(unpaidAssigned)).toBeInTheDocument();
  });

  it("says a closing account is not charged and sends no schedule read (FA19)", async () => {
    const { requests } = renderFees(
      feeUser(),
      routes,
      feeTab,
      serve(
        custodialAccount({
          unpaidAdvisoryFee: 0,
          availableCash: 0,
          closure: { id: "cl-1", status: "InProgress", payoutAmount: 100, withdrawalId: null, requestedAt: "2027-05-20T01:10:00Z", completedAt: null },
        }),
      ),
    );

    const fee = await section();
    expect(fee.getByText("Not charged while the account is being closed.")).toBeInTheDocument();
    expect(scheduleReads(requests)).toHaveLength(0);
  });

  it("says a Closed account is not charged (FA19)", async () => {
    const { requests } = renderFees(
      feeUser(),
      routes,
      feeTab,
      serve(custodialAccount({ status: "Closed", unpaidAdvisoryFee: 0, availableCash: 0 })),
    );

    const fee = await section();
    expect(fee.getByText("A closed account is not charged.")).toBeInTheDocument();
    expect(scheduleReads(requests)).toHaveLength(0);
  });

  it("shows no section when there is nothing to say (FA19)", async () => {
    const { requests } = renderFees(
      feeUser(),
      routes,
      feeTab,
      serve(custodialAccount({ unpaidAdvisoryFee: 0, availableCash: 0, advisoryFeeAccruedThrough: null }), {
        schedule: { currency: "NZD", current: null, upcoming: [] },
      }),
    );

    await waitFor(() => expect(scheduleReads(requests)).toHaveLength(1));
    await screen.findByRole("heading", { name: "Charges" });
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(noSummary()).toBe(true);
  });

  it("shows no section on a Closed account that was never accrued (FA19)", async () => {
    renderFees(
      feeUser(),
      routes,
      feeTab,
      serve(custodialAccount({ status: "Closed", unpaidAdvisoryFee: 0, availableCash: 0, advisoryFeeAccruedThrough: null })),
    );

    await screen.findByRole("heading", { name: "Charges" });
    expect(noSummary()).toBe(true);
  });
});
