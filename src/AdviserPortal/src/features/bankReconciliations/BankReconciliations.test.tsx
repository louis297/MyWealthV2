import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { BankReconciliationDetailPage } from "@/features/bankReconciliations/BankReconciliationDetailPage";
import { BankReconciliationHistoryPage } from "@/features/bankReconciliations/BankReconciliationHistoryPage";
import {
  BankReconciliationOverviewPage,
  forbiddenSentence,
} from "@/features/bankReconciliations/BankReconciliationOverviewPage";
import { ReportsHistoryTab, ReportsPage, ReportsRunTab, ReportsSchedulesTab } from "@/features/reports/ReportsPage";
import { ShellLayout } from "@/layouts/ShellLayout";
import { chooseOption } from "@/test/chooseOption";
import { adviser, feeUser, json, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { filterBar, formActions, notStandard } from "@/test/fieldWidths";
import { fundName, ofFund } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { newSchedule, reportRows, runReport } from "@/test/reports";

const usdId = "bbbbbbbb-0000-0000-0000-000000000001";
const nzdId = "bbbbbbbb-0000-0000-0000-000000000002";
const oldId = "bbbbbbbb-0000-0000-0000-000000000003";
const runId = "3f2c0000-0000-0000-0000-0000000000f1";
const lineId = "3f2c0000-0000-0000-0000-0000000000e1";
const bankReportId = "3e7b9d14-6c2a-4f58-b0e1-9a4d2c7f8e33";

const usd = {
  id: usdId,
  currency: "USD",
  bankName: "Simulator Bank",
  accountName: "Demo Firm Client Funds Trust Account",
  accountNumber: "SIM-DEMO-USD",
  isActive: true,
};

const totals = (breaks: number, breakAmount: number) => ({
  breaks: { count: breaks, amount: breakAmount },
  timing: { count: 0, amount: 0 },
  known: { count: 1, amount: 1175.2 },
});

const listItem = {
  id: runId,
  clientMoneyAccount: usd,
  trigger: "Scheduled",
  ranAt: "2026-11-22T17:00:03Z",
  ranBy: null,
  status: "Breaks",
  bankBalance: 12512.4,
  balanceAt: "2026-11-22T16:59:07Z",
  openingBalance: 0,
  statementLinesTotal: 12512.4,
  custodialCash: 10824.8,
  difference: 1687.6,
  totals: totals(2, 512.4),
  reservedCash: 300,
};

const run = {
  ...listItem,
  paymentsInFlight: { count: 1, amount: 300 },
  feed: { lastSucceededAt: "2026-11-22T16:59:07Z", lastFailedAt: null, lastFailure: null },
  items: [
    { kind: "Unexplained", class: "Break", amount: 12.4, count: 1, statementLine: null, clientMoneyAccountId: null },
    {
      kind: "Suspense",
      class: "Break",
      amount: 500,
      count: 1,
      statementLine: {
        id: lineId,
        direction: "Credit",
        valueDate: "2026-11-22",
        status: "Unmatched",
        unmatchedReason: "UnknownReference",
        note: null,
      },
      clientMoneyAccountId: null,
    },
    { kind: "Trades", class: "Known", amount: 1175.2, count: 4, statementLine: null, clientMoneyAccountId: null },
  ],
};

const overview = [
  {
    clientMoneyAccount: usd,
    bankFeed: { lastSucceededAt: "2026-11-22T16:59:07Z", lastFailedAt: "2026-11-22T17:30:00Z", lastFailure: "Unavailable" },
    latest: listItem,
  },
  {
    clientMoneyAccount: { ...usd, id: nzdId, currency: "NZD", accountNumber: "SIM-DEMO-NZD" },
    bankFeed: null,
    latest: null,
  },
  {
    clientMoneyAccount: { ...usd, id: oldId, accountNumber: "SIM-OLD-USD", isActive: false },
    bankFeed: null,
    latest: { ...listItem, id: "3f2c0000-0000-0000-0000-0000000000f2", status: "NoBankBalance", bankBalance: null, difference: null },
  },
];

const envelope = (items: unknown[]) => json({ items, page: 1, pageSize: 20, totalCount: items.length });

function path(request: Request) {
  return new URL(request.url).pathname.replace(/^\/api/, "");
}

const serve: Handler = (request) => {
  const p = path(request);
  if (request.method === "GET" && p === "/bank-reconciliations/overview") {
    return envelope(overview);
  }
  if (request.method === "GET" && p === `/bank-reconciliations/${runId}`) {
    return json(run);
  }
  if (request.method === "GET" && p === "/bank-reconciliations") {
    return envelope([listItem]);
  }
  return undefined;
};

describe("Bank reconciliation navigation (D51)", () => {
  beforeEach(() => stubBrowser("/dashboard"));

  it("shows Bank reconciliation to a TenantAdmin", async () => {
    renderFees(feeUser(), [{ path: "/dashboard", element: <ShellLayout /> }], "/dashboard");
    expect(await screen.findByRole("link", { name: /Bank reconciliation/ })).toHaveAttribute("href", "/bank-reconciliations");
  });

  it("hides Bank reconciliation from an Adviser", async () => {
    renderFees(adviser(), [{ path: "/dashboard", element: <ShellLayout /> }], "/dashboard");
    expect(await screen.findByRole("link", { name: /Accounts/ })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /Bank reconciliation/ })).not.toBeInTheDocument();
  });
});

