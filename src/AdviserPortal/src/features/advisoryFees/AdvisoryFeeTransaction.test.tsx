import { screen, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { TransactionDetailPage } from "@/features/transactions/TransactionDetailPage";
import { TransactionsListPage } from "@/features/transactions/TransactionsListPage";
import { accountA, custodialAccount, page } from "@/test/advisoryFees";
import { adviser, feeUser, json, renderFees, stubBrowser, type Handler } from "@/test/fees";
import { accountPageRoute } from "@/test/accountPage";

const routes = [
  { path: "/transactions", element: <TransactionsListPage /> },
  { path: "/transactions/:id", element: <TransactionDetailPage /> },
  accountPageRoute,
];

/** advisory-fee-collection §8.1: the first collection of A1, 400.00 of 595.89. */
function feeTransaction(overrides: Record<string, unknown> = {}) {
  return {
    id: "tx-fee-1",
    tenantId: "22222222-2222-2222-2222-222222222222",
    type: "Fee",
    source: { kind: "AdvisoryFeeRun", id: "run-may-2" },
    cash: [
      {
        accountId: accountA,
        customerId: "cccccccc-cccc-cccc-cccc-cccccccccccc",
        role: "Fee",
        amount: -400,
        currency: "NZD",
        fee: { kind: "Advisory", scheduleId: null, chargeId: "chg-a1", basisAmount: 800000, amount: 400, currency: "NZD" },
      },
    ],
    security: [],
    bookedAt: "2027-05-02T13:30:02Z",
    memo: "Advisory fee",
    reference: null,
    originalTransactionId: null,
    reversedByTransactionId: null,
    rowVersion: "AAAA",
    advisoryFee: { chargeId: "chg-a1", periodFrom: "2027-04-01", periodTo: "2027-04-30", days: 30, chargeAmount: 595.89 },
    ...overrides,
  };
}

const wholeCharge = feeTransaction({
  id: "tx-fee-2",
  cash: [
    {
      accountId: accountA,
      customerId: "cccccccc-cccc-cccc-cccc-cccccccccccc",
      role: "Fee",
      amount: -615.96,
      currency: "NZD",
      fee: { kind: "Advisory", scheduleId: null, chargeId: "chg-a2", basisAmount: 812000, amount: 615.96, currency: "NZD" },
    },
  ],
  advisoryFee: { chargeId: "chg-a2", periodFrom: "2027-05-01", periodTo: "2027-05-31", days: 31, chargeAmount: 615.96 },
});

function serve(items: unknown[]): Handler {
  return (request) => {
    const url = new URL(request.url);
    if (request.method !== "GET") {
      return undefined;
    }
    if (url.pathname === "/api/transactions") {
      return json(page(items));
    }
    const one = (items as { id: string }[]).find((item) => url.pathname === `/api/transactions/${item.id}`);
    if (one) {
      return json(one);
    }
    if (url.pathname === `/api/accounts/${accountA}`) {
      return json(custodialAccount({ unpaidAdvisoryFee: 0, availableCash: 0 }));
    }
    if (url.pathname === `/api/accounts/${accountA}/holdings`) {
      return json({ items: [] });
    }
    return undefined;
  };
}

describe("an advisory fee collection on the transaction pages (adviser-portal-advisory-fees FA26, FA27)", () => {
  beforeEach(() => {
    stubBrowser("/transactions/tx-fee-1");
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("reads Advisory fee with the source, the section, the charge link and the leg line, for a part of a charge (FA27)", async () => {
    renderFees(feeUser(), routes, "/transactions/tx-fee-1", serve([feeTransaction()]));

    expect(await screen.findByText("Advisory fee", { selector: "[data-slot=badge]" })).toBeInTheDocument();
    expect(screen.getByText("Source: Advisory fee run")).toBeInTheDocument();
    expect(screen.getAllByRole("link", { name: "Advisory fee run" })[0]).toHaveAttribute("href", "/fees/advisory-runs/run-may-2");
    expect(
      screen.getByText("This transaction collected 400.00 NZD of the charge of 595.89 NZD for 2027-04-01 to 2027-04-30 (30 days)."),
    ).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "View the charge" })).toHaveAttribute(
      "href",
      `/accounts/${accountA}/advisory-fee/charges/chg-a1`,
    );
    expect(screen.getByText("Advisory fee 400.00 NZD. Average value of the period 800,000.00 NZD.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "View schedule" })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("says it collected the charge when the leg is the whole charge, and shows no run link to an Adviser (FA27)", async () => {
    renderFees(adviser(), routes, "/transactions/tx-fee-2", serve([wholeCharge]));

    expect(
      await screen.findByText("This transaction collected the charge of 615.96 NZD for 2027-05-01 to 2027-05-31 (31 days)."),
    ).toBeInTheDocument();
    expect(screen.getByText("Source: Advisory fee run")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Advisory fee run" })).not.toBeInTheDocument();
  });

  it("reads Advisory fee in the Type cell of the transactions list, with the fee leg in Cash (FA26)", async () => {
    renderFees(feeUser(), routes, "/transactions", serve([feeTransaction()]));

    // The Type cell is the link to the transaction.
    const link = await screen.findByRole("link", { name: "Advisory fee" });
    expect(link).toHaveAttribute("href", "/transactions/tx-fee-1");
    expect(await within(link.closest("tr") as HTMLElement).findByText(/fee -400.00 NZD/)).toBeInTheDocument();
  });

  it("reads Advisory fee in the account activity, with the leg and no incl. fee line (FA26)", async () => {
    renderFees(feeUser(), routes, `/accounts/${accountA}/activity`, serve([feeTransaction()]));

    // The Type cell is the link to the transaction (names-not-ids B6); the tab "Advisory fee" is a link too.
    const table = await screen.findByRole("table", { name: "Activity" });
    const link = within(table).getByRole("link", { name: "Advisory fee" });
    expect(link).toHaveAttribute("href", "/transactions/tx-fee-1");
    const row = within(link.closest("tr") as HTMLElement);
    expect(row.getByText("-400.00 NZD")).toBeInTheDocument();
    expect(row.queryByText(/incl\. fee/)).not.toBeInTheDocument();
  });
});
