import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { appRoutes } from "@/app/router";
import { advicePath, adviceReads, adviceWorld, assessmentId } from "@/test/advice";
import { customer, customerId, noRecord, notApprovedReview, renderPortal, sent, tenant, evidence } from "@/test/dueDiligence";
import { feeUser, json } from "@/test/fees";
import { givenId, recordReads, recordRoute, recordWorld } from "@/test/adviceRecords";
import * as officerWorld from "@/test/complianceOfficer";
import {
  accrual, accruals, expense, expenses, payment, paymentRecord, payments, pendingRate, proposed, rate, rates,
} from "@/test/fundCharges";
import {
  F, fund, fundAccountId, fundId, fundName, fundReads, page as pageOf, settingsRow, unit, unitPrice, unitPriceRecord, valuation,
} from "@/test/managedFunds";
import * as limits from "@/test/fundLimits";
import * as fundTax from "@/test/fundTax";
import * as updates from "@/test/fundUpdates";
import * as pricingErrors from "@/test/pricingErrors";
import { dealingFund, dealingSettlement, instruction, instructionDetail, instructionId, settlementDetail, settlementId } from "@/test/unitDealing";
import { disclosureReads, disclosureWorld, firstLineId, noAdviserStatement, nothingGiven } from "@/test/disclosure";

/** compliance-role R23: the routes of the Adviser Portal for a ComplianceOfficer. */
const officer = () =>
  feeUser({ id: "44444444-4444-4444-4444-444444444444", name: "Morgan Reid", role: "complianceOfficer" });

const register = {
  id: "4c9e7b15-2a6d-4f83-b1c7-8e3f0d5a2acc",
  code: "due-diligence-register",
  name: "Due Diligence Register",
  function: "A register of the due diligence of every customer of the firm.",
  scope: "Tenant",
  allowedTriggers: ["manual", "scheduled"],
  everyCustomer: false,
};

function page<T>(items: T[]) {
  return json({ items, page: 1, pageSize: 20, totalCount: items.length });
}

function handler(request: Request) {
  if (request.method !== "GET") {
    return undefined;
  }
  const url = new URL(request.url);
  const path = url.pathname;
  if (path === "/api/users/me") {
    return json(officer());
  }
  if (path.startsWith("/api/tenants/by-code/")) {
    return json(tenant);
  }
  if (path === "/api/users/customers") {
    return page([customer]);
  }
  if (path === `/api/users/customers/${customerId}`) {
    return json(customer);
  }
  if (path === `/api/users/customers/${customerId}/due-diligence`) {
    return json(noRecord);
  }
  if (path === `/api/users/customers/${customerId}/due-diligence/evidence`) {
    return json(evidence());
  }
  if (path === `/api/users/customers/${customerId}/due-diligence/submissions`) {
    return page([]);
  }
  if (path === "/api/reports") {
    return json(url.searchParams.get("scope") === "Tenant" ? [register] : []);
  }
  if (path === "/api/reports/schedules") {
    return json([]);
  }
  if (path === "/api/reports/executions") {
    return page([]);
  }
  if (path === "/api/screening-hits" || path === "/api/review-reasons" || path === "/api/monitoring-alerts" || path === "/api/advice-review-reasons" || path === "/api/suspicion-records" || path === "/api/reliance-arrangements") {
    return page([]);
  }
  if (path === `/api/users/customers/${customerId}/due-diligence/review`) {
    return json(notApprovedReview);
  }
  return undefined;
}

