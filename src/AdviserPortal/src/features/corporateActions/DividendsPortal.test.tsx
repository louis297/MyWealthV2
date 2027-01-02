import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { kindLabel as reconciliationKindLabel } from "@/features/bankReconciliations/bankReconciliationLabels";
import { CorporateActionFormPage } from "@/features/corporateActions/CorporateActionFormPage";
import { CorporateActionPage } from "@/features/corporateActions/CorporateActionPage";
import { CorporateActionsPage } from "@/features/corporateActions/CorporateActionsPage";
import type { CorporateAction, CorporateActionEntitlement } from "@/features/corporateActions/corporateActionsApi";
import { MatchStatementLinePage } from "@/features/statementLines/MatchStatementLinePage";
import { StatementLineDetailPage } from "@/features/statementLines/StatementLineDetailPage";
import { reasonLabel } from "@/features/statementLines/statementLineLabels";
import { TransactionDetailPage } from "@/features/transactions/TransactionDetailPage";
import { chooseOption } from "@/test/chooseOption";
import { adviser, feeUser, json, renderFees, requestsTo, stubBrowser } from "@/test/fees";
import { numericColumns, numericOnly } from "@/test/numeric";
import { notStandard } from "@/test/fieldWidths";
import { accountPageRoute } from "@/test/accountPage";

const actionId = "aaaaaaaa-1111-1111-1111-aaaaaaaaaaaa";
const instrumentId = "99999999-9999-9999-9999-999999999999";
const accountId = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb";
const customerId = "cccccccc-cccc-cccc-cccc-cccccccccccc";
const postingId = "dddddddd-dddd-dddd-dddd-dddddddddddd";
const lineId = "eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee";

function dividend(overrides: Partial<CorporateAction> = {}): CorporateAction {
  return {
    id: actionId,
    instrument: { id: instrumentId, symbol: "ACME.SIM", name: "Acme Simulated Holdings" },
    kind: "Dividend",
    ratioNew: null,
    ratioHeld: null,
    exDate: "2026-11-26",
    recordDate: null,
    paymentDate: "2026-11-30",
    origin: "Feed",
    status: "Effective",
    memo: null,
    createdBy: null,
    createdAt: "2026-11-24T03:15:02Z",
    effectiveAt: "2026-11-26T00:00:02Z",
    effectiveBy: null,
    appliedAt: null,
    cancelledAt: null,
    cancelledBy: null,
    cancelNote: null,
    entitlements: { total: 2, posted: 0, pending: 2, notApplied: 0 },
    dividend: {
      amountPerShare: 1, currency: "USD", taxSource: "Foreign", imputationCreditPerShare: 0, foreignTaxRatePercent: 15,
      reinvestmentPrice: 25,
    },
    payment: { expectedAmount: 103, receivedAmount: 103.02, difference: 0.02, currency: "USD", statementLineId: lineId, paidAt: null },
    election: {
      status: "Accepted", quantity: 78.82352941, attempts: 1, reason: null, sharesReceived: null, releasedBy: null, releasedAt: null,
      note: null,
    },
    rowVersion: "AAAA",
    ...overrides,
  };
}

function entitlement(overrides: Partial<CorporateActionEntitlement> = {}): CorporateActionEntitlement {
  return {
    accountId,
    accountName: "Demo custodial brokerage",
    customerId,
    customerName: "Casey Customer",
    status: "Posted",
    reason: null,
    quantityBefore: null,
    quantityAfter: null,
    transactionId: postingId,
    postedAt: "2026-11-24T04:10:31Z",
    entitledQuantity: 100,
    grossAmount: 100,
    foreignTax: 15,
    currency: "USD",
    reinvests: true,
    participatingQuantity: 78.82352941,
    reinvestedQuantity: 2.68,
    netAmount: 67,
    netCurrency: "USD",
    ...overrides,
  };
}

