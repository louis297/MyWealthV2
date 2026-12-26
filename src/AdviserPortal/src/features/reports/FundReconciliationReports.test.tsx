import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { ReportsHistoryTab, ReportsPage, ReportsRunTab, ReportsSchedulesTab } from "@/features/reports/ReportsPage";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { feeUser, json, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { fundName, ofFund } from "@/test/managedFunds";
import { newSchedule, runReport } from "@/test/reports";

const bankReport = {
  id: "3e7b9d14-6c2a-4f58-b0e1-9a4d2c7f8e33",
  code: "bank-reconciliation",
  name: "Bank reconciliation",
  function: "A stored bank reconciliation of one bank account.",
  scope: "Tenant",
  allowedTriggers: ["manual", "scheduled"],
};
const custodianReport = {
  id: "8b2e6d47-4f9a-4c13-a8e5-7d0c2f6a1ebb",
  code: "custodian-reconciliation",
  name: "Custodian Reconciliation Report",
  function: "One stored custodian reconciliation of an account at the custodian.",
  scope: "Tenant",
  allowedTriggers: ["manual", "scheduled"],
};

const bank = (id: string, accountNumber: string) =>
  ({ id, currency: "NZD", bankName: "Simulator Bank", accountName: "Account", accountNumber, isActive: true });
const custody = (id: string, accountNumber: string) =>
  ({ id, currency: "NZD", custodianName: "Simulator Custody", accountName: "Nominees", accountNumber, isActive: true });
const firmBankId = "bbbbbbbb-0000-0000-0000-000000000001";
const fundBankId = "bbbbbbbb-0000-0000-0000-00000000000f";
const firmCustodyId = "55555555-0000-0000-0000-000000000001";
const fundCustodyId = "55555555-0000-0000-0000-00000000000f";
const pool = { managedFundId: null, managedFundName: null };

const fundCustodyRun = {
  id: "66666666-0000-0000-0000-00000000000f",
  safekeepingAccount: null,
  fundSafekeepingAccount: custody(fundCustodyId, "SK-FUND"),
  ...ofFund,
  trigger: "Scheduled",
  ranAt: "2026-11-24T02:00:00Z",
  ranBy: null,
  status: "Agreed",
  positionsAt: "2026-11-24T02:00:00Z",
  breakCount: 0,
  timingCount: 0,
  agreedCount: 1,
  transfersInFlight: 0,
  fillsNotDelivered: 0,
};

const page = (items: unknown[]) => json({ items, page: 1, pageSize: 20, totalCount: items.length });

const schedule = (id: string, report: { id: string; name: string }, parameters: Record<string, unknown>) =>
  ({ id, reportId: report.id, reportName: report.name, parameters, cron: "0 7 * * *", isActive: true, rowVersion: "AAAB" });
const execution = (id: string, report: { id: string; name: string }, parameters: Record<string, unknown>) =>
  ({ id, reportId: report.id, reportName: report.name, status: "Succeeded", triggerKind: "Manual", created: "2026-11-24T02:05:00+00:00", parameters });

const serve: Handler = (request) => {
  const url = new URL(request.url);
  const tenant = url.searchParams.get("scope") === "Tenant";
  switch (`${request.method} ${url.pathname.replace(/^\/api/, "")}`) {
    case "GET /reports":
      return json(tenant ? [bankReport, custodianReport] : []);
    case "GET /reports/schedules":
      return json(tenant
        ? [
            schedule("51515151-0000-0000-0000-000000000001", bankReport, { fundBankAccountId: fundBankId }),
            schedule("51515151-0000-0000-0000-000000000002", custodianReport, { fundSafekeepingAccountId: fundCustodyId }),
          ]
        : []);
    case "GET /reports/executions":
      return page([
        execution("e3e3e3e3-0000-4000-8000-000000000001", bankReport, { fundBankAccountId: fundBankId }),
        execution("e3e3e3e3-0000-4000-8000-000000000002", custodianReport, { fundSafekeepingAccountId: fundCustodyId, reconciliationId: fundCustodyRun.id }),
        execution("e3e3e3e3-0000-4000-8000-000000000003", bankReport, { clientMoneyAccountId: firmBankId }),
      ]);
    case "GET /bank-reconciliations/overview":
      return page([
        { clientMoneyAccount: null, fundBankAccount: bank(fundBankId, "BK-FUND"), ...ofFund, bankFeed: null, latest: null },
        { clientMoneyAccount: bank(firmBankId, "BK-FIRM"), fundBankAccount: null, ...pool, bankFeed: null, latest: null },
      ]);
    case "GET /custodian-reconciliations/overview":
      return page([
        { safekeepingAccount: null, fundSafekeepingAccount: custody(fundCustodyId, "SK-FUND"), ...ofFund, custodianFeed: null, latest: fundCustodyRun },
        { safekeepingAccount: custody(firmCustodyId, "SK-FIRM"), fundSafekeepingAccount: null, ...pool, custodianFeed: null, latest: null },
      ]);
    case "GET /custodian-reconciliations":
      return page(url.searchParams.get("fundSafekeepingAccountId") === fundCustodyId ? [fundCustodyRun] : []);
    case "POST /reports/request":
      return json({ id: "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee" }, 202);
    case "POST /reports/schedules":
      return json({ id: "51515151-0000-0000-0000-000000000009" }, 201);
    default:
      return undefined;
  }
};

/** FU40: a fund's account in a select, in History and in a schedule. */
const fundBankLabel = `NZD BK-FUND (${fundName})`;
const fundCustodyLabel = `NZD SK-FUND (${fundName})`;

describe("The two reconciliation reports for an account of a fund (adviser-portal-managed-funds FU40)", () => {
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

  function open(path: string) {
    stubBrowser(path);
    return renderFees(feeUser(), routes, path, serve);
  }

  async function sentTo(requests: Request[], path: string) {
    return JSON.parse(await requestsTo(requests, "POST", path)[0].clone().text()) as { parameters: unknown };
  }

  async function options(label: string, form: ReturnType<typeof within>) {
    await openSelect(label, form);
    const names = screen.getAllByRole("option").map((option) => option.textContent);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    return names;
  }

  const generateForm = async () => within((await screen.findByRole("button", { name: "Generate now" })).closest("form") as HTMLElement);

  beforeEach(() => stubBrowser("/reports"));

  it("offers a fund's bank account after the firm's own, and sends it in the field of its kind", async () => {
    const { requests } = open("/reports");
    await runReport("Bank reconciliation");
    const form = await generateForm();
    await waitFor(async () =>
      expect(await options("Client money account", form)).toEqual(["Select a client money account", "NZD · BK-FIRM", fundBankLabel]));
    await chooseOption("Client money account", fundBankLabel, form);
    fireEvent.click(form.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect((await sentTo(requests, "/reports/request")).parameters).toEqual({ fundBankAccountId: fundBankId });
  });

  it("offers a fund's safekeeping account with its runs, and sends it in the field of its kind", async () => {
    const { requests } = open("/reports");
    await runReport("Custodian Reconciliation Report");
    const form = await generateForm();
    await waitFor(async () =>
      expect(await options("Safekeeping account", form)).toEqual([
        "Select a safekeeping account", "NZD · Simulator Custody · SK-FIRM", fundCustodyLabel,
      ]));
    await chooseOption("Safekeeping account", fundCustodyLabel, form);
    await waitFor(async () => expect(await options("Run", form)).toEqual(["The newest run", "2026-11-24 15:00 · Agreed"]));
    await chooseOption("Run", "2026-11-24 15:00 · Agreed", form);
    fireEvent.click(form.getByRole("button", { name: "Generate now" }));

    expect(await screen.findByRole("region", { name: "Run queued" })).toBeInTheDocument();
    expect((await sentTo(requests, "/reports/request")).parameters)
      .toEqual({ fundSafekeepingAccountId: fundCustodyId, reconciliationId: fundCustodyRun.id });
  });

  it.each([
    ["Bank reconciliation", "Client money account", fundBankLabel, { fundBankAccountId: fundBankId }],
    ["Custodian Reconciliation Report", "Safekeeping account", fundCustodyLabel, { fundSafekeepingAccountId: fundCustodyId }],
  ])("schedules the %s for an account of a fund", async (report, field, label, parameters) => {
    const { requests } = open("/reports/schedules");
    const form = within(await newSchedule(report));
    await chooseOption(field, label, form);
    fireEvent.click(form.getByRole("button", { name: "Create schedule" }));

    expect(await screen.findByText("Schedule saved")).toBeInTheDocument();
    expect((await sentTo(requests, "/reports/schedules")).parameters).toEqual(parameters);
  });

  it("names the fund's account in a schedule, and has it selected when the schedule is edited", async () => {
    open("/reports/schedules");
    const table = await screen.findByRole("table", { name: "Schedules" });
    const cells = () => within(table).getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell")[3].textContent);
    await waitFor(() => expect(cells()).toEqual([fundBankLabel, fundCustodyLabel]));

    const edit = (name: RegExp) => fireEvent.click(within(within(table).getByRole("row", { name })).getByRole("button", { name: "Edit" }));
    edit(/Bank reconciliation/);
    await waitFor(() => expect(screen.getByLabelText("Client money account")).toHaveTextContent(fundBankLabel));
    edit(/Custodian Reconciliation Report/);
    await waitFor(() => expect(screen.getByLabelText("Safekeeping account")).toHaveTextContent(fundCustodyLabel));
  });

  it("names the fund's account of a run in History", async () => {
    open("/reports/history");
    await chooseOption("For", "The firm");
    const table = await screen.findByRole("table", { name: "History" });
    await waitFor(() =>
      expect(within(table).getAllByRole("row").slice(1).map((row) => within(row).getAllByRole("cell")[4].textContent))
        .toEqual([fundBankLabel, `${fundCustodyLabel}, a chosen run`, ""]));
  });
});