describe("BankReconciliationOverviewPage (D51)", () => {
  const routes = [
    { path: "/bank-reconciliations", element: <BankReconciliationOverviewPage /> },
    { path: "/bank-reconciliations/:id", element: <p>Run page</p> },
  ];

  beforeEach(() => stubBrowser("/bank-reconciliations"));

  it("shows the firm administrator sentence on a 403", async () => {
    renderFees(adviser(), routes, "/bank-reconciliations", () => new Response("", { status: 403 }));
    expect(await screen.findByText(forbiddenSentence)).toBeInTheDocument();
    expect(forbiddenSentence).toBe("Only a firm administrator can see bank reconciliations.");
  });

  it("lists each account with its columns, status labels and the feed failing note", async () => {
    renderFees(feeUser(), routes, "/bank-reconciliations", serve);

    const row = await screen.findByRole("row", { name: /SIM-DEMO-USD/ });
    for (const header of ["Currency", "Bank account", "Last run", "Status", "Bank balance", "Custodial cash", "Difference", "Statement read"]) {
      expect(screen.getByRole("columnheader", { name: header })).toBeInTheDocument();
    }
    expect(row).toHaveTextContent("Simulator Bank");
    expect(row).toHaveTextContent("2 breaks");
    expect(row).toHaveTextContent("12,512.40");
    expect(row).toHaveTextContent("10,824.80");
    expect(row).toHaveTextContent("1,687.60");
    expect(row).toHaveTextContent(/Bank feed failing since/);
    expect(within(row).getByRole("link", { name: /2026|Nov/ })).toHaveAttribute("href", `/bank-reconciliations/${runId}`);
    expect(screen.getByRole("row", { name: /SIM-DEMO-NZD/ })).toHaveTextContent("Not run yet");
    const old = screen.getByRole("row", { name: /SIM-OLD-USD/ });
    expect(old).toHaveTextContent("Inactive");
    expect(old).toHaveTextContent("No bank balance yet");
  });

  it("shows the status of each account as a status badge with its tone (adviser-portal-page-pass PP2)", async () => {
    const agreed = {
      clientMoneyAccount: { ...usd, id: "bbbbbbbb-0000-0000-0000-000000000004", currency: "AUD", accountNumber: "SIM-DEMO-AUD" },
      bankFeed: null,
      latest: { ...listItem, id: "3f2c0000-0000-0000-0000-0000000000f4", status: "Agreed", difference: 0, totals: totals(0, 0) },
    };
    renderFees(feeUser(), routes, "/bank-reconciliations", (request) =>
      request.method === "GET" && path(request) === "/bank-reconciliations/overview" ? envelope([...overview, agreed]) : serve(request));

    const badge = async (account: string, word: string) =>
      within(await screen.findByRole("row", { name: new RegExp(account) })).getByText(word);
    expect(await badge("SIM-DEMO-USD", "2 breaks")).toHaveAttribute("data-tone", "attention");
    expect(await badge("SIM-DEMO-NZD", "Not run yet")).toHaveAttribute("data-tone", "neutral");
    expect(await badge("SIM-OLD-USD", "No bank balance yet")).toHaveAttribute("data-tone", "progress");
    expect(await badge("SIM-DEMO-AUD", "Agreed")).toHaveAttribute("data-tone", "done");
  });

  it("has numeric cells in the bank balance, the custodial cash and the difference (adviser-portal-page-pass PP4)", async () => {
    renderFees(feeUser(), routes, "/bank-reconciliations", serve);

    const row = await screen.findByRole("row", { name: /SIM-DEMO-USD/ });
    expect(numericColumns(row.closest("table") as HTMLElement)).toEqual(numericOnly(["Bank balance", "Custodial cash", "Difference"]));
  });

  it("runs now and opens the new run", async () => {
    const { requests } = renderFees(feeUser(), routes, "/bank-reconciliations", (request) => {
      if (request.method === "POST" && path(request) === "/bank-reconciliations") {
        return json({ id: runId }, 201);
      }
      return serve(request);
    });

    const row = await screen.findByRole("row", { name: /SIM-DEMO-NZD/ });
    fireEvent.click(within(row).getByRole("button", { name: "Run now" }));

    expect(await screen.findByText("Run page")).toBeInTheDocument();
    const posted = requestsTo(requests, "POST", "/bank-reconciliations");
    expect(JSON.parse(await posted[0].clone().text())).toEqual({ clientMoneyAccountId: nzdId });
  });
});