describe("a ComplianceOfficer in the Adviser Portal (compliance-role R23)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it("lands on /customers after sign-in", async () => {
    const { router } = renderPortal(officer(), appRoutes, "/", handler);

    await waitFor(() => expect(router.state.location.pathname).toBe("/customers"), { timeout: 3000 });
  });

  it.each([
    "/dashboard",
    "/accounts",
    "/advisers",
    "/transactions",
    "/withdrawals",
    "/customers/new",
    `/customers/${customerId}/edit`,
    `/customers/${customerId}/performance`,
    `/customers/${customerId}/tax`,
    `/customers/${customerId}/reports`,
    `/customers/${customerId}/accounts/new`,
    "/reports/batches",
    // adviser-portal-compliance-officer-accounts CO6: the lists and every route the cut does not name.
    "/transfers",
    "/orders",
    "/adjustments",
    "/nominated-bank-accounts",
    "/portfolios",
    `/accounts/${officerWorld.custodialId}/close`,
  ])("shows /forbidden on %s", async (path) => {
    renderPortal(officer(), appRoutes, path, handler);

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
  });

  it("lists the customers of the whole firm, without the filter by Adviser and without New customer", async () => {
    const { requests } = renderPortal(officer(), appRoutes, "/customers", handler);

    expect(await screen.findByRole("link", { name: customer.name })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "New customer" })).not.toBeInTheDocument();
    expect(screen.queryByLabelText("Adviser")).not.toBeInTheDocument();
    expect(sent(requests)).not.toContain("GET /users/advisers");
  });

  it("opens /customers/:id on the tab Due diligence, first of four, with no Edit and no Disable (adviser-portal-compliance-officer-accounts CO1; adviser-portal-advice AV1)", async () => {
    const { router } = renderPortal(officer(), appRoutes, `/customers/${customerId}`, handler);

    const tabs = await screen.findByRole("navigation", { name: "Customer pages" }, { timeout: 3000 });
    expect(within(tabs).getAllByRole("link").map((link) => link.textContent)).toEqual(["Due diligence", "Advice", "Accounts", "Bank accounts"]);
    await waitFor(() => expect(router.state.location.pathname).toBe(`/customers/${customerId}/due-diligence`));
    expect(screen.queryByRole("link", { name: "Edit" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Disable" })).not.toBeInTheDocument();
  });

  it("reads the tab Advice and the page of an assessment with no action (adviser-portal-advice AV15)", async () => {
    const { router, requests } = renderPortal(officer(), appRoutes, advicePath, (request) => adviceReads(adviceWorld())(request) ?? handler(request));

    expect(await screen.findByText("Every part holds something.", undefined, { timeout: 3000 })).toBeInTheDocument();
    expect(await screen.findByText("Risk profile: Balanced")).toBeInTheDocument();
    for (const name of ["Start the fact find", "Edit the fact find", "Record an assessment"]) {
      expect(screen.queryByRole("link", { name })).not.toBeInTheDocument();
    }
    await router.navigate(`${advicePath}/risk-profile/assessments/${assessmentId}`);
    expect(await screen.findByRole("heading", { name: "Assessment of 2026-12-23" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Withdraw" })).not.toBeInTheDocument();
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it.each(["/fact-find/edit", "/risk-profile/new"])(
    "says on %s that the role reads and does not change, and sends no call of the form (adviser-portal-advice AV15)",
    async (form) => {
      const { requests } = renderPortal(officer(), appRoutes, `${advicePath}${form}`, handler);

      expect(await screen.findByText("Your role reads this and does not change it.", undefined, { timeout: 3000 })).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: /^(Save|Record|Work out)$/ })).not.toBeInTheDocument();
      expect(sent(requests).filter((call) => /fact-find|risk-|currencies/.test(call))).toEqual([]);
    },
  );

  it("opens /reports with the tabs Reports, Schedules and History and lists the register", async () => {
    const { requests } = renderPortal(officer(), appRoutes, "/reports", handler);

    const tabs = await screen.findByRole("navigation", { name: /report/i }, { timeout: 3000 });
    expect(within(tabs).getAllByRole("link").map((link) => link.textContent)).toEqual(["Reports", "Schedules", "History"]);
    expect(await screen.findByText("Due Diligence Register")).toBeInTheDocument();
    // The role holds no reports.book.*: no call of the Book scope, which would answer 403.
    expect(requests.map((request) => request.url).filter((url) => url.includes("scope=Book"))).toEqual([]);
  });

  it("opens /screening-hits, the item Screening hits of the group Compliance (adviser-portal-due-diligence-screening SC1)", async () => {
    renderPortal(officer(), appRoutes, "/screening-hits", handler);

    expect(await screen.findByRole("heading", { level: 1, name: "Screening hits" }, { timeout: 3000 })).toBeInTheDocument();
    const group = screen.getByRole("group", { name: "Compliance" });
    expect(within(group).getByRole("link", { name: /^Screening hits/ })).toHaveAttribute("aria-current", "page");
  });

  it("opens /disclosure-statement, the one item of the group Firm setup (adviser-portal-disclosure DS1)", async () => {
    renderPortal(officer(), appRoutes, "/disclosure-statement", (request) => disclosureReads(disclosureWorld())(request) ?? handler(request));

    expect(await screen.findByRole("heading", { level: 1, name: "Disclosure statement" }, { timeout: 3000 })).toBeInTheDocument();
    const group = await screen.findByRole("group", { name: "Firm setup" });
    expect(within(group).getAllByRole("link").map((link) => link.textContent)).toEqual(["Disclosure statement"]);
    expect(within(group).getByRole("link")).toHaveAttribute("aria-current", "page");
  });

  it("opens /advice-reviews, the item Advice reviews of the group Customers and accounts (adviser-portal-advice-records AR38)", async () => {
    renderPortal(officer(), appRoutes, "/advice-reviews", handler);

    expect(await screen.findByRole("heading", { level: 1, name: "Advice reviews" }, { timeout: 3000 })).toBeInTheDocument();
    const group = screen.getByRole("group", { name: "Customers and accounts" });
    expect(within(group).getByRole("link", { name: /^Advice reviews/ })).toHaveAttribute("aria-current", "page");
  });

  it("opens /review-reasons, the item Review reasons of the group Compliance (adviser-portal-due-diligence-review RV1)", async () => {
    renderPortal(officer(), appRoutes, "/review-reasons", handler);

    expect(await screen.findByRole("heading", { level: 1, name: "Review reasons" }, { timeout: 3000 })).toBeInTheDocument();
    const group = screen.getByRole("group", { name: "Compliance" });
    expect(within(group).getByRole("link", { name: /^Review reasons/ })).toHaveAttribute("aria-current", "page");
  });

  it.each([
    ["/monitoring-alerts", "Alerts"],
    ["/suspicion-records", "Suspicion records"],
    ["/reliance-arrangements", "Reliance arrangements"],
  ])("opens %s, an item of the group Compliance (adviser-portal-account-monitoring AM1; reliance RL1)", async (path, name) => {
    renderPortal(officer(), appRoutes, path, handler);

    expect(await screen.findByRole("heading", { level: 1, name }, { timeout: 3000 })).toBeInTheDocument();
    const group = screen.getByRole("group", { name: "Compliance" });
    expect(within(group).getByRole("link", { name: new RegExp(`^${name}`) })).toHaveAttribute("aria-current", "page");
  });

  it("opens the Review page of a Customer under the tab Due diligence (adviser-portal-due-diligence-review, Session)", async () => {
    renderPortal(officer(), appRoutes, `/customers/${customerId}/due-diligence/review`, handler);

    expect(
      await screen.findByText("This customer has no approved due diligence record. A review is of an approved record.", {}, { timeout: 3000 }),
    ).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("opens the form of a new party under the tab Due diligence (adviser-portal-due-diligence-entities Routes)", async () => {
    renderPortal(officer(), appRoutes, `/customers/${customerId}/due-diligence/parties/new?kind=person`, handler);

    expect(await screen.findByRole("heading", { name: "Add a person" }, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("opens the form of a link under the tab Due diligence (adviser-portal-due-diligence-identity-checks Routes)", async () => {
    renderPortal(officer(), appRoutes, `/customers/${customerId}/due-diligence/verifications/7e700000-0000-0000-0000-000000000020/link`, handler);

    expect(await screen.findByText("This verification has no open link.", {}, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });

  it("opens the form of an identity check under the tab Due diligence (adviser-portal-due-diligence-identity-checks Routes)", async () => {
    renderPortal(officer(), appRoutes, `/customers/${customerId}/due-diligence/identity-checks/new`, handler);

    expect(await screen.findByText("Record the particulars first. Evidence belongs to a record.", {}, { timeout: 3000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
  });
});

describe("the pages of a managed fund for a ComplianceOfficer (adviser-portal-managed-funds FU1, FU30; adviser-portal-fund-charges FC16)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  /** A fund on which a TenantAdmin has every action of the cut: a currency with no account, a held price and a row not in effect yet. */
  const heldDate = "2026-12-23";
  const ofFund = fund({ accounts: [{ id: fundAccountId, currency: "NZD", name: "Example Balanced Fund NZD", status: "Open" }], unit: { ...unit, heldDate } });
  const reads = fundReads({
    "/managed-funds": pageOf([ofFund]),
    [F]: ofFund,
    [`${F}/valuations`]: pageOf([valuation()]),
    [`${F}/valuations/2026-12-24`]: { ...valuation(), managedFundId: "x", lines: [], valuedAt: "2026-12-26T13:02:00Z" },
    [`${F}/unit-prices`]: pageOf([unitPrice({ date: heldDate, status: "Held", price: null, holdReasons: ["RegisterDiffers"] })]),
    [`${F}/unit-prices/${heldDate}`]: unitPriceRecord({
      status: "Held", price: null, holdReasons: ["RegisterDiffers"], allowed: ["Release", "StateValue", "PassOver"],
      statedValue: {
        netAssetValue: 1, price: 1, movePercent: 1, reason: "Checked", statedBy: { id: "x", name: "Ann Other" }, statedAt: "2026-12-25T20:00:00Z",
      },
    }),
    [`${F}/unit-register`]: { managedFundId: "x", date: null, unitsOnIssue: 0, items: [], page: 1, pageSize: 20, totalCount: 0 },
    [`${F}/unit-pricing-settings`]: pageOf([settingsRow(), settingsRow({ id: "s-2", effectiveFrom: "2027-02-01", state: "Pending" })]),
    // adviser-portal-fund-charges FC16: a rate not in effect yet, a proposed and an approved expense, and a payment that waits for cash.
    [rates]: pageOf([rate(), pendingRate()]),
    [expenses]: pageOf([proposed({ id: "e-3" }), expense()]),
    [`${expenses}/e-3`]: proposed({ id: "e-3" }),
    [`${expenses}/e-1`]: expense(),
    [accruals]: pageOf([accrual()]),
    [payments]: pageOf([payment()]),
    [`${payments}/p-1`]: paymentRecord(payment()),
  });
  const world = (request: Request) => reads(request) ?? handler(request);
  const actions =
    /^(New fund|Edit|Close|Reopen|Set up the units|Open an account|Release .*|State a value|Approve .*|Withdraw .*|Pass the day over|New settings from a day|New rate from a day|New expense|Approve|Stop|Pay.*|Remove|Save)$/;

  it.each([
    ["/managed-funds", "Funds", fundName],
    [F, fundName, "Where the assets are held"],
    [`${F}/valuations`, fundName, "2026-12-24"],
    [`${F}/valuations/2026-12-24`, fundName, "Fund valuation of 2026-12-24"],
    [`${F}/unit-prices`, fundName, heldDate],
    [`${F}/unit-prices/${heldDate}`, fundName, "This price is held"],
    [`${F}/register`, fundName, "Nobody holds a unit of this fund."],
    [`${F}/settings`, fundName, "Not yet in effect"],
    [`${F}/charges`, fundName, "Waiting for cash in the fund"],
    [`${F}/charges/expenses/e-3`, fundName, "Proposed, waits for a second person"],
    [`${F}/charges/expenses/e-1`, fundName, "Waiting for cash in the fund"],
    [`${F}/charges/payments/p-1`, fundName, "Accrued in the period"],
    [`${F}/charges/accruals`, fundName, "Assets of the day"],
  ])("opens %s with no action, and marks Funds as current", async (path, title, shown) => {
    const { requests } = renderPortal(officer(), appRoutes, path, world);

    expect(await screen.findByRole("heading", { level: 1, name: title }, { timeout: 3000 })).toBeInTheDocument();
    expect((await screen.findAllByText(shown)).length).toBeGreaterThan(0);
    const main = screen.getByRole("main");
    expect(within(main).queryAllByRole("button", { name: actions })).toEqual([]);
    expect(within(main).queryAllByRole("link", { name: actions })).toEqual([]);
    expect(main.querySelectorAll("form")).toHaveLength(0);
    // The ledger check is a page of a TenantAdmin only.
    expect(within(main).queryByRole("link", { name: "Open the ledger check" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: /^Funds/ })).toHaveAttribute("aria-current", "page");
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it.each([
    "/managed-funds/new", `${F}/edit`, `${F}/unit/new`, `${F}/settings/pricing/new`, `${F}/settings/pricing/s-2/edit`,
    `${F}/charges/rates/new`, `${F}/charges/rates/r-2/edit`, `${F}/charges/expenses/new`, `${F}/charges/expenses/e-3/edit`,
  ])(
    "shows /forbidden on the form %s",
    async (path) => {
      renderPortal(officer(), appRoutes, path, world);

      expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
    },
  );
});

describe("the pages of the pricing errors of a fund for a ComplianceOfficer (adviser-portal-fund-pricing-errors PE38)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  /** An error on which a TenantAdmin has every step at once, with a line that is not paid yet and a day that differs. */
  const everyStep = { allowed: ["Change", "Delete", "Propose", "Withdraw", "Approve", "FollowUp"] };
  const line = pricingErrors.compensationLine({
    remedy: "OutsidePlatform", settled: false, appliedAt: "2026-12-28T13:00:58Z", documents: { notice: pricingErrors.notice("Succeeded") },
  });
  const reads = fundReads({
    [F]: pricingErrors.fundWithUnit({ openPricingErrors: 1 }),
    [pricingErrors.checksCall]: pageOf([pricingErrors.check()]),
    [pricingErrors.dayCall]: pricingErrors.dayCheck(),
    [pricingErrors.errorsPath]: pageOf([pricingErrors.errorSummary({ status: "Proposed" })]),
    [pricingErrors.errorPath]: pricingErrors.appliedError(everyStep),
    [pricingErrors.linesCall]: pageOf([line]),
    [pricingErrors.dealsCall]: pageOf([pricingErrors.deal()]),
  });
  const world = (request: Request) => reads(request) ?? handler(request);
  /** What a page only shows: the check of another range, another page of a table, a part of the page that is closed, a filter. */
  const reading = /^(Copy id|Check|Previous|Next|Show .*|Hide .*|Deals.*|Compensation lines.*)$/;
  const filters = /^(Only lines that differ|Open only|Below the least compensation.*)$/;

  it.each([
    [`${pricingErrors.checksPath}?from=2026-12-01&to=2026-12-24`, "At or above the threshold"],
    [pricingErrors.dayPath, "At or above the threshold"],
    [pricingErrors.errorsPath, "Proposed, waits for a second person"],
    [pricingErrors.errorPath, "Taylor custodial NZD"],
  ])("opens %s with nothing to record, to tick for an error or to press", async (path, shown) => {
    const { requests } = renderPortal(officer(), appRoutes, path, world);

    expect((await screen.findAllByText(shown, { exact: false }, { timeout: 3000 })).length).toBeGreaterThan(0);
    const main = within(screen.getByRole("main"));
    const ticks = main.queryAllByRole<HTMLInputElement>("checkbox").map((box) => box.labels?.[0]?.textContent ?? box.getAttribute("aria-label"));
    expect(ticks.filter((name) => !filters.test(name ?? ""))).toEqual([]);
    // The bar of the shell stands in the same landmark.
    const buttons = main.queryAllByRole("button").filter((button) => !button.closest("header"));
    expect(buttons.map((button) => button.getAttribute("aria-label") ?? button.textContent).filter((name) => !reading.test(name ?? ""))).toEqual([]);
    expect(main.queryAllByRole("link", { name: /^(Edit|New .*|Record .*)$/ })).toEqual([]);
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(main.queryByText(/is asked for on the Reports page/)).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: /^Funds/ })).toHaveAttribute("aria-current", "page");
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it("shows the lines and the deals of an error, and the state of a notice", async () => {
    renderPortal(officer(), appRoutes, pricingErrors.errorPath, world);

    const main = within(await screen.findByRole("main", {}, { timeout: 3000 }));
    expect(await main.findByText("Taylor custodial NZD")).toBeInTheDocument();
    expect(await main.findByText("Notice: Made")).toBeInTheDocument();
    const deals = main.queryByRole("button", { name: /Deals/ });
    if (deals) {
      fireEvent.click(deals);
    }
    expect(await main.findByText("Sam custodial NZD")).toBeInTheDocument();
  });

  it.each([`${pricingErrors.errorsPath}/new`, `${pricingErrors.errorPath}/edit`])("shows /forbidden on the form %s", async (path) => {
    renderPortal(officer(), appRoutes, path, world);

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
  });
});

describe("the pages of the tax of a fund for a ComplianceOfficer (adviser-portal-fund-income FI31)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  /** A fund on which a TenantAdmin has every action of the cut: settings that are not in effect yet, and an income that waits. */
  const waits = fundTax.taxedFund({ valuedThrough: "2027-10-09" });
  const { T, incomeCall, settingsCall } = fundTax;
  const day = `${T}/income/2027-10-01`;
  const reads = fundReads({
    "/managed-funds": pageOf([waits]),
    [F]: waits,
    [settingsCall]: fundTax.taxSettings({ state: "Pending", waitingFor: fundTax.waiting }),
    [incomeCall]: pageOf([fundTax.incomeSummary()]),
    [`${incomeCall}/2027-10-01`]: fundTax.firstDay(),
  });
  const world = (request: Request) => reads(request) ?? handler(request);
  /** What a page only shows: another page of a table. */
  const reading = /^(Previous|Next)$/;

  it.each([
    ["/fund-tax", "Fund tax", "The income of this fund is behind its valuation."],
    [T, `Tax of ${fundName}`, "Not yet in effect"],
    [`${T}/income`, `Tax of ${fundName}`, "4,165.53410420"],
    [day, `Tax of ${fundName}`, "Management fee of the day"],
  ])("opens %s with no button, no form and no dialog, and marks Fund tax as current", async (path, title, shown) => {
    const { requests } = renderPortal(officer(), appRoutes, path, world);

    expect(await screen.findByRole("heading", { level: 1, name: title }, { timeout: 3000 })).toBeInTheDocument();
    expect((await screen.findAllByText(shown)).length).toBeGreaterThan(0);
    const main = screen.getByRole("main");
    // The bar of the shell stands in the same landmark.
    const buttons = within(main).queryAllByRole("button").filter((button) => !button.closest("header"));
    expect(buttons.map((button) => button.textContent ?? "").filter((name) => !reading.test(name))).toEqual([]);
    expect(within(main).queryAllByRole("link", { name: /^(State the tax settings|Change the day|Corporate action)$/ })).toEqual([]);
    expect(main.querySelectorAll("form")).toHaveLength(0);
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Fund tax" })).toHaveAttribute("aria-current", "page");
    expect(screen.getByRole("link", { name: /^Funds/ })).not.toHaveAttribute("aria-current");
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it.each([T, `${T}/income`, day])("shows the notice of an income that waits on %s", async (path) => {
    renderPortal(officer(), appRoutes, path, world);

    expect(await screen.findByText(/^The income of this fund waits at 2027-10-08\./, {}, { timeout: 3000 })).toBeInTheDocument();
  });

  it.each([`${T}/settings/new`, `${T}/settings/edit`])("shows /forbidden on the form %s", async (path) => {
    renderPortal(officer(), appRoutes, path, world);

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
  });
});

describe("the pages of the tax of the unit holders for a ComplianceOfficer (adviser-portal-fund-tax FT32)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  const { T, attributionsCall, holdersCall, quarterCall, quarterId, quartersCall } = fundTax;
  const day = `${attributionsCall}/2027-12-31`;
  const quarterPath = `${T}/quarters/${quarterId}`;
  const accountPath = `/accounts/${officerWorld.custodialId}/fund-tax`;
  const lines = pageOf([fundTax.taxLine()]);
  const title = `Tax of ${fundName}`;
  /** The tax of a fund with `quarter`, and the account of a unit holder. */
  const world = (quarter: unknown) => {
    const reads = fundReads({
      ...fundTax.attributedReads,
      [attributionsCall]: pageOf([fundTax.attributionSummary()]),
      [day]: fundTax.attribution(),
      [`${day}/lines`]: pageOf([fundTax.attributionLine()]),
      [quartersCall]: pageOf([fundTax.quarterSummary()]),
      [quarterCall]: quarter,
      [`${quarterCall}/lines`]: lines,
      [holdersCall]: pageOf([fundTax.unitHolder()]),
      [`/accounts/${officerWorld.custodialId}/fund-tax-lines`]: pageOf([fundTax.accountTaxLine()]),
    });
    const signedIn = officerWorld.signedIn(officer());
    return (request: Request) => reads(request) ?? signedIn(request);
  };

  it.each<[string, string, string, unknown, string, string[]]>([
    ["the tab Attribution", `${T}/attributions`, title, null, "table:Attribution by the day", []],
    ["the attribution of a day", `${T}/attributions/2027-12-31`, title, null, "table:Lines", []],
    ["the tab Quarters", `${T}/quarters`, title, null, "table:Quarters", []],
    ["a quarter that is held", quarterPath, title, fundTax.heldQuarter(), "text:Held", ["Release"]],
    ["a quarter with a payment to record", quarterPath, title, fundTax.dueQuarter(), "text:The fund owes Inland Revenue 120.53 NZD.", ["Record the payment"]],
    ["a quarter that is paid", quarterPath, title, fundTax.quarter(), "text:120.53 NZD, from the fund to Inland Revenue. Recorded by Alex Admin", ["Bank receipt"]],
    ["the tab Unit holders", `${T}/unit-holders`, title, null, "table:Unit holders", ["Tax details"]],
    ["the tax lines of an account", accountPath, officerWorld.custodial.name, null, "table:Tax lines", []],
  ])("opens %s with every line open, no action and no call outside its reads", async (_page, path, heading, quarter, shown, absent) => {
    const { requests } = renderPortal(officer(), appRoutes, path, world(quarter));

    expect(await screen.findByRole("heading", { level: 1, name: heading })).toBeInTheDocument();
    const main = within(screen.getByRole("main"));
    const [kind, words] = shown.split(":");
    expect((await (kind === "table" ? main.findAllByRole("table", { name: words }) : main.findAllByText(words, { exact: false }))).length).toBeGreaterThan(0);
    if (path === quarterPath || path === accountPath) {
      fireEvent.click(await main.findByRole("button", { name: "Working" }));
      expect(main.getByText("Income attributed in the quarter")).toBeInTheDocument();
    }
    for (const name of [...absent, "Notices of the customer"]) {
      expect(main.queryByRole("button", { name }) ?? main.queryByRole("link", { name })).toBeNull();
    }
    const buttons = main.queryAllByRole("button").filter((button) => !button.closest("header"));
    const names = buttons.map((button) => button.getAttribute("aria-label") ?? button.textContent ?? "");
    expect(names.filter((name) => !/^(Previous|Next|Working|Copy id)$/.test(name))).toEqual([]);
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(requests.filter((request) => request.method !== "GET" || /statement-lines|tax-profile/.test(request.url))).toEqual([]);
  });

  it("shows /forbidden on the form of the payment, and sends no call for it", async () => {
    const { requests } = renderPortal(officer(), appRoutes, `${quarterPath}/record-payment`, world(fundTax.dueQuarter()));

    expect(await screen.findByRole("heading", { name: "Forbidden" })).toBeInTheDocument();
    expect(requests.filter((request) => /statement-lines|tax-quarters/.test(request.url))).toEqual([]);
  });
});

describe("the pages of the tax year of a fund for a ComplianceOfficer (adviser-portal-fund-tax-statements TS39)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  const { T, accountTaxLine, exitedLine, quarterCall, withNotice } = fundTax;
  const quarterPath = `${T}/quarters/${fundTax.quarterId}`;
  const accountPath = `/accounts/${officerWorld.custodialId}/fund-tax`;
  const left = [exitedLine({ id: "l-1", ...withNotice("Succeeded") }), exitedLine({ id: "l-2", ...withNotice("Failed") })];
  const reads = fundReads({
    ...fundTax.attributedReads,
    [fundTax.settingsCall]: fundTax.taxSettings({ irdNumber: "049091850" }),
    [fundTax.taxYearsCall]: pageOf([fundTax.taxYearSummary()]),
    [fundTax.taxYearCall]: fundTax.fundTaxYear(),
    [fundTax.taxYearHoldersCall]: pageOf([fundTax.yearHolder(), fundTax.untaxedHolder()]),
    [fundTax.filesCall]: pageOf([fundTax.madeFile()]),
    [quarterCall]: fundTax.quarter({ allowed: ["MakeExitNotices"] }),
    [`${quarterCall}/lines`]: pageOf(left),
    [fundTax.returnCall]: fundTax.returnFigures(),
    [`/accounts/${officerWorld.custodialId}/fund-tax-lines`]: pageOf(left.map((line) => ({ ...accountTaxLine(), ...line }))),
    [`/accounts/${officerWorld.custodialId}/fund-tax-summaries`]: pageOf([fundTax.accountTaxSummary()]),
  });
  const signedIn = officerWorld.signedIn(officer());
  const world = (request: Request) => reads(request) ?? signedIn(request);
  const writes = /^(Make|Set|Change|Remove|Store|Exit notice$|Tax details$|Reports)/;

  it.each<[string, string, string, string[]]>([
    ["the tab Tax years with the files made", `${T}/years`, "table:Inland Revenue files", ["Certificates file (layout IR854)"]],
    ["a tax year", `${T}/years/2028`, "table:Unit holders", ["049091850", "Certificates file (layout IR854)", "2,025.62"]],
    ["the return figures of a quarter with its exit notices", quarterPath, "table:Return figures",
      ["833,741.18", "Exit notice made", "The exit notice could not be made.", "Files made"]],
    ["the IRD number of the fund", T, "text:IRD number of the fund", ["049091850"]],
    ["the tax years of an account", accountPath, "text:By tax year", ["J8N3R5TWD-2028", "Exit notice made", "The exit notice could not be made."]],
  ])("open %s with no action, and send no call outside their reads", async (_page, path, shown, words) => {
    const { requests } = renderPortal(officer(), appRoutes, path, world);

    const [kind, name] = shown.split(":");
    const main = within(await screen.findByRole("main"));
    await (kind === "table" ? main.findByRole("table", { name }) : main.findByText(name));
    for (const text of words) {
      expect((await main.findAllByText(text, { exact: false })).length).toBeGreaterThan(0);
    }
    const names = [...main.queryAllByRole("button"), ...main.queryAllByRole("link")].map((item) => item.textContent ?? "");
    expect(names.filter((item) => writes.test(item))).toEqual([]);
    expect(requests.filter((request) => request.method !== "GET" || /tax-profile|download|\/reports/.test(request.url))).toEqual([]);
  });

  it("open the dialog of a certificate, with nothing to do in it", async () => {
    const { requests } = renderPortal(officer(), appRoutes, `${T}/years/2028`, world);

    fireEvent.click(await screen.findByRole("button", { name: "Bo Example" }));
    const dialog = await screen.findByRole("dialog");
    expect(within(dialog).getByText("****8576")).toBeInTheDocument();
    expect(within(dialog).getAllByRole("button").map((button) => button.textContent)).toEqual(["Close"]);
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });
});

describe("the pages of the fund updates for a ComplianceOfficer (adviser-portal-fund-update UP37)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });
  afterEach(() => vi.restoreAllMocks());

  const { Q, U } = updates;
  const released = `/dealing-funds/${fundId}/fund-updates`;
  /** A quarter end on which a TenantAdmin has every action: it is ready, released and lacks a text, and a later mix is pending. */
  const reads = fundReads({
    "/managed-funds": pageOf([updates.updatedFund({ latestFundUpdate: "2028-03-31" })]),
    [F]: updates.updatedFund(),
    "/dealing-funds": pageOf([dealingFund({ latestFundUpdate: "2028-03-31" })]),
    [released]: pageOf([{ quarterEnd: "2028-03-31", releasedAt: "2028-04-03T02:40:00Z" }]),
    [`${released}/2028-03-31/download`]: updates.pdf,
    [U]: pageOf([updates.quarterRow({ release: updates.currentRelease() })]),
    [Q]: updates.quarterFigures({ missing: ["SchemeName"], releases: [updates.releaseOf()] }),
    [updates.returnsCall]: updates.fundReturn(),
    [updates.textsCall]: updates.updateTexts(),
    [updates.mixesCall]: pageOf([updates.firstMix(), updates.pendingMix()]),
  });
  const world = (request: Request) => reads(request) ?? handler(request);
  const ofFund = `Fund updates of ${fundName}`;

  it.each([
    ["/fund-updates", "Fund updates", "2028-03-31", ["Previous", "Next"]],
    [`/fund-updates/${fundId}`, /^Fund updates of/, "2028-03-31", ["Download", "Previous", "Next"]],
    [U, ofFund, "Ready", ["Previous", "Next"]],
    [Q, ofFund, "Notes the document carries", ["Download the released document"]],
    [`${U}/returns`, ofFund, "3.3005%", ["Show"]],
    [`${U}/texts`, ofFund, "Demo Wealth Investment Funds", []],
    [`${U}/target-mix`, ofFund, "Not yet in effect", []],
  ])("opens %s with no action of a TenantAdmin, and sends no call of the reports", async (path, title, shown, buttons) => {
    const { requests } = renderPortal(officer(), appRoutes, path, world);

    expect(await screen.findByRole("heading", { level: 1, name: title }, { timeout: 3000 })).toBeInTheDocument();
    expect((await screen.findAllByText(shown)).length).toBeGreaterThan(0);
    const main = screen.getByRole("main");
    // The bar of the shell stands in the same landmark.
    const names = within(main).queryAllByRole("button").filter((button) => !button.closest("header")).map((button) => button.textContent ?? "");
    expect([...new Set(names)]).toEqual(buttons);
    expect(within(main).queryAllByRole("link", { name: /^(Edit|Write the texts|New target mix|State the target mix)/ })).toEqual([]);
    expect(within(main).queryByRole("table", { name: "Documents made" })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Fund updates", current: "page" })).toBeInTheDocument();
    expect(requests.filter((request) => request.method !== "GET" || /\/api\/reports/.test(request.url))).toEqual([]);
  });

  it.each([[`/fund-updates/${fundId}`, "Download"], [Q, "Download the released document"]])("downloads a released fund update on %s", async (path, name) => {
    const saved = updates.savedFiles();
    renderPortal(officer(), appRoutes, path, world);

    fireEvent.click(await screen.findByRole("button", { name }, { timeout: 3000 }));
    await waitFor(() => expect(saved).toEqual(["fund-update-EXBF-2028-03-31.pdf"]));
  });

  it.each([`${U}/texts/edit`, `${U}/target-mix/new`, `${U}/target-mix/${updates.laterMixId}/edit`])("shows /forbidden on the form %s", async (path) => {
    renderPortal(officer(), appRoutes, path, world);

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
  });
});

describe("the pages of the limits of a fund for a ComplianceOfficer (adviser-portal-fund-limits FL32)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  const { L } = limits;
  const ended = limits.endedBreach();
  const recorded = limits.openRecorded();
  /** A TenantAdmin has every action on these: a breach to assess, one to end and to withdraw, and a last PIE day to change or to take away. */
  const reads = fundReads({
    "/managed-funds": pageOf([limits.limitedFund()]),
    [F]: limits.limitedFund({ multiRatePieTo: "2029-03-31" }),
    [limits.breachesCall]: pageOf([limits.breachRow(), limits.recordedBreach()]),
    [limits.breachCall(ended)]: ended,
    [limits.breachCall(recorded)]: recorded,
    [limits.checksCall]: pageOf([limits.checkRow()]),
    [`${limits.checksCall}/2028-05-08`]: limits.limitCheck(),
    [limits.quarterEndsCall]: pageOf([limits.quarterEnd()]),
    [fundTax.settingsCall]: fundTax.taxSettings({
      multiRatePieFrom: "2027-12-29", incomeThrough: "2028-05-14", multiRatePieTo: "2029-03-31", lastDayStatedBy: { id: "u-2", name: "Robin Admin" },
      lastDayStatedAt: "2028-05-19T01:30:00Z",
    }),
  });
  const world = (request: Request) => reads(request) ?? handler(request);
  const ofFund = `Limits of ${fundName}`;
  const paging = ["Previous", "Next"];

  it.each([
    ["/fund-limits", "Fund limits", "2028-05-14", paging, "Fund limits"],
    [L, ofFund, "Shareholding in KORU Limited above 20%", paging, "Fund limits"],
    [`${L}/checks`, ofFund, "2028-05-08", paging, "Fund limits"],
    [`${L}/checks/2028-05-08`, ofFund, "Aroha Example", [], "Fund limits"],
    [`${L}/pie-requirements`, ofFund, "Failed on this quarter end.", paging, "Fund limits"],
    [limits.breachPath(ended), ofFund, "KORU rose by 3.5% in four days.", [], "Fund limits"],
    [limits.breachPath(recorded), ofFund, "The fund holds 21% of the shares of KORU Limited.", [], "Fund limits"],
    [fundTax.T, `Tax of ${fundName}`, "Last PIE day: 2029-03-31", [], "Fund tax"],
  ])("opens %s with no action, no form and no dialog, and writes nothing", async (path, title, shown, buttons, item) => {
    const { requests } = renderPortal(officer(), appRoutes, path, world);

    expect(await screen.findByRole("heading", { level: 1, name: title }, { timeout: 3000 })).toBeInTheDocument();
    expect((await screen.findAllByText(shown)).length).toBeGreaterThan(0);
    const main = screen.getByRole("main");
    // The bar of the shell stands in the same landmark.
    const names = within(main).queryAllByRole("button").filter((button) => !button.closest("header")).map((button) => button.textContent ?? "");
    expect([...new Set(names)]).toEqual(buttons);
    expect(within(main).queryAllByRole("link", { name: /^(Assess|Record|State|Change)/ })).toEqual([]);
    expect(main.querySelector("form")).toBeNull();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: item, current: "page" })).toBeInTheDocument();
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it.each([`${L}/breaches/new`, `${limits.breachPath(ended)}/assess`])("shows /forbidden on the form %s", async (path) => {
    renderPortal(officer(), appRoutes, path, world);

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
  });
});

describe("the pages of the unit dealing for a ComplianceOfficer (adviser-portal-fund-dealing UD26)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  const settlement = `${F}/dealing-settlements/${settlementId}`;
  const reads = fundReads({
    [F]: fund({ unit: { ...unit, waitingInstructions: 1 } }),
    "/dealing-funds": pageOf([dealingFund()]),
    "/dealing-instructions": pageOf([instruction()]),
    [`/dealing-instructions/${instructionId}`]: instructionDetail(),
    [`${F}/dealing-settlements`]: pageOf([dealingSettlement({ status: "PaymentFailed", failure: "PaymentRejected" })]),
    [settlement]: settlementDetail({ status: "PaymentFailed", failure: "PaymentRejected" }),
  });
  const world = (request: Request) => reads(request) ?? handler(request);

  it.each([
    ["/dealing-instructions", "Unit dealing", "Waiting for its price", /^Unit dealing/],
    [`/dealing-instructions/${instructionId}`, /^Application for/, "Waiting for its price", /^Unit dealing/],
    [`${F}/dealing`, fundName, "1 instruction waits for a price.", /^Funds/],
    [`${F}/dealing/settlements/${settlementId}`, fundName, "The bank rejected the payment", /^Funds/],
  ])("opens %s with no Cancel and no Pay", async (path, title, shown, item) => {
    const { requests } = renderPortal(officer(), appRoutes, path, world);

    expect(await screen.findByRole("heading", { level: 1, name: title }, { timeout: 3000 })).toBeInTheDocument();
    expect((await screen.findAllByText(shown)).length).toBeGreaterThan(0);
    const main = screen.getByRole("main");
    expect(within(main).queryByRole("button", { name: /^(Cancel|Pay)/ })).not.toBeInTheDocument();
    expect(screen.getByRole("link", { name: item })).toHaveAttribute("aria-current", "page");
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it.each(["apply", "redeem"])("shows /forbidden on the form %s of an account", async (form) => {
    // The gate stands under the header of the account, so the account is read first.
    const me = officerWorld.officer();
    renderPortal(me, appRoutes, `/accounts/${officerWorld.custodialId}/${form}`, officerWorld.signedIn(me));

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
  });
});

describe("the pages of an account and of what moved on it for a ComplianceOfficer (adviser-portal-compliance-officer-accounts CO6, CO7)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  const pages = [
    `/accounts/${officerWorld.custodialId}`,
    `/accounts/${officerWorld.custodialId}/holdings`,
    `/accounts/${officerWorld.custodialId}/activity`,
    `/accounts/${officerWorld.custodialId}/valuation`,
    `/transactions/${officerWorld.buyId}`,
    `/withdrawals/${officerWorld.withdrawalId}`,
    `/transfers/${officerWorld.transferId}`,
  ];

  it.each([`/accounts/${officerWorld.custodialId}/advisory-fee`, `/accounts/${officerWorld.custodialId}/settings`])(
    "shows /forbidden on %s, a tab of an account the role reads (CO6)",
    async (path) => {
      const me = officerWorld.officer();
      renderPortal(me, appRoutes, path, officerWorld.signedIn(me));

      expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 3000 })).toBeInTheDocument();
    },
  );

  it.each(pages)("marks the nav item Customers as current on %s, and the nav has its 15 items", async (path) => {
    const me = officerWorld.officer();
    renderPortal(me, appRoutes, path, officerWorld.signedIn(me));

    const customers = await screen.findByRole("link", { name: /^Customers/ }, { timeout: 3000 });
    await waitFor(() => expect(customers).toHaveAttribute("aria-current", "page"));
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    const items = screen
      .getAllByRole("group")
      .flatMap((group) => within(group).queryAllByRole("link"))
      .map((link) => link.getAttribute("href"));
    expect(items).toEqual([
      "/reports",
      "/customers",
      "/advice-records",
      "/advice-reviews",
      "/screening-hits",
      "/review-reasons",
      "/monitoring-alerts",
      "/suspicion-records",
      "/reliance-arrangements",
      "/managed-funds",
      "/dealing-instructions",
      "/fund-tax",
      "/fund-updates",
      "/fund-limits",
      "/disclosure-statement",
    ]);
  });

  it.each([
    ["a TenantAdmin", () => feeUser(), `/accounts/${officerWorld.custodialId}`, /^Accounts/],
    ["a TenantAdmin", () => feeUser(), `/transactions/${officerWorld.buyId}`, /^Transactions/],
    ["a TenantAdmin", () => feeUser(), `/withdrawals/${officerWorld.withdrawalId}`, /^Withdrawals/],
    ["a TenantAdmin", () => feeUser(), `/transfers/${officerWorld.transferId}`, /^Transfers/],
  ])("keeps for %s the item of the page as current on %s (CO9)", async (_, who, path, item) => {
    const me = who();
    renderPortal(me, appRoutes, path, officerWorld.signedIn(me));

    const link = await screen.findByRole("link", { name: item }, { timeout: 3000 });
    await waitFor(() => expect(link).toHaveAttribute("aria-current", "page"));
    expect(screen.getByRole("link", { name: /^Customers/ })).not.toHaveAttribute("aria-current");
  });
});

describe("the pages of the advice records for a ComplianceOfficer (adviser-portal-advice-records AR22)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  it.each([
    [recordRoute(givenId), "Investing your savings for retirement"],
    [recordRoute("x").replace("/records/x", "/fact-find/versions/1"), "Fact find"],
    ["/advice-records", "Advice records"],
  ])("opens %s through the router with no write on it", async (path, heading) => {
    const me = officerWorld.officer();
    const reads = recordReads(recordWorld());
    const { requests } = renderPortal(me, appRoutes, path, async (request) => (await reads(request)) ?? officerWorld.signedIn(me)(request));

    expect(await screen.findByRole("heading", { name: new RegExp(`^${heading}`) }, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    const main = within(screen.getByRole("main"));
    for (const name of ["Give", "Discard", "Withdraw", "Record the customer's decision", "Edit", "New advice record", "Replace with new advice"]) {
      expect(main.queryByRole("button", { name })).not.toBeInTheDocument();
      expect(main.queryByRole("link", { name })).not.toBeInTheDocument();
    }
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });
});

describe("the pages of the disclosure for a ComplianceOfficer (adviser-portal-disclosure DS30)", () => {
  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    vi.stubGlobal("fetch", vi.fn());
  });

  function open(path: string, world = disclosureWorld()) {
    const me = officerWorld.officer();
    const reads = disclosureReads(world);
    const records = recordReads(recordWorld());
    return renderPortal(me, appRoutes, path, async (request) => {
      const own = request.url.includes("disclosure") ? await reads(request) : await records(request);
      return own ?? officerWorld.signedIn(me)(request);
    });
  }

  it.each([
    ["/disclosure-statement", "Disclosure statement"],
    ["/disclosure-statement/versions/1", "Version 1 of your firm's disclosure statement"],
    [advicePath, "Disclosure"],
    [`${advicePath}/disclosure`, "Disclosure lines"],
    [`${advicePath}/disclosure/${firstLineId}`, "Disclosure of 2026-12-23"],
    [recordRoute(givenId), "What it rests on"],
    ["/advice-records?disclosure=Complete", "Advice records"],
  ])("opens %s through the router with no write on it and no call under /users/advisers", async (path, heading) => {
    const { requests } = open(path);

    expect(await screen.findByRole("heading", { name: heading }, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Forbidden" })).not.toBeInTheDocument();
    const main = within(screen.getByRole("main"));
    for (const name of ["Record a disclosure", "Record the acknowledgement", "Withdraw", "Write it", "Write a statement", "Write a new version", "Give"]) {
      expect(main.queryByRole("button", { name })).not.toBeInTheDocument();
      expect(main.queryByRole("link", { name })).not.toBeInTheDocument();
    }
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
    expect(sent(requests).filter((call) => call.includes("/users/advisers") || call.includes("adviser-statement"))).toEqual([]);
  });

  it("says on the form of a line that the role reads and does not change, and sends no call of the form", async () => {
    const { requests } = open(`${advicePath}/disclosure/new`);

    expect(await screen.findByText("Your role reads this and does not change it.", undefined, { timeout: 5000 })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Record" })).not.toBeInTheDocument();
    expect(sent(requests).filter((call) => call.includes("disclosure"))).toEqual([]);
  });

  it("names no page of an Adviser to the role while no statement is written", async () => {
    const adviser = { ...nothingGiven().adviser, ...noAdviserStatement, state: "NoStatement" };
    open(`${advicePath}/disclosure`, disclosureWorld({ disclosures: nothingGiven({ adviser }) }));

    expect(await screen.findByText("A TenantAdmin of your firm writes it.", undefined, { timeout: 5000 })).toBeInTheDocument();
    expect(within(screen.getByRole("main")).queryByRole("link", { name: "Write it" })).not.toBeInTheDocument();
  });

  it.each(["statement/new", "statement/versions/1"])("shows Forbidden on /advisers/:id/%s", async (rest) => {
    open(`/advisers/aaaaaaaa-0000-4000-8000-000000000001/${rest}`);

    expect(await screen.findByRole("heading", { name: "Forbidden" }, { timeout: 5000 })).toBeInTheDocument();
  });
});
