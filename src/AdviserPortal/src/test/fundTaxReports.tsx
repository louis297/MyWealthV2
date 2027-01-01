import { CustomerReportsTab } from "@/features/customers/CustomerDetailPage";
import { ReportBatchPage, ReportsBatchesTab } from "@/features/reports/ReportBatches";
import { ReportsHistoryTab, ReportsPage, ReportsRunTab, ReportsSchedulesTab } from "@/features/reports/ReportsPage";
import type { CurrentUser } from "@/features/session/sessionSlice";
import { feeUser, json, renderFees, stubBrowser } from "@/test/fees";
import { fundReads, page } from "@/test/managedFunds";

// adviser-portal-fund-tax-statements "Pages that exist": the three reports of fund-tax-statements §4, as the catalog has them, and the
// pages that list them.

const ofCustomer = { scope: "Customer", everyCustomer: false };
export const statementReport = {
  ...ofCustomer, id: "431c6a98-275f-4e9a-960e-dafd251fc316", code: "customer-fund-tax-statement", name: "Fund Tax Statement",
  function: "Income of managed funds attributed to one customer in one tax year.", allowedTriggers: ["manual"],
};
export const exitNoticeReport = {
  ...ofCustomer, id: "31083fa9-e73d-4366-bdb1-1bf4709e8575", code: "customer-fund-exit-notice", name: "Fund Exit Notice",
  function: "What a fund did for a unit holder who left.", allowedTriggers: ["event"],
};
export const returnReport = {
  id: "51870a5a-dcb7-4361-aa6b-96f56bca8c9b", code: "fund-tax-return-report", name: "Fund Tax Return Report", scope: "Tenant",
  function: "The return figures of one fund for one tax year.", allowedTriggers: ["manual"],
};
export const customerStatement = {
  id: "9a3d7e15-5c2b-4f80-b6e4-3d1f8a0c2e77", code: "customer-statement", name: "Customer Statement", scope: "Customer", everyCustomer: true,
  function: "A statement of one customer.", allowedTriggers: ["manual", "scheduled"],
};
export const transactionsReport = {
  ...ofCustomer, id: "8c4e1a20-7b3d-4f6a-9e15-2d0c6b8a4f11", code: "customer-transactions", name: "Customer Transactions",
  function: "Lists cash and security activity for one customer.", allowedTriggers: ["manual", "scheduled"],
};
export const balancesReport = {
  id: "5a9d3c70-2e84-4b1f-8c36-7f1e0a9d5b22", code: "adviser-balances", name: "Adviser Balances", scope: "Book",
  function: "Cash and holdings for an adviser's book.", allowedTriggers: ["manual", "scheduled"],
};

/** A run of a report, as History lists it. */
export const run = (report: { id: string; name: string }, overrides: Record<string, unknown> = {}) => ({
  id: `run-${report.id}`, reportId: report.id, reportName: report.name, status: "Succeeded", triggerKind: "Manual", created: "2028-05-10T02:05:00+00:00",
  asOf: null, parameters: {}, ...overrides,
});

const catalog: Record<string, unknown[]> = {
  Customer: [exitNoticeReport, statementReport, transactionsReport, customerStatement], Tenant: [returnReport], Book: [balancesReport],
};

export const reportsCustomerId = "c1c1c1c1-0000-4000-8000-000000000001";
const routes = [
  { path: "/customers/:id/reports", element: <CustomerReportsTab /> },
  {
    path: "/reports",
    element: <ReportsPage />,
    children: [
      { index: true, element: <ReportsRunTab /> },
      { path: "schedules", element: <ReportsSchedulesTab /> },
      { path: "history", element: <ReportsHistoryTab /> },
      { path: "batches", element: <ReportsBatchesTab /> },
    ],
  },
  { path: "/reports/batches/:id", element: <ReportBatchPage /> },
];

/** Renders `/reports` and what is under it, or the tab Reports of a customer, with the catalog above by scope and no run. */
export function renderFundTaxReports(path: string, answers: Record<string, unknown> = {}, me: CurrentUser = feeUser()) {
  stubBrowser(path);
  return renderFees(me, routes, path, fundReads({
    "/reports": (request: Request) => json(catalog[new URL(request.url).searchParams.get("scope") ?? ""] ?? []),
    "/reports/executions": page([]), "/reports/schedules": [], "/reports/batches": page([]),
    [`/users/customers/${reportsCustomerId}/automatic-reports`]: [],
    ...answers,
  }));
}