describe("Bank reconciliation tabs (adviser-portal-page-structure PS30)", () => {
  const routes = [
    { path: "/bank-reconciliations", element: <BankReconciliationOverviewPage /> },
    { path: "/bank-reconciliations/history", element: <BankReconciliationHistoryPage /> },
  ];

  function tabsShown() {
    const tabs = screen.getByRole("navigation", { name: "Bank reconciliation pages" });
    return within(tabs)
      .getAllByRole("link")
      .map((link) => [link.textContent, link.getAttribute("href"), link.getAttribute("aria-current")]);
  }

  it("shows the accounts under the tabs Accounts and History, Accounts current", async () => {
    stubBrowser("/bank-reconciliations");
    renderFees(feeUser(), routes, "/bank-reconciliations", serve);

    await screen.findByRole("row", { name: /SIM-DEMO-USD/ });
    expect(screen.getByRole("heading", { level: 1, name: "Bank reconciliation" })).toBeInTheDocument();
    expect(tabsShown()).toEqual([
      ["Accounts", "/bank-reconciliations", "page"],
      ["History", "/bank-reconciliations/history", null],
    ]);
  });

  it("opens History for every account under the same title, History current", async () => {
    stubBrowser("/bank-reconciliations/history");
    const { requests } = renderFees(feeUser(), routes, "/bank-reconciliations/history", serve);

    await screen.findByRole("row", { name: /2 breaks/ });
    expect(screen.getByRole("heading", { level: 1, name: "Bank reconciliation" })).toBeInTheDocument();
    expect(tabsShown()).toEqual([
      ["Accounts", "/bank-reconciliations", null],
      ["History", "/bank-reconciliations/history", "page"],
    ]);
    const sent = new URL(requestsTo(requests, "GET", "/bank-reconciliations")[0].url);
    expect(sent.searchParams.has("clientMoneyAccountId")).toBe(false);
  });
});