function path(request: Request) {
  return new URL(request.url).pathname;
}

const page = <T,>(items: T[]) => json({ items, page: 1, pageSize: 20, totalCount: items.length });

describe("Dividends (dividends D94–D101)", () => {
  beforeEach(() => {
    stubBrowser("/");
  });

  it("D94 lists a dividend with its amount per share and status, and filters by kind", async () => {
    const rows = [dividend(), dividend({ id: "x2", status: "Applied" }), dividend({ id: "x3", payment: { ...dividend().payment!, paidAt: "2026-11-30T04:10:02Z" } })];
    const { requests } = renderFees(feeUser(), [{ path: "/corporate-actions", element: <CorporateActionsPage /> }], "/corporate-actions",
      (request) => (path(request) === "/api/corporate-actions" ? page(rows) : undefined));

    const table = await screen.findByRole("table", { name: "Corporate actions" });
    expect(await within(table).findAllByText("Dividend")).toHaveLength(3);
    expect(within(table).getAllByText("1.00 USD per share")).toHaveLength(3);
    expect(within(table).getByText("Waiting for payment")).toBeInTheDocument();
    expect(within(table).getByText("Paid")).toBeInTheDocument();
    expect(within(table).getByText("Being paid")).toBeInTheDocument();
    await chooseOption("Kind", "Dividend");
    await waitFor(() =>
      expect(requestsTo(requests, "GET", "/corporate-actions").some((request) => request.url.includes("kind=Dividend"))).toBe(true));
  });

  it("shows the status of each dividend as a status badge with its tone (adviser-portal-page-pass PP2, PP3)", async () => {
    const rows = [dividend(), dividend({ id: "x2", status: "Applied" }), dividend({ id: "x3", payment: { ...dividend().payment!, paidAt: "2026-11-30T04:10:02Z" } })];
    renderFees(feeUser(), [{ path: "/corporate-actions", element: <CorporateActionsPage /> }], "/corporate-actions",
      (request) => (path(request) === "/api/corporate-actions" ? page(rows) : undefined));

    const table = await screen.findByRole("table", { name: "Corporate actions" });
    expect(await within(table).findByText("Waiting for payment")).toHaveAttribute("data-tone", "progress");
    expect(within(table).getByText("Being paid")).toHaveAttribute("data-tone", "progress");
    expect(within(table).getByText("Paid")).toHaveAttribute("data-tone", "done");
  });

  describe("D95, D97 one dividend", () => {
    const routes = [{ path: "/corporate-actions/:id", element: <CorporateActionPage /> }];

    function handler(item: CorporateAction, rows: CorporateActionEntitlement[] = [entitlement()]) {
      return (request: Request) => {
        if (path(request) === `/api/corporate-actions/${actionId}` && request.method === "GET") {
          return json(item);
        }
        if (path(request) === `/api/corporate-actions/${actionId}/entitlements`) {
          return page(rows);
        }
        if (path(request) === `/api/corporate-actions/${actionId}/pay-in-cash`) {
          return new Response(null, { status: 204 });
        }
        return undefined;
      };
    }

    it("has numeric cells in the shares and the amounts of the entitlements (adviser-portal-page-pass PP4)", async () => {
      renderFees(feeUser(), routes, `/corporate-actions/${actionId}`, handler(dividend()));

      const table = await screen.findByRole("table", { name: "Entitlements" });
      await within(table).findByText("Casey Customer");
      expect(numericColumns(table)).toEqual(numericOnly(["Shares", "Gross", "Foreign tax", "Net"]));
    });

    it("shows the terms, the payment with its difference in the attention colour, the election and the entitlements", async () => {
      renderFees(feeUser(), routes, `/corporate-actions/${actionId}`, handler(dividend({ election: { ...dividend().election!, sharesReceived: 2.68 } })));

      expect(await screen.findByText("Foreign company")).toBeInTheDocument();
      expect(screen.getByText("15 %")).toBeInTheDocument();
      expect(screen.getByText("25.00 USD")).toBeInTheDocument();
      expect(screen.getByText("Customers are owed 103.00 USD")).toBeInTheDocument();
      expect(screen.getByText("The custodian paid 103.02 USD")).toBeInTheDocument();
      expect(screen.getByText("Difference 0.02 USD")).toHaveClass("text-status-attention-foreground");
      expect(screen.getByText("Accepted by the custodian")).toBeInTheDocument();
      expect(screen.getByText("2.68 shares received")).toBeInTheDocument();
      const table = screen.getByRole("table", { name: "Entitlements" });
      expect(await within(table).findByText("2.68 new shares")).toBeInTheDocument();
      expect(within(table).getByText("100.00 USD")).toBeInTheDocument();
      expect(within(table).getByText("15.00 USD")).toBeInTheDocument();
      expect(within(table).getByText("67.00 USD")).toBeInTheDocument();
      expect(screen.queryByText(/Every .* shares become/)).not.toBeInTheDocument();
    });

    it("shows a dividend with no plan and no receipt yet", async () => {
      renderFees(feeUser(), routes, `/corporate-actions/${actionId}`, handler(dividend({
        dividend: { ...dividend().dividend!, reinvestmentPrice: null, taxSource: "NewZealand", foreignTaxRatePercent: 0, imputationCreditPerShare: 0.28 },
        payment: { expectedAmount: 93.5, receivedAmount: null, difference: null, currency: "USD", statementLineId: null, paidAt: null },
        election: null,
      })));

      expect(await screen.findByText("New Zealand company")).toBeInTheDocument();
      expect(screen.getByText("No reinvestment plan")).toBeInTheDocument();
      expect(screen.getByText("Not received yet")).toBeInTheDocument();
    });

    it("offers Pay in cash on a dividend that waits for shares, with a required note", async () => {
      const { requests } = renderFees(feeUser(), routes, `/corporate-actions/${actionId}`, handler(dividend()));

      fireEvent.click(await screen.findByRole("button", { name: "Pay in cash" }));
      expect(screen.getByText("No new shares arrived for this dividend. Every customer is paid in cash.")).toBeInTheDocument();
      fireEvent.change(screen.getByLabelText("Note"), { target: { value: "The registry issued no shares" } });
      fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

      await waitFor(() => expect(requestsTo(requests, "POST", `/corporate-actions/${actionId}/pay-in-cash`)).toHaveLength(1));
      const sent = await requestsTo(requests, "POST", `/corporate-actions/${actionId}/pay-in-cash`)[0].json();
      expect(sent).toEqual({ rowVersion: "AAAA", note: "The registry issued no shares" });
    });

    it("words Apply now on a hand-entered dividend as fixing the entitlements, and an Adviser gets no Pay in cash", async () => {
      renderFees(feeUser(), routes, `/corporate-actions/${actionId}`, handler(dividend({
        origin: "Manual", status: "Announced", exDate: "2020-01-01", effectiveAt: null, payment: null, election: null,
      })));

      expect(await screen.findByRole("button", { name: "Fix the entitlements now" })).toBeInTheDocument();
    });

    it("shows no Pay in cash to an Adviser", async () => {
      renderFees(adviser(), routes, `/corporate-actions/${actionId}`, handler(dividend()));

      await screen.findByText("Foreign company");
      expect(screen.queryByRole("button", { name: "Pay in cash" })).not.toBeInTheDocument();
    });
  });

  describe("the end of a dividend (dividends R67 to R70, D133)", () => {
    const routes = [{ path: "/corporate-actions/:id", element: <CorporateActionPage /> }];
    const itemPath = `/corporate-actions/${actionId}`;
    const me = { id: feeUser().id, name: feeUser().name };
    const tia = { id: "tia", name: "Tia Admin" };
    const fundPayment = { managedFundId: "f-1", managedFundName: "Example Balanced Fund", status: "Pending" as const, expectedAmount: 850, receivedAmount: null, income: null };
    const unpaid = { expectedAmount: 93.5, receivedAmount: null, difference: null, currency: "USD", statementLineId: null, paidAt: null };
    const waiting = (overrides: Partial<CorporateAction> = {}) => dividend({ payment: unpaid, election: null, ...overrides });
    const proposed = (by = tia) => ({ reason: "Entered ten times too high", proposedBy: by, proposedAt: "2026-12-09T03:15:02Z", approvedBy: null, endedAt: null });

    function open(item: CorporateAction, user = feeUser(), status = 204) {
      return renderFees(user, routes, itemPath, (request) => {
        if (request.method === "POST") {
          return status === 204 ? new Response(null, { status }) : json({ title: "Conflict", status, code: "stale_row_version" }, status);
        }
        return path(request) === `/api${itemPath}` ? json(item) : path(request) === `/api${itemPath}/entitlements` ? page([entitlement({ status: "NotApplied", reason: "Ended", transactionId: null })]) : undefined;
      });
    }

    it("proposes the end of a dividend that waits for its payment, with a reason", async () => {
      const { requests } = open(waiting());

      fireEvent.click(await screen.findByRole("button", { name: "End this dividend" }));
      expect(screen.getByText(/Nothing changes until a second TenantAdmin approves it\./)).toBeInTheDocument();
      fireEvent.change(screen.getByLabelText("Why"), { target: { value: "The company cancelled it" } });
      fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

      await waitFor(() => expect(requestsTo(requests, "POST", `${itemPath}/propose-end`)).toHaveLength(1));
      expect(await requestsTo(requests, "POST", `${itemPath}/propose-end`)[0].json()).toEqual({ rowVersion: "AAAA", reason: "The company cancelled it" });
    });

    it.each<[string, CorporateAction]>([
      ["that every pool was paid", dividend({ election: null, fundPayments: [{ ...fundPayment, receivedAmount: 850 }] })],
      ["that did not go ex", waiting({ status: "Announced", payment: null })],
      ["that is applied", waiting({ status: "Applied" })],
    ])("offers no end of a dividend %s", async (_case, item) => {
      open(item);

      await screen.findByText("Foreign company");
      expect(screen.queryByRole("button", { name: "End this dividend" })).not.toBeInTheDocument();
    });

    it("offers the end while only a fund waits for its payment", async () => {
      open(dividend({ election: null, entitlements: { total: 3, posted: 2, pending: 1, notApplied: 0 }, fundPayments: [fundPayment] }));

      expect(await screen.findByRole("button", { name: "End this dividend" })).toBeInTheDocument();
    });

    it("lets a second TenantAdmin approve the end after a last question", async () => {
      const { requests } = open(waiting({ end: proposed() }));

      expect(await screen.findByText(/^Tia Admin proposed to end this dividend, .*: Entered ten times too high$/)).toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Withdraw the proposal" })).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "End this dividend" })).not.toBeInTheDocument();
      fireEvent.click(screen.getByRole("button", { name: "Approve the end" }));
      expect(requestsTo(requests, "POST", `${itemPath}/approve-end`)).toHaveLength(0);
      expect(screen.getByText(/It cannot be undone\./)).toBeInTheDocument();
      fireEvent.click(screen.getByRole("button", { name: "End the dividend" }));

      await waitFor(() => expect(requestsTo(requests, "POST", `${itemPath}/approve-end`)).toHaveLength(1));
      expect(await requestsTo(requests, "POST", `${itemPath}/approve-end`)[0].json()).toEqual({ rowVersion: "AAAA" });
    });

    it("lets the person who proposed it withdraw only, and says who must approve", async () => {
      const { requests } = open(waiting({ end: proposed(me) }));

      expect(await screen.findByText("A second TenantAdmin must approve it.")).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Approve the end" })).not.toBeInTheDocument();
      fireEvent.click(screen.getByRole("button", { name: "Withdraw the proposal" }));

      await waitFor(() => expect(requestsTo(requests, "POST", `${itemPath}/withdraw-end`)).toHaveLength(1));
      expect(await requestsTo(requests, "POST", `${itemPath}/withdraw-end`)[0].json()).toEqual({ rowVersion: "AAAA" });
    });

    it("says that somebody else changed the dividend, and reads it again", async () => {
      const { requests } = open(waiting({ end: proposed(me) }), feeUser(), 409);

      fireEvent.click(await screen.findByRole("button", { name: "Withdraw the proposal" }));

      expect(await screen.findByText("Someone else changed this corporate action.")).toBeInTheDocument();
      await waitFor(() => expect(requestsTo(requests, "GET", itemPath).length).toBeGreaterThan(1));
    });

    it("shows an Adviser the proposal and no action", async () => {
      open(waiting({ end: proposed() }), adviser());

      expect(await screen.findByText(/^Tia Admin proposed to end this dividend/)).toBeInTheDocument();
      for (const name of ["Approve the end", "Withdraw the proposal", "End this dividend"]) {
        expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
      }
    });

    it("shows what was ended, by whom, and the income that stays counted", async () => {
      const ended = { ...proposed(me), approvedBy: tia, endedAt: "2026-12-10T03:15:02Z" };
      open(waiting({
        status: "Cancelled", cancelledAt: ended.endedAt, cancelledBy: tia, cancelNote: ended.reason, payment: { ...unpaid, expectedAmount: 0 },
        entitlements: { total: 3, posted: 0, pending: 0, notApplied: 3 }, end: ended,
        fundPayments: [{ ...fundPayment, status: "NotApplied", expectedAmount: 0, income: { date: "2026-11-26", amount: 4050, imputationCredit: 1050, foreignTaxCredit: 12.5 } }],
      }));

      expect(await screen.findByText(/^Tia Admin ended this dividend, .*\. Pat Admin proposed it: Entered ten times too high$/)).toBeInTheDocument();
      expect(screen.getByText("No payment is expected any more.")).toBeInTheDocument();
      expect(screen.queryByText("Not received yet")).not.toBeInTheDocument();
      expect(screen.queryByText("Cancel note")).not.toBeInTheDocument();
      expect(screen.getByRole("link", { name: "Example Balanced Fund" })).toHaveAttribute("href", "/managed-funds/f-1");
      expect(screen.getByText("Not paid")).toBeInTheDocument();
      expect(screen.getByText(
        "Counted in the income of 2026-11-26: 4,050.00 NZD, imputation credit 1,050.00 NZD, foreign tax credit 12.50 NZD")).toBeInTheDocument();
      expect(screen.getByText("This stays in the income of the fund and in its tax. Take it to the fund's tax adviser.")).toBeInTheDocument();
      expect(await within(screen.getByRole("table", { name: "Entitlements" })).findByText("Ended, not paid")).toBeInTheDocument();
    });

    it("shows what each fund is owed and received", async () => {
      open(waiting({ fundPayments: [fundPayment, { ...fundPayment, managedFundId: "f-2", managedFundName: "Growth Fund", status: "Posted", receivedAmount: 849.97 }] }));

      const funds = (await screen.findByRole("heading", { name: "Managed funds" })).closest("section") as HTMLElement;
      expect(within(funds).getAllByText("Owed 850.00 USD")).toHaveLength(2);
      expect(within(funds).getByText("Not received yet")).toBeInTheDocument();
      expect(within(funds).getByText("The custodian paid 849.97 USD")).toBeInTheDocument();
      expect(within(funds).queryByText(/Counted in the income/)).not.toBeInTheDocument();
    });
  });

  it("gives the foreign tax rate and the dates of a dividend short fields (adviser-portal-control-widths CW2)", async () => {
    renderFees(feeUser(), [{ path: "/corporate-actions/new", element: <CorporateActionFormPage /> }], "/corporate-actions/new", (request) =>
      path(request) === "/api/instruments"
        ? page([{ id: instrumentId, symbol: "AAPL", name: "Apple Inc.", isActive: true, marketDataConnection: null }])
        : undefined);

    fireEvent.change(await screen.findByLabelText("Instrument"), { target: { value: "AAPL" } });
    fireEvent.click(await screen.findByRole("button", { name: "AAPL · Apple Inc." }));
    await chooseOption("Kind", "Dividend");
    await chooseOption("Company", "Foreign");
    const form = screen.getByRole("button", { name: "Save" }).closest("form") as HTMLElement;
    expect(notStandard(form)).toEqual({
      Instrument: "long",
      "Foreign tax rate": "short",
      "Ex-date": "short",
      "Record date": "short",
      "Payment date": "short",
      Memo: "full",
    });
  });
  it("D96 enters a dividend with its terms and no ratio", async () => {
    const { requests } = renderFees(feeUser(), [{ path: "/corporate-actions/new", element: <CorporateActionFormPage /> },
      { path: "/corporate-actions/:id", element: <p>saved</p> }], "/corporate-actions/new", (request) => {
      if (path(request) === "/api/instruments") {
        return page([{ id: instrumentId, symbol: "AAPL", name: "Apple Inc.", isActive: true, marketDataConnection: null }]);
      }
      if (path(request) === "/api/corporate-actions" && request.method === "POST") {
        return json({ id: actionId }, 201);
      }
      return undefined;
    });

    fireEvent.change(await screen.findByLabelText("Instrument"), { target: { value: "AAPL" } });
    fireEvent.click(await screen.findByRole("button", { name: "AAPL · Apple Inc." }));
    await chooseOption("Kind", "Dividend");
    expect(screen.queryByLabelText("New shares")).not.toBeInTheDocument();
    expect(screen.getByText(/They are paid when you match the custodian's payment./)).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Amount per share"), { target: { value: "0.26" } });
    await chooseOption("Company", "Foreign");
    fireEvent.change(screen.getByLabelText("Foreign tax rate"), { target: { value: "15" } });
    fireEvent.change(screen.getByLabelText("Ex-date"), { target: { value: "2099-12-08" } });
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await screen.findByText("saved");
    const sent = await requestsTo(requests, "POST", "/corporate-actions")[0].json();
    expect(sent).toMatchObject({
      instrumentId, kind: "Dividend", amountPerShare: 0.26, taxSource: "Foreign", foreignTaxRatePercent: 15, imputationCreditPerShare: 0,
      exDate: "2099-12-08",
    });
    expect(sent.ratioNew).toBeUndefined();
  });

  describe("D98 a receipt of a dividend", () => {
    const line = {
      id: lineId, clientMoneyAccountId: "f1", direction: "Credit", kind: "Transfer", amount: 103.02, currency: "USD",
      valueDate: "2026-11-30", receivedAt: "2026-11-30T04:00:00Z", payerName: "Simulator Custody", payerAccount: null,
      reference: "w-CA3", status: "Unmatched", unmatchedReason: "DividendMismatch", match: null, lastAction: null, rowVersion: "AAAA",
    };

    it("labels a mismatch, and matches the receipt to a dividend that waits for its payment with a note", async () => {
      expect(reasonLabel("DividendMismatch")).toBe("Names a dividend but does not fit it");
      const waiting = dividend({ payment: { expectedAmount: 103, receivedAmount: null, difference: null, currency: "USD", statementLineId: null, paidAt: null } });
      const { requests } = renderFees(feeUser(), [{ path: "/statement-lines/:id/match", element: <MatchStatementLinePage /> },
        { path: "/statement-lines/:id", element: <p>matched</p> }], `/statement-lines/${lineId}/match`, (request) => {
        if (path(request) === `/api/statement-lines/${lineId}` && request.method === "GET") {
          return json(line);
        }
        if (path(request) === "/api/corporate-actions") {
          return page([
            waiting, dividend({ id: "nzd", dividend: { ...dividend().dividend!, currency: "NZD" } }),
            // dividends R68: the Customers' part was ended; only the posting of a fund that was paid is still to come.
            { ...waiting, id: "ended", entitlements: { total: 3, posted: 0, pending: 1, notApplied: 2 }, fundPayments: [
              { managedFundId: "f-1", managedFundName: "Example Balanced Fund", status: "Pending", expectedAmount: 850, receivedAmount: 850, income: null }] },
          ]);
        }
        if (path(request) === `/api/statement-lines/${lineId}/match`) {
          return new Response(null, { status: 204 });
        }
        return undefined;
      });

      fireEvent.click(await screen.findByRole("button", { name: "To a dividend" }));
      fireEvent.click(await screen.findByRole("button", { name: /ACME.SIM · owed 103.00 USD/ }));
      expect(screen.getByText("The custodian paid 103.02 USD and the customers are owed 103.00 USD. Matching pays the customers in full."))
        .toBeInTheDocument();
      expect(screen.getAllByRole("button", { name: /ACME.SIM · owed/ })).toHaveLength(1);
      fireEvent.change(screen.getByLabelText("Note"), { target: { value: "Advice of 30 Nov" } });
      fireEvent.click(screen.getByRole("button", { name: "Confirm match" }));

      await screen.findByText("matched");
      const sent = await requestsTo(requests, "POST", `/statement-lines/${lineId}/match`)[0].json();
      expect(sent).toEqual({ corporateActionId: actionId, rowVersion: "AAAA", note: "Advice of 30 Nov" });
      expect(requestsTo(requests, "GET", "/corporate-actions").some((request) =>
        request.url.includes("kind=Dividend") && request.url.includes("status=Effective"))).toBe(true);
    });

    it("links a receipt matched to a dividend to it, and offers no action", async () => {
      renderFees(feeUser(), [{ path: "/statement-lines/:id", element: <StatementLineDetailPage /> }], `/statement-lines/${lineId}`,
        (request) => (path(request) === `/api/statement-lines/${lineId}`
          ? json({ ...line, status: "Matched", unmatchedReason: null, corporateActionId: actionId,
            match: { accountId: null, customerId: null, transactionId: null, method: "Dividend", at: "2026-11-30T04:10:02Z" } })
          : undefined));

      expect(await screen.findByRole("link", { name: "Dividend" })).toHaveAttribute("href", `/corporate-actions/${actionId}`);
      expect(screen.queryByRole("button", { name: "Unmatch" })).not.toBeInTheDocument();
    });
  });

  describe("D99 the account page", () => {
    const custodial = {
      id: accountId, tenantId: "t", customerId, name: "Demo custodial brokerage", type: "Brokerage", custodyMode: "Custodial",
      currency: "USD", depositReference: "K7M3Q9PXB", cashBalance: 100, status: "Open", isActive: true, rowVersion: "AAAA",
      reinvestDividends: false, pendingDividends: 1,
    };

    it("switches dividend reinvestment and counts the dividends to be paid", async () => {
      const { requests } = renderFees(feeUser(), [accountPageRoute], `/accounts/${accountId}/settings`,
        (request) => {
          if (path(request) === `/api/accounts/${accountId}` && request.method === "GET") {
            return json(custodial);
          }
          if (path(request) === `/api/accounts/${accountId}/holdings`) {
            return json({ items: [] });
          }
          if (path(request) === `/api/accounts/${accountId}/dividend-reinvestment`) {
            return new Response(null, { status: 204 });
          }
          return undefined;
        });

      expect(await screen.findByText("1 dividend(s) to be paid")).toBeInTheDocument();
      expect(screen.getByText("Applies to dividends that offer a reinvestment plan. Tax is still paid in cash.")).toBeInTheDocument();
      fireEvent.click(screen.getByRole("checkbox", { name: "Reinvest dividends" }));

      await waitFor(() => expect(requestsTo(requests, "PUT", `/accounts/${accountId}/dividend-reinvestment`)).toHaveLength(1));
      expect(await requestsTo(requests, "PUT", `/accounts/${accountId}/dividend-reinvestment`)[0].json()).toEqual({ reinvest: true, rowVersion: "AAAA" });
    });
  });

  it("D100 shows a dividend posting with its taxes, credit and reinvestment, and no Reverse", async () => {
    const posting = {
      id: postingId, tenantId: "t", type: "Dividend", source: { kind: "CorporateAction", id: actionId },
      dividend: {
        corporateActionId: actionId, instrument: { id: instrumentId, symbol: "ACME.SIM", name: "Acme" }, quantity: 100, amountPerShare: 1,
        currency: "USD", taxSource: "Foreign", imputationCredit: 2.5, reinvestedQuantity: 2.68, reinvestmentPrice: 25,
        exDate: "2026-11-26", recordDate: null, paymentDate: "2026-11-30",
      },
      cash: [
        { accountId, customerId, role: "Principal", amount: 100, currency: "USD", fee: null, tax: null },
        { accountId, customerId, role: "Tax", amount: -15, currency: "USD", fee: null,
          tax: { kind: "ForeignWithholding", ratePercent: 15, basisAmount: 100, amount: 15, currency: "USD" } },
        { accountId, customerId, role: "Tax", amount: -18, currency: "USD", fee: null,
          tax: { kind: "Rwt", ratePercent: 33, basisAmount: 100, amount: 18, currency: "USD" } },
        { accountId, customerId, role: "Reinvestment", amount: -67, currency: "USD", fee: null, tax: null },
      ],
      security: [{ accountId, customerId, instrumentId, quantity: 2.68, cost: 67, costCurrency: "USD" }],
      bookedAt: "2026-11-24T04:10:31Z", memo: "Dividend ACME.SIM 1.00 per share", reference: null,
      originalTransactionId: null, reversedByTransactionId: null, rowVersion: "AAAA",
    };
    renderFees(feeUser(), [{ path: "/transactions/:id", element: <TransactionDetailPage /> }], `/transactions/${postingId}`,
      (request) => (path(request) === `/api/transactions/${postingId}` ? json(posting) : undefined));

    expect(await screen.findByText("Dividend ACME.SIM")).toBeInTheDocument();
    expect(screen.getByText("100 shares × 1.00")).toBeInTheDocument();
    expect(screen.getByText("Foreign tax 15 %: 15.00 USD")).toBeInTheDocument();
    expect(screen.getByText("RWT 33 %: 18.00 USD")).toBeInTheDocument();
    expect(screen.getByText("Imputation credit 2.50 USD")).toBeInTheDocument();
    expect(screen.getByText("Reinvested: 2.68 shares at 25.00")).toBeInTheDocument();
    expect(screen.getByText("Net cash 0.00 USD")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Corporate action" })).toHaveAttribute("href", `/corporate-actions/${actionId}`);
    expect(screen.getByText("Source: Corporate action")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reverse" })).not.toBeInTheDocument();
  });

  it("D101 labels the two dividend items of a bank reconciliation", () => {
    expect(reconciliationKindLabel("DividendsNotPosted")).toBe("Dividends received, not paid to customers yet");
    expect(reconciliationKindLabel("DividendDifference")).toBe(
      "Dividends: difference between the custodian's payment and the customers' credits");
  });

  it("D101 names dividends in the label of the tax withheld, which also counts the tax of a dividend", () => {
    expect(reconciliationKindLabel("TaxWithheld")).toBe("Tax withheld from customers' interest and dividends");
  });
});