describe("BankReconciliationDetailPage (D51)", () => {
  const routes = [{ path: "/bank-reconciliations/:id", element: <BankReconciliationDetailPage /> }];

  beforeEach(() => stubBrowser(`/bank-reconciliations/${runId}`));

  it("shows the header, the sides, the groups with their totals, the labels and the information", async () => {
    renderFees(feeUser(), routes, `/bank-reconciliations/${runId}`, serve);

    expect(await screen.findByText("Daily run")).toBeInTheDocument();
    expect(screen.getByText(/SIM-DEMO-USD/)).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Breaks" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Timing" })).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "Known differences" })).toBeInTheDocument();
    expect(screen.getByText("Not explained")).toBeInTheDocument();
    expect(screen.getByText("This should not happen. Report it to the platform team.")).toBeInTheDocument();
    expect(screen.getByText("In suspense")).toBeInTheDocument();
    expect(screen.getByText("Reference not found")).toBeInTheDocument();
    expect(screen.getByText("Trades not settled through the trust account")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /2026-11-22/ })).toHaveAttribute("href", `/statement-lines/${lineId}`);
    expect(screen.getByText("Payments sent to the bank appear on both sides when the statement shows them.")).toBeInTheDocument();
    expect(screen.getByText(/Reserved cash/)).toBeInTheDocument();
    expect(screen.getByText(/Payments in flight/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "History" })).toHaveAttribute(
      "href",
      `/bank-reconciliations/history?clientMoneyAccountId=${usdId}`,
    );
    expect(screen.queryByRole("button", { name: /PDF/ })).not.toBeInTheDocument();
  });

  it("labels the funding of a migration batch not posted yet and links its line (D84)", async () => {
    const migrating = {
      ...run,
      items: [{
        kind: "MigrationNotPosted", class: "Timing", amount: 250000, count: 1, clientMoneyAccountId: null,
        statementLine: { id: lineId, direction: "Credit", valueDate: "2026-11-23", status: "Matched", unmatchedReason: null, note: null },
      }],
    };
    renderFees(feeUser(), routes, `/bank-reconciliations/${runId}`, (request) =>
      path(request) === `/bank-reconciliations/${runId}` ? json(migrating) : serve(request));

    expect(await screen.findByText("Received for a migration batch not posted yet")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: /2026-11-23/ })).toHaveAttribute("href", `/statement-lines/${lineId}`);
  });

  it("labels the items of order fills, links the trades that need action and shows the open settlements (trade-settlement D78)", async () => {
    const settling = {
      ...run,
      openSettlements: { count: 2, amount: -1001.5 },
      items: [
        { kind: "TradesNeedingAction", class: "Break", amount: 400.48, count: 1, statementLine: null, clientMoneyAccountId: null },
        { kind: "UnbookedFills", class: "Break", amount: -1100, count: 1, statementLine: null, clientMoneyAccountId: null },
        { kind: "UnsettledTrades", class: "Timing", amount: 589.52, count: 2, statementLine: null, clientMoneyAccountId: null },
        { kind: "TradeFees", class: "Known", amount: 10, count: 2, statementLine: null, clientMoneyAccountId: null },
      ],
    };
    renderFees(feeUser(), routes, `/bank-reconciliations/${runId}`, (request) =>
      path(request) === `/bank-reconciliations/${runId}` ? json(settling) : serve(request));

    expect(await screen.findByText("Trades that need action")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Open trade settlements" })).toHaveAttribute("href", "/trade-settlements?open=true");
    expect(screen.getByText("Settled trades not booked yet")).toBeInTheDocument();
    expect(screen.getByText("Trades waiting for settlement")).toBeInTheDocument();
    expect(screen.getByText("Trade fees held in the trust account")).toBeInTheDocument();
    expect(screen.getByText(/^Open trade settlements: 2, net -1,001.50/)).toBeInTheDocument();
  });

  it("names the person of a manual run", async () => {
    renderFees(feeUser(), routes, `/bank-reconciliations/${runId}`, (request) =>
      path(request) === `/bank-reconciliations/${runId}`
        ? json({ ...run, trigger: "Manual", ranBy: { id: "11111111-1111-1111-1111-111111111111", name: "Pat Admin" } })
        : undefined,
    );
    expect(await screen.findByText(/Pat Admin/)).toBeInTheDocument();
  });
});

describe("BankReconciliationHistoryPage (D51)", () => {
  const routes = [{ path: "/bank-reconciliations/history", element: <BankReconciliationHistoryPage /> }];

  beforeEach(() => stubBrowser("/bank-reconciliations/history"));

  it("has a numeric cell in the difference (adviser-portal-page-pass PP4)", async () => {
    renderFees(feeUser(), routes, `/bank-reconciliations/history?clientMoneyAccountId=${usdId}`, serve);

    const row = await screen.findByRole("row", { name: /2 breaks/ });
    expect(numericColumns(row.closest("table") as HTMLElement)).toEqual(numericOnly(["Difference"]));
  });

  it("has its status filter standard in the filter bar (adviser-portal-control-widths CW3)", async () => {
    renderFees(feeUser(), routes, `/bank-reconciliations/history?clientMoneyAccountId=${usdId}`, serve);

    await screen.findByRole("row", { name: /2 breaks/ });
    expect(filterBar(document.body)).toEqual({ wrapped: [], notStandard: {} });
  });
  it("lists the runs of the account and filters by status", async () => {
    const { requests } = renderFees(feeUser(), routes, `/bank-reconciliations/history?clientMoneyAccountId=${usdId}`, serve);

    const row = await screen.findByRole("row", { name: /2 breaks/ });
    expect(within(row).getByRole("link")).toHaveAttribute("href", `/bank-reconciliations/${runId}`);
    await chooseOption("Status", "Breaks");
    await waitFor(() => {
      const listed = requestsTo(requests, "GET", "/bank-reconciliations");
      const last = new URL(listed[listed.length - 1].url).searchParams;
      expect(last.get("clientMoneyAccountId")).toBe(usdId);
      expect(last.get("status")).toBe("Breaks");
    });
  });
});

describe("The reports of the firm in the tabs of /reports (D52, adviser-portal-page-structure PS25)", () => {
  const routes = [
    {
      path: "/reports",
      element: <ReportsPage />,
      children: [
        { index: true, element: <ReportsRunTab /> },
        { path: "schedules", element: <ReportsSchedulesTab /> },
        { path: "history", element: <ReportsHistoryTab /> },
      ],
    },
  ];
  const balancesReport = {
    id: "5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22",
    code: "adviser-balances",
    name: "Adviser Balances",
    function: "Cash and holdings for an adviser's book.",
    scope: "Book",
    allowedTriggers: ["manual", "scheduled"],
  };
  const bankReport = {
    id: bankReportId,
    code: "bank-reconciliation",
    name: "Bank reconciliation",
    function: "A stored bank reconciliation of one client money account.",
    scope: "Tenant",
    allowedTriggers: ["manual", "scheduled"],
  };
  const bookSchedule = {
    id: "51515151-5151-5151-5151-515151515151",
    reportId: balancesReport.id,
    reportName: balancesReport.name,
    parameters: { adviserId: "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa", includeClosedAccounts: false },
    cron: "0 9 * * *",
    isActive: true,
    rowVersion: "AAAA",
  };
  const firmSchedule = {
    id: "52525252-5252-5252-5252-525252525252",
    reportId: bankReport.id,
    reportName: bankReport.name,
    parameters: { clientMoneyAccountId: usdId },
    cron: "0 7 * * *",
    isActive: true,
    rowVersion: "AAAB",
  };

  function reports(tenantReports: unknown[] = [bankReport]): Handler {
    return (request) => {
      const p = path(request);
      const scope = new URL(request.url).searchParams.get("scope");
      if (request.method === "GET" && p === "/reports") {
        return json(scope === "Tenant" ? tenantReports : [balancesReport]);
      }
      if (request.method === "GET" && p === "/reports/schedules") {
        // D122: this firm has no schedule for every customer.
        return json(scope === "Tenant" ? [firmSchedule] : scope === "Book" ? [bookSchedule] : []);
      }
      if (request.method === "GET" && p === "/reports/executions") {
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      }
      if (request.method === "POST" && p === "/reports/request") {
        return json({ id: "99999999-0000-0000-0000-000000000001" }, 202);
      }
      return serve(request);
    };
  }

  function headers(name: string) {
    return within(screen.getByRole("table", { name }))
      .getAllByRole("columnheader")
      .map((cell) => cell.textContent);
  }

  beforeEach(() => stubBrowser("/reports"));

  it("lists the reports of an adviser's book and of the firm in one list, with the column For, and no Firm reports", async () => {
    renderFees(feeUser(), routes, "/reports", reports());

    await waitFor(async () =>
      expect(await reportRows()).toEqual([
        ["Adviser Balances", balancesReport.function, "An adviser's book", "Run"],
        ["Bank reconciliation", bankReport.function, "The firm", "Run"],
      ]),
    );
    expect(headers("Reports")).toEqual(["Report", "What it shows", "For", ""]);
    expect(screen.queryByRole("heading", { name: "Firm reports" })).not.toBeInTheDocument();
  });

  it("has no column For when the firm has no report of its own", async () => {
    const { requests } = renderFees(feeUser(), routes, "/reports", reports([]));

    expect(await reportRows()).toEqual([["Adviser Balances", balancesReport.function, "Run"]]);
    await waitFor(() =>
      expect(requests.some((request) => new URL(request.url).searchParams.get("scope") === "Tenant")).toBe(true),
    );
    expect(headers("Reports")).toEqual(["Report", "What it shows", ""]);
  });

  it("runs a report of the firm from the list for a client money account", async () => {
    const { requests } = renderFees(feeUser(), routes, "/reports", reports());

    await waitFor(async () => expect((await reportRows()).map((row) => row[0])).toContain("Bank reconciliation"));
    await runReport("Bank reconciliation");
    const form = within((await screen.findByRole("button", { name: "Generate now" })).closest("form") as HTMLElement);
    await chooseOption("Client money account", "USD · SIM-DEMO-USD", form);
    fireEvent.click(form.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    const posted = requestsTo(requests, "POST", "/reports/request");
    expect(JSON.parse(await posted[0].clone().text())).toEqual({
      reportId: bankReportId,
      parameters: { clientMoneyAccountId: usdId },
    });
  });

  it("lists the schedules of both in one table with the column For, and New schedule offers the reports of both", async () => {
    stubBrowser("/reports/schedules");
    renderFees(feeUser(), routes, "/reports/schedules", reports());

    await waitFor(() => expect(within(screen.getByRole("table", { name: "Schedules" })).getAllByRole("row")).toHaveLength(3));
    expect(headers("Schedules")).toEqual(["Report", "For", "Frequency", "Parameters", "Status", ""]);
    const rows = within(screen.getByRole("table", { name: "Schedules" }))
      .getAllByRole("row")
      .slice(1)
      .map((row) => within(row).getAllByRole("cell").slice(0, 3).map((cell) => cell.textContent));
    expect(rows).toEqual([
      ["Adviser Balances", "An adviser's book", "every day at 09:00"],
      ["Bank reconciliation", "The firm", "every day at 07:00"],
    ]);
    const form = await newSchedule();
    fireEvent.click(within(form).getByLabelText("Report"));
    expect((await screen.findAllByRole("option")).map((option) => option.textContent)).toEqual([
      "Select a report",
      "Adviser Balances",
      "Bank reconciliation",
    ]);
  });

  it("gives History a filter For, An adviser's book first, that reads the runs of the scope chosen", async () => {
    stubBrowser("/reports/history");
    const { requests } = renderFees(feeUser(), routes, "/reports/history", reports());

    const filter = await screen.findByRole("combobox", { name: "For" });
    expect(filter).toHaveTextContent("An adviser's book");
    const scopes = () =>
      requestsTo(requests, "GET", "/reports/executions").map((request) => new URL(request.url).searchParams.get("scope"));
    await waitFor(() => expect(scopes()).toEqual(["Book"]));
    await chooseOption("For", "The firm");
    await waitFor(() => expect(scopes()).toEqual(["Book", "Tenant"]));
  });

  it("gives the client money account a long field and the time of the schedule short, with the actions a form-actions (adviser-portal-control-widths CW2, CW5)", async () => {
    renderFees(feeUser(), routes, "/reports", reports());

    await waitFor(async () => expect((await reportRows()).map((row) => row[0])).toContain("Bank reconciliation"));
    await runReport("Bank reconciliation");
    const form = (await screen.findByRole("button", { name: "Generate now" })).closest("form") as HTMLElement;
    expect(notStandard(form)).toEqual({ "Client money account": "long" });
    expect(formActions(form)).toEqual([["Generate now"]]);
    const tabs = screen.getByRole("navigation", { name: "Reports pages" });
    fireEvent.click(within(tabs).getByRole("link", { name: "Schedules" }));
    const schedule = await newSchedule("Bank reconciliation");
    expect(notStandard(schedule)).toEqual({ Report: "long", "Client money account": "long", Time: "short" });
    expect(formActions(schedule)).toEqual([["Create schedule", "Cancel"]]);
  });

  it("gives an Adviser no column and no filter For, and reads no report of the firm", async () => {
    const { requests } = renderFees(adviser(), routes, "/reports", reports());

    expect(await reportRows()).toEqual([["Adviser Balances", balancesReport.function, "Run"]]);
    expect(headers("Reports")).toEqual(["Report", "What it shows", ""]);
    const tabs = screen.getByRole("navigation", { name: "Reports pages" });
    fireEvent.click(within(tabs).getByRole("link", { name: "History" }));
    expect(await screen.findByText("No runs yet.")).toBeInTheDocument();
    expect(screen.queryByRole("combobox", { name: "For" })).not.toBeInTheDocument();
    expect(requests.some((request) => new URL(request.url).searchParams.get("scope") === "Tenant")).toBe(false);
  });
});

describe("A bank reconciliation of a fund (adviser-portal-managed-funds FU38)", () => {
  const fundBankId = "bbbbbbbb-0000-0000-0000-00000000000f";
  const fundBank = { ...usd, id: fundBankId, currency: "NZD", accountName: "Example Balanced Fund", accountNumber: "SIM-FUND-NZD" };
  const poolRow = { clientMoneyAccount: null, fundBankAccount: fundBank, ...ofFund };
  const fundRun = { ...listItem, ...poolRow, id: "3f2c0000-0000-0000-0000-0000000000f9" };
  const words = `Fund bank account of ${fundName}`;

  it("lists the accounts of the Customers' pool first, then each fund's by its name, and runs one now", async () => {
    stubBrowser("/bank-reconciliations");
    const other = {
      clientMoneyAccount: null, fundBankAccount: { ...fundBank, id: "bbbbbbbb-0000-0000-0000-0000000000f2", accountNumber: "SIM-ACTIVE-NZD" },
      managedFundId: "f0f0f0f0-0000-0000-0000-000000000002", managedFundName: "Active Fund", bankFeed: null, latest: null,
    };
    const { requests } = renderFees(
      feeUser(),
      [{ path: "/bank-reconciliations", element: <BankReconciliationOverviewPage /> }, { path: "/bank-reconciliations/:id", element: <p>Run page</p> }],
      "/bank-reconciliations",
      (request) => {
        if (request.method === "POST") {
          return json({ id: fundRun.id }, 201);
        }
        return path(request) === "/bank-reconciliations/overview"
          ? envelope([{ ...poolRow, bankFeed: null, latest: fundRun }, other, ...overview])
          : serve(request);
      });

    const row = await screen.findByRole("row", { name: /SIM-FUND-NZD/ });
    expect(row).toHaveTextContent(words);
    expect(row).toHaveTextContent("12,512.40");
    expect(screen.getAllByRole("row").slice(1).map((item) => /SIM-[A-Z]+-[A-Z]{3}/.exec(item.textContent ?? "")?.[0]))
      .toEqual(["SIM-DEMO-USD", "SIM-DEMO-NZD", "SIM-OLD-USD", "SIM-ACTIVE-NZD", "SIM-FUND-NZD"]);

    fireEvent.click(within(row).getByRole("button", { name: "Run now" }));
    expect(await screen.findByText("Run page")).toBeInTheDocument();
    expect(JSON.parse(await requestsTo(requests, "POST", "/bank-reconciliations")[0].clone().text())).toEqual({ fundBankAccountId: fundBankId });
  });

  it("shows its run, and the history of its account", async () => {
    stubBrowser(`/bank-reconciliations/${fundRun.id}`);
    const { requests } = renderFees(
      feeUser(),
      [
        { path: "/bank-reconciliations/history", element: <BankReconciliationHistoryPage /> },
        { path: "/bank-reconciliations/:id", element: <BankReconciliationDetailPage /> },
      ],
      `/bank-reconciliations/${fundRun.id}`,
      (request) => path(request) === `/bank-reconciliations/${fundRun.id}`
        ? json({ ...run, ...fundRun })
        : path(request) === "/bank-reconciliations" ? envelope([fundRun, listItem]) : serve(request));

    expect(await screen.findByText(words)).toBeInTheDocument();
    expect(screen.getByText(/SIM-FUND-NZD · NZD/)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("link", { name: "History" }));

    expect(await screen.findByRole("row", { name: /SIM-FUND-NZD/ })).toHaveTextContent(words);
    expect(screen.getByRole("row", { name: /SIM-DEMO-USD/ })).not.toHaveTextContent("Fund bank account");
    const sent = new URL(requestsTo(requests, "GET", "/bank-reconciliations")[0].url).searchParams;
    expect([sent.get("fundBankAccountId"), sent.has("clientMoneyAccountId")]).toEqual([fundBankId, false]);
  });
});

describe("the dealing settlements of a run (adviser-portal-fund-dealing UD28)", () => {
  const route = { path: "/bank-reconciliations/:id", element: <BankReconciliationDetailPage /> };
  const show = (overrides: Record<string, unknown>) => {
    stubBrowser(`/bank-reconciliations/${runId}`);
    renderFees(feeUser(), [route], `/bank-reconciliations/${runId}`, (request) =>
      new URL(request.url).pathname === `/api/bank-reconciliations/${runId}` ? json({ ...run, ...overrides }) : undefined);
    return screen.findByText("Information");
  };

  it("names the units whose money has not moved, with their count, and the open dealing settlements", async () => {
    await show({
      items: [
        { kind: "UnitDealingUnsettled", class: "Timing", amount: 1500, count: 2, statementLine: null, clientMoneyAccountId: null },
        {
          kind: "Suspense", class: "Break", amount: 5, count: 1, clientMoneyAccountId: null,
          statementLine: { id: lineId, direction: "Credit", valueDate: "2026-11-22", status: "Unmatched", unmatchedReason: "SettlementMismatch", note: null },
        },
      ],
      openDealingSettlements: { count: 2, amount: 1500 },
    });

    const item = screen.getByText("Units dealt or compensation credited, money not yet moved").closest("[data-slot=card]") as HTMLElement;
    expect(item).toHaveTextContent("2 transactions");
    expect(screen.getByText("Open dealing settlements: 2, 1,500.00 USD")).toBeInTheDocument();
    // An item of a run has no reference, so it cannot say of which kind the settlement is.
    expect(screen.getByText("Does not match the settlement it names")).toBeInTheDocument();
  });

  it("says nothing of dealing settlements when none is open", async () => {
    await show({ openDealingSettlements: { count: 0, amount: 0 } });

    expect(screen.queryByText(/Open dealing settlements/)).not.toBeInTheDocument();
  });
});
