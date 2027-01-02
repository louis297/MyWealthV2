import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { MatchStatementLinePage } from "@/features/statementLines/MatchStatementLinePage";
import { StatementLineDetailPage } from "@/features/statementLines/StatementLineDetailPage";
import { StatementLinesListPage } from "@/features/statementLines/StatementLinesListPage";
import { ShellLayout } from "@/layouts/ShellLayout";
import { chooseOption } from "@/test/chooseOption";
import { adviser, feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { F, fund, fundId, fundName, ofFund } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { fieldRows, filterBar, formActions, notStandard } from "@/test/fieldWidths";

const lineId = "3f2c0000-0000-0000-0000-0000000000e1";
const accountId = "aaaaaaaa-0000-0000-0000-000000000001";
const customerId = "cccccccc-0000-0000-0000-000000000001";
const transactionId = "dddddddd-0000-0000-0000-000000000001";

const unmatched = {
  id: lineId,
  clientMoneyAccountId: "bbbbbbbb-0000-0000-0000-000000000001",
  currency: "USD",
  direction: "Credit",
  amount: 500,
  valueDate: "2026-11-19",
  payerName: "J SMITH",
  payerAccount: "****4200",
  reference: "Rent",
  receivedAt: "2026-11-20T02:01:07Z",
  status: "Unmatched",
  unmatchedReason: "NoReference",
  match: null,
  lastAction: null,
  rowVersion: "AAAA",
};

const matched = {
  ...unmatched,
  status: "Matched",
  unmatchedReason: null,
  reference: "K7M3Q9PXB",
  match: { accountId, customerId, transactionId, method: "Reference", at: "2026-11-20T02:01:08Z" },
};

const account = {
  id: accountId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  customerId,
  name: "Managed portfolio",
  type: "Brokerage",
  custodyMode: "Custodial",
  currency: "USD",
  depositReference: "K7M3Q9PXB",
  cashBalance: 0,
  status: "Open",
  isActive: true,
  rowVersion: "AAAA",
};

const customer = {
  id: customerId,
  tenantId: "22222222-2222-2222-2222-222222222222",
  adviserId: "eeeeeeee-0000-0000-0000-000000000001",
  name: "Ned North",
  email: "ned@north.example",
  status: "Active",
  rowVersion: "AAAA",
  created: "2026-11-01T00:00:00Z",
};

const page = (items: unknown[]) => json({ items, page: 1, pageSize: 20, totalCount: items.length });

function path(request: Request) {
  return new URL(request.url).pathname.replace(/^\/api/, "");
}

function serveLine(line: object, extra: Handler = () => undefined): Handler {
  return async (request) => {
    const answer = await extra(request);
    if (answer) {
      return answer;
    }
    const p = path(request);
    if (request.method === "GET" && p === `/statement-lines/${lineId}`) {
      return json(line);
    }
    if (request.method === "GET" && p === `/accounts/${accountId}`) {
      return json(account);
    }
    if (request.method === "GET" && p === `/users/customers/${customerId}`) {
      return json(customer);
    }
    return undefined;
  };
}

async function body(request: Request) {
  return JSON.parse(await request.clone().text());
}

describe("Bank receipts navigation (deposit-matching D34)", () => {
  beforeEach(() => stubBrowser("/dashboard"));

  it("shows Bank receipts to a TenantAdmin and not to an Adviser", async () => {
    const routes = [{ path: "/dashboard", element: <ShellLayout /> }];
    renderFees(feeUser(), routes, "/dashboard");
    expect(await screen.findByRole("link", { name: /Bank receipts/ })).toHaveAttribute("href", "/statement-lines");
  });

  it("hides Bank receipts from an Adviser", async () => {
    const routes = [{ path: "/dashboard", element: <ShellLayout /> }];
    renderFees(adviser(), routes, "/dashboard");
    expect(await screen.findByRole("link", { name: /Accounts/ })).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /Bank receipts/ })).not.toBeInTheDocument();
  });
});

describe("StatementLinesListPage (deposit-matching D34)", () => {
  const routes = [{ path: "/statement-lines", element: <StatementLinesListPage /> }];

  beforeEach(() => stubBrowser("/statement-lines"));

  it("has Status, Direction and Kind standard in the filter bar (adviser-portal-control-widths CW3)", async () => {
    renderFees(feeUser(), routes, "/statement-lines", (request) =>
      path(request) === "/statement-lines" ? page([unmatched]) : undefined);

    await screen.findByLabelText("Kind");
    expect(filterBar(document.body)).toEqual({ wrapped: [], notStandard: {} });
  });
  it("lists unmatched receipts by default with the columns and the reason label", async () => {
    const { requests } = renderFees(feeUser(), routes, "/statement-lines", (request) =>
      path(request) === "/statement-lines" ? page([unmatched]) : undefined,
    );

    const row = await screen.findByRole("row", { name: /J SMITH/ });
    for (const header of ["Value date", "Received", "Amount", "Currency", "Payer", "Reference", "Status", "Reason"]) {
      expect(screen.getByRole("columnheader", { name: header })).toBeInTheDocument();
    }
    expect(row).toHaveTextContent("2026-11-19");
    expect(row).toHaveTextContent("500.00");
    expect(row).toHaveTextContent("USD");
    expect(row).toHaveTextContent("Rent");
    expect(row).toHaveTextContent("Unmatched");
    expect(row).toHaveTextContent("No valid reference");
    expect(within(row).getByRole("link")).toHaveAttribute("href", `/statement-lines/${lineId}`);
    const listed = requestsTo(requests, "GET", "/statement-lines");
    expect(new URL(listed[0].url).searchParams.get("status")).toBe("Unmatched");
  });

  it.each([
    ["NoReference", "No valid reference"],
    ["UnknownReference", "Reference not found"],
    ["SeveralReferences", "More than one reference"],
    ["CurrencyMismatch", "Account in another currency"],
    ["AccountClosed", "Account closed"],
    ["CustomerDisabled", "Customer disabled"],
    // adviser-portal-due-diligence DD26.
    ["CustomerRestricted", "Customer restricted"],
    ["AmountPrecision", "Amount has too many decimals"],
    ["AccountClosing", "Account being closed"],
    // adviser-portal-managed-funds FU39.
    ["NoFundAccount", "The fund has no account in this currency"],
    ["FundHasUnit", "The fund has units: money comes in by an application"],
  ])("labels the reason %s", async (reason, label) => {
    renderFees(feeUser(), routes, "/statement-lines", (request) =>
      path(request) === "/statement-lines" ? page([{ ...unmatched, unmatchedReason: reason }]) : undefined,
    );

    expect(await screen.findByRole("row", { name: /J SMITH/ })).toHaveTextContent(label);
  });

  it("shows the status of each receipt as a status badge with its tone (adviser-portal-page-pass PP2)", async () => {
    const statuses = ["Unmatched", "Matched", "Ignored", "ReturnRequested", "ReturnSent", "Returned"];
    renderFees(feeUser(), routes, "/statement-lines", (request) =>
      path(request) === "/statement-lines"
        ? page(statuses.map((status, index) => ({ ...unmatched, id: `3f2c0000-0000-0000-0000-00000000010${index}`, payerName: `PAYER ${index}`, status })))
        : undefined,
    );

    const tone = async (index: number, word: string) =>
      within(await screen.findByRole("row", { name: new RegExp(`PAYER ${index}`) })).getByText(word).getAttribute("data-tone");
    expect(await tone(0, "Unmatched")).toBe("attention");
    expect(await tone(1, "Matched")).toBe("done");
    expect(await tone(2, "Ignored")).toBe("neutral");
    expect(await tone(3, "To be returned")).toBe("progress");
    expect(await tone(4, "Return sent")).toBe("progress");
    expect(await tone(5, "Returned")).toBe("neutral");
  });

  it("has a numeric cell in the amount (adviser-portal-page-pass PP4)", async () => {
    renderFees(feeUser(), routes, "/statement-lines", (request) =>
      path(request) === "/statement-lines" ? page([unmatched]) : undefined,
    );

    const row = await screen.findByRole("row", { name: /J SMITH/ });
    expect(numericColumns(row.closest("table") as HTMLElement)).toEqual(numericOnly(["Amount"]));
  });

  it("shows To be returned for a ReturnRequested line", async () => {
    renderFees(feeUser(), routes, "/statement-lines", (request) =>
      path(request) === "/statement-lines" ? page([{ ...unmatched, status: "ReturnRequested" }]) : undefined,
    );

    expect(await screen.findByRole("row", { name: /J SMITH/ })).toHaveTextContent("To be returned");
  });

  it.each([
    ["Matched", "Matched"],
    ["Ignored", "Ignored"],
    ["To be returned", "ReturnRequested"],
    ["Return sent", "ReturnSent"],
    ["Returned", "Returned"],
    ["All", "Unmatched,Matched,Ignored,ReturnRequested,ReturnSent,Returned"],
  ])("filters by %s", async (option, status) => {
    const { requests } = renderFees(feeUser(), routes, "/statement-lines", (request) =>
      path(request) === "/statement-lines" ? page([]) : undefined,
    );

    await chooseOption("Status", option);

    await waitFor(() => {
      const statuses = requestsTo(requests, "GET", "/statement-lines").map((request) =>
        new URL(request.url).searchParams.get("status"),
      );
      expect(statuses).toContain(status);
    });
  });

  it("shows the firm administrator sentence on a 403", async () => {
    renderFees(adviser(), routes, "/statement-lines", (request) =>
      path(request) === "/statement-lines" ? new Response("", { status: 403 }) : undefined,
    );

    expect(await screen.findByText("Only a firm administrator can see bank receipts.")).toBeInTheDocument();
  });
});

describe("StatementLineDetailPage (deposit-matching D35, D37)", () => {
  const routes = [
    { path: "/statement-lines/:id", element: <StatementLineDetailPage /> },
    { path: "/statement-lines/:id/match", element: <p>match form</p> },
  ];
  const detailPath = `/statement-lines/${lineId}`;

  beforeEach(() => {
    stubBrowser(detailPath);
    vi.restoreAllMocks();
  });


  it("writes Account and Customer, not their ids, when they are not read (names-not-ids B7)", async () => {
    renderFees(feeUser(), routes, detailPath, serveLine(matched, (request) =>
      [`/accounts/${accountId}`, `/users/customers/${customerId}`].includes(path(request))
        ? new Response("", { status: 404 })
        : undefined));

    expect(await screen.findByRole("link", { name: "Account" })).toHaveAttribute("href", `/accounts/${accountId}`);
    expect(await screen.findByText("Customer", { selector: "dd" })).toBeInTheDocument();
    expect(screen.queryByText(accountId)).not.toBeInTheDocument();
    expect(screen.queryByText(customerId)).not.toBeInTheDocument();
  });

  it("shows a matched line with the account, the customer and the deposit, and offers only Undo match", async () => {
    renderFees(feeUser(), routes, detailPath, serveLine(matched));

    expect(await screen.findByText("Matched by reference")).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: "Managed portfolio" })).toHaveAttribute("href", `/accounts/${accountId}`);
    expect(await screen.findByText("Ned North")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Deposit" })).toHaveAttribute("href", `/transactions/${transactionId}`);
    expect(screen.getByText("K7M3Q9PXB")).toBeInTheDocument();
    expect(screen.getByText("****4200")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Undo match" })).toBeInTheDocument();
    for (const name of ["Match", "Ignore", "Return to payer", "Reopen"]) {
      expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
      expect(screen.queryByRole("link", { name })).not.toBeInTheDocument();
    }
  });

  it("says Trade settlement for a line matched to one, links it and offers no action (trade-settlement D78)", async () => {
    const settlementId = "55555555-0000-0000-0000-000000000001";
    renderFees(feeUser(), routes, detailPath, serveLine({
      ...matched,
      match: { accountId: null, customerId: null, transactionId: null, method: "Settlement", at: "2026-11-25T02:01:08Z" },
      tradeSettlementId: settlementId,
    }));

    expect(await screen.findByText("Trade settlement", { selector: "p" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Trade settlement" })).toHaveAttribute("href", `/trade-settlements/${settlementId}`);
    expect(screen.queryByRole("button", { name: "Undo match" })).not.toBeInTheDocument();
  });

  it("says Migration batch for a line that funds one, links it and offers Undo match (D83)", async () => {
    const migrationBatchId = "7b1ae0a4-0000-0000-0000-000000000001";
    renderFees(feeUser(), routes, detailPath, serveLine({
      ...matched,
      match: { accountId: null, customerId: null, transactionId: null, method: "Migration", at: "2026-11-25T02:01:08Z" },
      migrationBatchId,
    }));

    expect(await screen.findByText("Migration batch", { selector: "p" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Migration batch" })).toHaveAttribute("href", `/migration-batches/${migrationBatchId}`);
    expect(screen.getByRole("button", { name: "Undo match" })).toBeInTheDocument();
  });

  it("explains a receipt that does not match its trade settlement (trade-settlement D78)", async () => {
    renderFees(feeUser(), routes, detailPath, serveLine({ ...unmatched, unmatchedReason: "SettlementMismatch" }));

    expect(await screen.findByText("Does not match the trade settlement")).toBeInTheDocument();
    expect(screen.getByText("Return it to the broker, or ignore it with a note.")).toBeInTheDocument();
  });

  it.each([
    ["the client money account", null],
    ["a fund bank account", "f0f0f0f0-0000-0000-0000-000000000001"],
  ])("links a line on %s to its dealing settlement, and offers no action (adviser-portal-fund-dealing UD28)", async (_account, managedFundId) => {
    renderFees(feeUser(), routes, detailPath, serveLine({
      ...matched,
      managedFundId,
      match: { accountId: null, customerId: null, transactionId: null, method: "DealingSettlement", at: "2026-11-25T02:01:08Z" },
      dealingSettlementId: "s-1",
      dealingSettlementFundId: "f0f0f0f0-0000-0000-0000-000000000001",
    }));

    expect(await screen.findByText("Dealing settlement", { selector: "p" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Dealing settlement" })).toHaveAttribute(
      "href", "/managed-funds/f0f0f0f0-0000-0000-0000-000000000001/dealing/settlements/s-1",
    );
    expect(screen.queryByRole("button", { name: "Undo match" })).not.toBeInTheDocument();
  });

  it("says that a line with the reference of a dealing settlement has another amount (UD28)", async () => {
    renderFees(feeUser(), routes, detailPath, serveLine({ ...unmatched, reference: " ds-0a1b2c3d4e5f", unmatchedReason: "SettlementMismatch" }));

    expect(await screen.findByText("The amount is not that of the dealing settlement it names")).toBeInTheDocument();
    expect(screen.getByText("Return it to the payer, or ignore it with a note.")).toBeInTheDocument();
    expect(screen.queryByText(/broker/)).not.toBeInTheDocument();
  });

  it("says Matched by hand for a manual match", async () => {
    renderFees(feeUser(), routes, detailPath, serveLine({ ...matched, match: { ...matched.match, method: "Manual" } }));

    expect(await screen.findByText("Matched by hand")).toBeInTheDocument();
  });

  it("offers Match, Ignore and Return to payer on an unmatched line, with its reason", async () => {
    const { router } = renderFees(feeUser(), routes, detailPath, serveLine(unmatched));

    expect(await screen.findByText("No valid reference")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Ignore" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Return to payer" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Undo match" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("link", { name: "Match" }));
    expect(await screen.findByText("match form")).toBeInTheDocument();
    expect(router.state.location.pathname).toBe(`/statement-lines/${lineId}/match`);
  });

  it.each(["Ignored", "ReturnRequested"])("offers only Reopen on a %s line, and shows the last action", async (status) => {
    renderFees(feeUser(), routes, detailPath, serveLine({
      ...unmatched,
      status,
      lastAction: { action: status, note: "Bank interest", by: { id: "u1", name: "Pat Admin" }, at: "2026-11-20T03:00:00Z" },
    }));

    expect(await screen.findByRole("button", { name: "Reopen" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Ignore" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Match" })).not.toBeInTheDocument();
    expect(screen.getByText("Bank interest")).toBeInTheDocument();
    expect(screen.getByText("Pat Admin")).toBeInTheDocument();
  });

  it("asks for a note to ignore, refuses an empty one, then posts it with the row version", async () => {
    const { requests } = renderFees(feeUser(), routes, detailPath, serveLine(unmatched, (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
    ));

    fireEvent.click(await screen.findByRole("button", { name: "Ignore" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.click(within(dialog).getByRole("button", { name: "Confirm" }));
    expect(await within(dialog).findByText("Enter a note.")).toBeInTheDocument();
    expect(requestsTo(requests, "POST", `/statement-lines/${lineId}/ignore`)).toHaveLength(0);

    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Bank interest" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Confirm" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `/statement-lines/${lineId}/ignore`)).toHaveLength(1));
    expect(await body(requestsTo(requests, "POST", `/statement-lines/${lineId}/ignore`)[0])).toEqual({
      note: "Bank interest",
      rowVersion: "AAAA",
    });
  });

  it("posts Return to payer with its note", async () => {
    const { requests } = renderFees(feeUser(), routes, detailPath, serveLine(unmatched, (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
    ));

    fireEvent.click(await screen.findByRole("button", { name: "Return to payer" }));
    const dialog = await screen.findByRole("dialog");
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Not our customer" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Confirm" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `/statement-lines/${lineId}/request-return`)).toHaveLength(1));
  });

  it("warns that Undo match posts a reversal, and shows the R30 refusal as returned", async () => {
    const refusal = "The account no longer holds this cash, so the deposit cannot be undone. Correct it with an adjustment.";
    renderFees(feeUser(), routes, detailPath, serveLine(matched, (request) =>
      request.method === "POST" ? problem(400, { errors: { "": [refusal] } }) : undefined,
    ));

    fireEvent.click(await screen.findByRole("button", { name: "Undo match" }));
    const dialog = await screen.findByRole("dialog");
    expect(await within(dialog).findByText("This posts a reversal of the deposit on Managed portfolio.")).toBeInTheDocument();
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Wrong customer" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Confirm" }));

    expect(await screen.findByText(refusal)).toBeInTheDocument();
  });

  it("asks only for confirmation to reopen", async () => {
    vi.spyOn(window, "confirm").mockReturnValue(true);
    const { requests } = renderFees(feeUser(), routes, detailPath, serveLine({ ...unmatched, status: "Ignored" }, (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined,
    ));

    fireEvent.click(await screen.findByRole("button", { name: "Reopen" }));

    expect(window.confirm).toHaveBeenCalled();
    await waitFor(() => expect(requestsTo(requests, "POST", `/statement-lines/${lineId}/reopen`)).toHaveLength(1));
    expect(await body(requestsTo(requests, "POST", `/statement-lines/${lineId}/reopen`)[0])).toEqual({ rowVersion: "AAAA" });
  });
});

describe("MatchStatementLinePage (deposit-matching D36)", () => {
  const matchPath = `/statement-lines/${lineId}/match`;
  const routes = [
    { path: "/statement-lines/:id/match", element: <MatchStatementLinePage /> },
    { path: "/statement-lines/:id", element: <p>line detail</p> },
  ];

  beforeEach(() => stubBrowser(matchPath));

  function serveMatch(onPost: () => Response, accounts: object[] = [account]): Handler {
    return serveLine(unmatched, (request) => {
      const p = path(request);
      if (request.method === "POST" && p === `/statement-lines/${lineId}/match`) {
        return onPost();
      }
      if (request.method === "GET" && p === "/accounts") {
        return page(accounts);
      }
      if (request.method === "GET" && p === "/users/customers") {
        return page([customer]);
      }
      return undefined;
    });
  }

  it("finds the account by its deposit reference, reviews and posts the match", async () => {
    const { requests, router } = renderFees(feeUser(), routes, matchPath, serveMatch(() => new Response(null, { status: 204 })));

    fireEvent.change(await screen.findByLabelText("Deposit reference"), { target: { value: "k7m3q9pxb" } });
    fireEvent.click(screen.getByRole("button", { name: "Find" }));
    fireEvent.click(await screen.findByRole("button", { name: /Managed portfolio/ }));
    fireEvent.change(screen.getByLabelText("Note"), { target: { value: "Confirmed by phone" } });

    expect(await screen.findByText("Credit 500.00 USD to Managed portfolio of Ned North.")).toBeInTheDocument();
    const lookup = requestsTo(requests, "GET", "/accounts")[0];
    expect(new URL(lookup.url).searchParams.get("depositReference")).toBe("k7m3q9pxb");
    fireEvent.click(screen.getByRole("button", { name: "Confirm match" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`/statement-lines/${lineId}`));
    expect(await body(requestsTo(requests, "POST", `/statement-lines/${lineId}/match`)[0])).toEqual({
      accountId,
      rowVersion: "AAAA",
      note: "Confirmed by phone",
    });
  });

  it("puts the deposit reference, a long field, in a row with Find, gives the note a full field and Confirm match a form-actions (adviser-portal-control-widths CW2, CW4, CW5, CW8)", async () => {
    renderFees(feeUser(), routes, matchPath, serveMatch(() => new Response(null, { status: 204 })));

    fireEvent.change(await screen.findByLabelText("Deposit reference"), { target: { value: "k7m3q9pxb" } });
    expect(fieldRows(document.body)).toEqual([["Deposit reference", "Find"]]);
    expect(screen.getByRole("button", { name: "Find" })).toHaveAttribute("data-size", "default");
    fireEvent.click(screen.getByRole("button", { name: "Find" }));
    fireEvent.click(await screen.findByRole("button", { name: /Managed portfolio/ }));

    const form = screen.getByRole("button", { name: "Confirm match" }).closest("form") as HTMLElement;
    expect(notStandard(document.body)).toEqual({ "Deposit reference": "long", Note: "full" });
    expect(formActions(form)).toEqual([["Confirm match"]]);
  });

  it("puts the customer, a long field, in a row with Search (adviser-portal-control-widths CW2, CW4, CW8)", async () => {
    renderFees(feeUser(), routes, matchPath, serveMatch(() => new Response(null, { status: 204 })));

    fireEvent.click(await screen.findByRole("button", { name: "By customer" }));
    expect(fieldRows(document.body)).toEqual([["Customer", "Search"]]);
    expect(notStandard(document.body)).toEqual({ Customer: "long" });
    expect(screen.getByRole("button", { name: "Search" })).toHaveAttribute("data-size", "default");
  });
  it("matches the receipt to a Draft migration batch (D83)", async () => {
    const batchId = "7b1ae0a4-0000-0000-0000-000000000001";
    const draft = {
      id: batchId, name: "Acme transfer", previousProvider: "Acme Wealth", asOfDate: "2026-11-20", status: "Draft",
      entryCount: 2, holdingCount: 2, createdBy: null, createdAt: "2026-11-24T01:00:00Z", submittedBy: null, submittedAt: null,
      postedBy: null, postedAt: null,
    };
    const { requests, router } = renderFees(feeUser(), routes, matchPath, serveLine(unmatched, (request) => {
      const p = path(request);
      if (request.method === "POST" && p === `/statement-lines/${lineId}/match`) {
        return new Response(null, { status: 204 });
      }
      return request.method === "GET" && p === "/migration-batches" ? page([draft]) : undefined;
    }));

    fireEvent.click(await screen.findByRole("button", { name: "To a migration batch" }));
    fireEvent.click(await screen.findByRole("button", { name: /Acme transfer/ }));
    fireEvent.click(screen.getByRole("button", { name: "Confirm match" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`/statement-lines/${lineId}`));
    expect(await body(requestsTo(requests, "POST", `/statement-lines/${lineId}/match`)[0])).toEqual({
      migrationBatchId: batchId,
      rowVersion: "AAAA",
      note: null,
    });
    expect(new URL(requestsTo(requests, "GET", "/migration-batches")[0].url).searchParams.get("status")).toBe("Draft");
  });

  it("finds the Customer's Open Custodial accounts in the line's currency", async () => {
    const other = { ...account, id: "aaaaaaaa-0000-0000-0000-000000000002", name: "Kiwi", currency: "NZD" };
    const closed = { ...account, id: "aaaaaaaa-0000-0000-0000-000000000003", name: "Old", status: "Closed" };
    const { requests } = renderFees(
      feeUser(), routes, matchPath, serveMatch(() => new Response(null, { status: 204 }), [account, other, closed]),
    );

    fireEvent.click(await screen.findByRole("button", { name: "By customer" }));
    fireEvent.change(screen.getByLabelText("Customer"), { target: { value: "Ned" } });
    fireEvent.click(screen.getByRole("button", { name: "Search" }));
    fireEvent.click(await screen.findByRole("button", { name: /Ned North/ }));

    expect(await screen.findByRole("button", { name: /Managed portfolio/ })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Kiwi/ })).not.toBeInTheDocument();
    expect(screen.queryByRole("button", { name: /Old/ })).not.toBeInTheDocument();
    const lookup = requestsTo(requests, "GET", "/accounts").map((request) => new URL(request.url).searchParams);
    expect(lookup.some((params) => params.get("customerId") === customerId && params.get("custodyMode") === "Custodial")).toBe(true);
  });

  it("shows a 400 at its field", async () => {
    renderFees(feeUser(), routes, matchPath, serveMatch(() =>
      problem(400, { errors: { AccountId: ["A receipt can be matched only to a Custodial account."] } }),
    ));

    fireEvent.change(await screen.findByLabelText("Deposit reference"), { target: { value: "K7M3Q9PXB" } });
    fireEvent.click(screen.getByRole("button", { name: "Find" }));
    fireEvent.click(await screen.findByRole("button", { name: /Managed portfolio/ }));
    fireEvent.click(await screen.findByRole("button", { name: "Confirm match" }));

    expect(await screen.findByText("A receipt can be matched only to a Custodial account.")).toBeInTheDocument();
  });

  it("reloads the line and says it changed on a 409", async () => {
    const { requests } = renderFees(feeUser(), routes, matchPath, serveMatch(() => problem(409, { code: "stale_row_version" })));

    fireEvent.change(await screen.findByLabelText("Deposit reference"), { target: { value: "K7M3Q9PXB" } });
    fireEvent.click(screen.getByRole("button", { name: "Find" }));
    fireEvent.click(await screen.findByRole("button", { name: /Managed portfolio/ }));
    fireEvent.click(await screen.findByRole("button", { name: "Confirm match" }));

    expect(await screen.findByText("This receipt changed. Check it and try again.")).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", `/statement-lines/${lineId}`).length).toBeGreaterThan(1));
  });

  it("says when no account has the reference", async () => {
    renderFees(feeUser(), routes, matchPath, serveMatch(() => new Response(null, { status: 204 }), []));

    fireEvent.change(await screen.findByLabelText("Deposit reference"), { target: { value: "H2N4R6T80" } });
    fireEvent.click(screen.getByRole("button", { name: "Find" }));

    expect(await screen.findByText("No account has this deposit reference.")).toBeInTheDocument();
  });
});

describe("Bank receipts payments out (withdrawals D49)", () => {
  const withdrawalId = "77777777-0000-0000-0000-000000000001";
  const payoutLine = {
    ...matched,
    direction: "Debit",
    reference: "K7M3Q9PXB",
    match: { accountId, customerId, transactionId, method: "Payment", at: "2026-11-20T04:07:02Z" },
    relatedLineId: null,
    withdrawalId,
    returnReason: null,
  };

  it("filters receipts by default and offers payments out and all", async () => {
    stubBrowser("/statement-lines");
    const { requests } = renderFees(feeUser(), [{ path: "/statement-lines", element: <StatementLinesListPage /> }],
      "/statement-lines", (request) => (path(request) === "/statement-lines" ? page([unmatched]) : undefined));

    await screen.findByRole("row", { name: /J SMITH/ });
    expect(new URL(requestsTo(requests, "GET", "/statement-lines")[0].url).searchParams.get("direction")).toBe("Credit");
    await chooseOption("Direction", "Payments out");
    await waitFor(() => expect(requestsTo(requests, "GET", "/statement-lines").some((request) =>
      new URL(request.url).searchParams.get("direction") === "Debit")).toBe(true));
    await chooseOption("Direction", "All");
    await waitFor(() => expect(requestsTo(requests, "GET", "/statement-lines").some((request) =>
      !new URL(request.url).searchParams.has("direction"))).toBe(true));
  });

  it("labels a payment mismatch", async () => {
    stubBrowser("/statement-lines");
    renderFees(feeUser(), [{ path: "/statement-lines", element: <StatementLinesListPage /> }], "/statement-lines", (request) =>
      path(request) === "/statement-lines" ? page([{ ...unmatched, direction: "Debit", unmatchedReason: "PaymentMismatch" }]) : undefined);

    expect(await screen.findByText("Amount differs from the payment")).toBeInTheDocument();
  });

  it("shows a payout line with the method label, a withdrawal link and no action", async () => {
    stubBrowser(`/statement-lines/${lineId}`);
    renderFees(feeUser(), [{ path: "/statement-lines/:id", element: <StatementLineDetailPage /> }], `/statement-lines/${lineId}`,
      serveLine(payoutLine));

    expect(await screen.findByText("Paid by the platform")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Withdrawal" })).toHaveAttribute("href", `/withdrawals/${withdrawalId}`);
    for (const name of ["Match", "Ignore", "Return to payer", "Reopen", "Undo match"]) {
      expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
    }
  });

  it("shows a returned payout with its method label and a link to the line it returns", async () => {
    stubBrowser(`/statement-lines/${lineId}`);
    const returnedId = "3f2c0000-0000-0000-0000-0000000000e2";
    renderFees(feeUser(), [{ path: "/statement-lines/:id", element: <StatementLineDetailPage /> }], `/statement-lines/${lineId}`,
      serveLine({
        ...payoutLine,
        direction: "Credit",
        match: { ...payoutLine.match, method: "PaymentReturn" },
        relatedLineId: returnedId,
        returnReason: "Account closed",
      }));

    expect(await screen.findByText("Payment returned")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Returned line" })).toHaveAttribute("href", `/statement-lines/${returnedId}`);
    expect(screen.getByText("Account closed")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Undo match" })).not.toBeInTheDocument();
  });
});

describe("Receipt returns, recalls and debit lines (bank-returns D50)", () => {
  const detailPath = `/statement-lines/${lineId}`;
  const detailRoutes = [{ path: "/statement-lines/:id", element: <StatementLineDetailPage /> }];
  const receiptId = "3f2c0000-0000-0000-0000-0000000000e3";
  const debit = { ...unmatched, direction: "Debit", unmatchedReason: "UnknownPayment", returnPayment: null };

  it.each([
    ["ReturnSent", "Return sent"],
    ["Returned", "Returned"],
  ])("labels the status %s", async (status, label) => {
    stubBrowser("/statement-lines");
    renderFees(feeUser(), [{ path: "/statement-lines", element: <StatementLinesListPage /> }], "/statement-lines", (request) =>
      path(request) === "/statement-lines" ? page([{ ...unmatched, status, unmatchedReason: null }]) : undefined);

    expect(await screen.findByRole("row", { name: /J SMITH/ })).toHaveTextContent(label);
  });

  it.each([
    ["UnknownPayment", "Payment out not recognised"],
    ["UnknownReturn", "Return not recognised"],
    ["RecallNotCovered", "Recalled, but the cash is gone"],
    ["ReturnRejected", "Bank refused the return"],
  ])("labels the reason %s", async (reason, label) => {
    stubBrowser("/statement-lines");
    renderFees(feeUser(), [{ path: "/statement-lines", element: <StatementLinesListPage /> }], "/statement-lines", (request) =>
      path(request) === "/statement-lines" ? page([{ ...unmatched, unmatchedReason: reason }]) : undefined);

    expect(await screen.findByRole("row", { name: /J SMITH/ })).toHaveTextContent(label);
  });

  it("offers only Ignore on an unmatched debit line, and ignores it with a note", async () => {
    stubBrowser(detailPath);
    const { requests } = renderFees(feeUser(), detailRoutes, detailPath, serveLine(debit, (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined));

    const ignore = await screen.findByRole("button", { name: "Ignore" });
    for (const name of ["Return to payer", "Reopen", "Undo match"]) {
      expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
    }
    expect(screen.queryByRole("link", { name: "Match" })).not.toBeInTheDocument();
    fireEvent.click(ignore);
    const dialog = await screen.findByRole("dialog");
    fireEvent.change(within(dialog).getByLabelText("Note"), { target: { value: "Monthly bank fee" } });
    fireEvent.click(within(dialog).getByRole("button", { name: "Confirm" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `/statement-lines/${lineId}/ignore`)).toHaveLength(1));
    expect(await body(requestsTo(requests, "POST", `/statement-lines/${lineId}/ignore`)[0])).toEqual({
      note: "Monthly bank fee",
      rowVersion: "AAAA",
    });
    expect(screen.getByText("Payment out not recognised")).toBeInTheDocument();
  });

  it("offers Reopen on an ignored debit line", async () => {
    stubBrowser(detailPath);
    vi.spyOn(window, "confirm").mockReturnValue(true);
    const { requests } = renderFees(feeUser(), detailRoutes, detailPath, serveLine({ ...debit, status: "Ignored" }, (request) =>
      request.method === "POST" ? new Response(null, { status: 204 }) : undefined));

    fireEvent.click(await screen.findByRole("button", { name: "Reopen" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `/statement-lines/${lineId}/reopen`)).toHaveLength(1));
  });

  it("shows a return waiting to be sent under the status, and offers Reopen while it has no attempt", async () => {
    stubBrowser(detailPath);
    renderFees(feeUser(), detailRoutes, detailPath, serveLine({
      ...unmatched,
      status: "ReturnRequested",
      returnPayment: { status: "Pending", attempts: 0, lastFailure: null },
    }));

    expect(await screen.findByText("Waiting to send")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Reopen" })).toBeInTheDocument();
  });

  it("shows a failed send with its label, and offers no Reopen once the bank was asked", async () => {
    stubBrowser(detailPath);
    renderFees(feeUser(), detailRoutes, detailPath, serveLine({
      ...unmatched,
      status: "ReturnRequested",
      returnPayment: { status: "Pending", attempts: 2, lastFailure: "Unavailable" },
    }));

    expect(await screen.findByText("Sending failed: Bank unavailable")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Reopen" })).not.toBeInTheDocument();
  });

  it.each([
    ["ReturnSent", "Return sent"],
    ["Returned", "Returned"],
  ])("offers no action on a %s line", async (status, label) => {
    stubBrowser(detailPath);
    renderFees(feeUser(), detailRoutes, detailPath, serveLine({
      ...unmatched,
      status,
      unmatchedReason: null,
      returnPayment: { status: "Accepted", attempts: 1, lastFailure: null },
    }));

    expect(await screen.findByText(label)).toBeInTheDocument();
    for (const name of ["Ignore", "Return to payer", "Reopen", "Undo match"]) {
      expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
    }
  });

  it("shows a recall with the Reversal and offers no action", async () => {
    stubBrowser(detailPath);
    renderFees(feeUser(), detailRoutes, detailPath, serveLine({
      ...matched,
      direction: "Debit",
      match: { accountId, customerId, transactionId, method: "Recall", at: "2026-11-21T02:01:08Z" },
      relatedLineId: receiptId,
      returnReason: "Payer's bank recalled the payment",
      returnPayment: null,
    }));

    expect(await screen.findByText("Recalled by the payer's bank")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Reversal" })).toHaveAttribute("href", `/transactions/${transactionId}`);
    expect(screen.getByRole("link", { name: "Returned line" })).toHaveAttribute("href", `/statement-lines/${receiptId}`);
    for (const name of ["Ignore", "Reopen", "Undo match"]) {
      expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
    }
  });

  it("shows a match with no transaction without account or transaction links", async () => {
    stubBrowser(detailPath);
    renderFees(feeUser(), detailRoutes, detailPath, serveLine({
      ...matched,
      direction: "Debit",
      match: { accountId: null, customerId: null, transactionId: null, method: "Payment", at: "2026-11-21T02:01:08Z" },
      relatedLineId: receiptId,
      returnPayment: null,
    }));

    expect(await screen.findByText("Paid by the platform")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Returned line" })).toHaveAttribute("href", `/statement-lines/${receiptId}`);
    expect(screen.queryByText("Account")).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Payout" })).not.toBeInTheDocument();
  });

  it("tells the administrator to adjust the account on a recall the cash no longer covers", async () => {
    stubBrowser(detailPath);
    const receipt = { ...matched, id: receiptId };
    renderFees(feeUser(), detailRoutes, detailPath, serveLine(
      { ...debit, unmatchedReason: "RecallNotCovered", relatedLineId: receiptId },
      (request) => (request.method === "GET" && path(request) === `/statement-lines/${receiptId}` ? json(receipt) : undefined),
    ));

    expect(await screen.findByText("Correct the account with an adjustment, then ignore this line.")).toBeInTheDocument();
    expect(await screen.findByRole("link", { name: "Managed portfolio" })).toHaveAttribute("href", `/accounts/${accountId}`);
    expect(screen.getByRole("button", { name: "Ignore" })).toBeInTheDocument();
  });
});

describe("A bank receipt of a fund (adviser-portal-managed-funds FU39)", () => {
  const fundLine = {
    ...unmatched, clientMoneyAccountId: null, fundBankAccountId: "bbbbbbbb-0000-0000-0000-00000000000f", ...ofFund, unmatchedReason: "UnknownReference",
  };
  const fundAccount = {
    ...account, customerId: null, customerName: null, ...ofFund, name: "Example Balanced Fund USD", depositReference: "FUNDREF01",
  };
  const matchPath = `/statement-lines/${lineId}/match`;

  it("says on the list whose money each receipt is", async () => {
    stubBrowser("/statement-lines");
    renderFees(feeUser(), [{ path: "/statement-lines", element: <StatementLinesListPage /> }], "/statement-lines", (request) =>
      path(request) === "/statement-lines"
        ? page([fundLine, { ...unmatched, id: "3f2c0000-0000-0000-0000-0000000000e2", managedFundId: null, managedFundName: null, payerName: "K JONES" }])
        : undefined);

    const row = await screen.findByRole("row", { name: /J SMITH/ });
    const headers = screen.getAllByRole("columnheader").map((cell) => cell.textContent);
    const heldFor = (of: HTMLElement) => within(of).getAllByRole("cell")[headers.indexOf("Held for")]?.textContent;
    expect(headers).toContain("Held for");
    expect([heldFor(row), heldFor(screen.getByRole("row", { name: /K JONES/ }))]).toEqual([fundName, "Customers"]);
  });

  it("shows the fund bank account of the line, and the bank's interest as its match", async () => {
    stubBrowser(`/statement-lines/${lineId}`);
    const interest = {
      ...fundLine, kind: "Interest", status: "Matched", unmatchedReason: null,
      match: { accountId, customerId: null, transactionId, method: "Interest", at: "2026-11-20T02:01:08Z" },
    };
    const { requests } = renderFees(feeUser(), [{ path: "/statement-lines/:id", element: <StatementLineDetailPage /> }], `/statement-lines/${lineId}`,
      serveLine(interest, (request) => (path(request) === `/accounts/${accountId}` ? json(fundAccount) : undefined)));

    expect(await screen.findByText(`Fund bank account of ${fundName}`)).toBeInTheDocument();
    expect(screen.getByText("The bank's interest")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Interest" })).toHaveAttribute("href", `/transactions/${transactionId}`);
    expect(screen.queryByRole("button", { name: "Undo match" })).not.toBeInTheDocument();
    expect(requests.filter((request) => path(request).startsWith("/users/customers"))).toEqual([]);
  });

  it("links the payment of a fund charge, with no action (adviser-portal-fund-charges FC19)", async () => {
    stubBrowser(`/statement-lines/${lineId}`);
    const charge = {
      ...fundLine, direction: "Debit", status: "Matched", unmatchedReason: null, fundChargePaymentId: "p-1",
      match: { accountId, customerId: null, transactionId, method: "FundCharge", at: "2026-12-03T14:00:00Z" },
    };
    renderFees(feeUser(), [{ path: "/statement-lines/:id", element: <StatementLineDetailPage /> }], `/statement-lines/${lineId}`,
      serveLine(charge, (request) => (path(request) === `/accounts/${accountId}` ? json(fundAccount) : undefined)));

    expect(await screen.findByRole("link", { name: "Fund charge payment" })).toHaveAttribute("href", `${F}/charges/payments/p-1`);
    expect(screen.getByText("Fund charge", { selector: "p" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Fund charge" })).toHaveAttribute("href", `/transactions/${transactionId}`);
    expect(screen.queryAllByRole("button")).toEqual([]);
  });

  it("links the firm's payment for a pricing error, with no action (adviser-portal-fund-pricing-errors PE36)", async () => {
    stubBrowser(`/statement-lines/${lineId}`);
    const payment = {
      ...fundLine, status: "Matched", unmatchedReason: null, pricingErrorId: "e-1",
      match: { accountId, customerId: null, transactionId, method: "PricingErrorPayment", at: "2026-12-29T09:40:17Z" },
    };
    renderFees(feeUser(), [{ path: "/statement-lines/:id", element: <StatementLineDetailPage /> }], `/statement-lines/${lineId}`,
      serveLine(payment, (request) => (path(request) === `/accounts/${accountId}` ? json(fundAccount) : undefined)));

    expect(await screen.findByRole("link", { name: "Pricing error" })).toHaveAttribute("href", `${F}/pricing-errors/e-1`);
    expect(screen.getByText("Firm's payment for a pricing error")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Firm's payment" })).toHaveAttribute("href", `/transactions/${transactionId}`);
    expect(screen.queryAllByRole("button")).toEqual([]);
  });

  const renderLine = (line: object) => {
    stubBrowser(`/statement-lines/${lineId}`);
    return renderFees(feeUser(), [{ path: "/statement-lines/:id", element: <StatementLineDetailPage /> }], `/statement-lines/${lineId}`,
      serveLine(line, (request) => (path(request) === `/accounts/${accountId}` ? json(fundAccount) : undefined)));
  };

  it.each([["a payment", "Debit"], ["a refund", "Credit"]])(
    "links %s of the tax of a fund to each quarter it settled, with no action (adviser-portal-fund-tax FT38)", async (_case, direction) => {
      renderLine({
        ...fundLine, direction, status: "Matched", unmatchedReason: null, fundTaxQuarterIds: ["q-3", "q-4"],
        match: { accountId, customerId: null, transactionId, method: "FundTaxPayment", at: "2028-01-21T09:40:17Z" },
      });

      const links = await screen.findAllByRole("link", { name: /^Tax quarter/ });
      expect(links.map((link) => [link.textContent, link.getAttribute("href")])).toEqual([
        ["Tax quarter (1 of 2)", `${F}/tax/quarters/q-3`], ["Tax quarter (2 of 2)", `${F}/tax/quarters/q-4`],
      ]);
      expect(screen.getByText("Tax payment of a fund")).toBeInTheDocument();
      expect(screen.getByRole("link", { name: "Tax payment" })).toHaveAttribute("href", `/transactions/${transactionId}`);
      expect(screen.queryAllByRole("button")).toEqual([]);
    });

  it("links a line of one quarter with no number (adviser-portal-fund-tax FT38)", async () => {
    renderLine({
      ...fundLine, direction: "Debit", status: "Matched", unmatchedReason: null, fundTaxQuarterIds: ["q-3"],
      match: { accountId, customerId: null, transactionId, method: "FundTaxPayment", at: "2028-01-21T09:40:17Z" },
    });

    expect(await screen.findByRole("link", { name: "Tax quarter" })).toHaveAttribute("href", `${F}/tax/quarters/q-3`);
  });

  const mayBeTax = "If this is the fund's payment to Inland Revenue, record it on the tax quarter it pays.";

  it("says where a payment out that nobody recognised is recorded as the tax of a fund (adviser-portal-fund-tax FT38)", async () => {
    renderLine({ ...fundLine, direction: "Debit", unmatchedReason: "UnknownPayment" });

    expect(await screen.findByText(mayBeTax, { exact: false })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: `Tax quarters of ${fundName}` })).toHaveAttribute("href", `${F}/tax/quarters?open=true`);
    expect(screen.getByRole("button", { name: "Ignore" })).toBeInTheDocument();
  });

  it.each([
    ["a payment out of the client money account", { managedFundId: null, managedFundName: null, fundBankAccountId: null }],
    ["a payment out that was ignored", { status: "Ignored" }],
    ["another reason", { unmatchedReason: "PaymentMismatch" }],
    ["a receipt", { direction: "Credit" }],
  ])("does not say so of %s (adviser-portal-fund-tax FT38)", async (_case, overrides) => {
    renderLine({ ...fundLine, direction: "Debit", unmatchedReason: "UnknownPayment", ...overrides });

    expect(await screen.findByText("Value date")).toBeInTheDocument();
    expect(screen.queryByText(mayBeTax, { exact: false })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: /^Tax quarters/ })).not.toBeInTheDocument();
  });

  it("matches it by hand to an account of the fund only", async () => {
    stubBrowser(matchPath);
    const other = { ...fundAccount, id: "aaaaaaaa-0000-0000-0000-000000000002", name: "Example Balanced Fund NZD", currency: "NZD" };
    const { requests, router } = renderFees(
      feeUser(),
      [{ path: "/statement-lines/:id/match", element: <MatchStatementLinePage /> }, { path: "/statement-lines/:id", element: <p>line detail</p> }],
      matchPath,
      serveLine(fundLine, (request) => {
        if (request.method === "POST") {
          return new Response(null, { status: 204 });
        }
        return path(request) === "/accounts" ? page([fundAccount, other]) : undefined;
      }));

    fireEvent.click(await screen.findByRole("button", { name: /Example Balanced Fund USD/ }));
    expect(screen.queryByRole("button", { name: /Example Balanced Fund NZD/ })).not.toBeInTheDocument();
    for (const choice of ["By deposit reference", "By customer", "To a migration batch"]) {
      expect(screen.queryByRole("button", { name: choice })).not.toBeInTheDocument();
    }
    const asked = new URL(requestsTo(requests, "GET", "/accounts")[0].url).searchParams;
    expect([asked.get("managedFundId"), asked.get("status")]).toEqual([fundId, "Open"]);
    expect(screen.getByText(`Credit 500.00 USD to Example Balanced Fund USD of ${fundName}.`)).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Confirm match" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(`/statement-lines/${lineId}`));
    expect(await body(requestsTo(requests, "POST", matchPath)[0])).toEqual({ accountId, rowVersion: "AAAA", note: null });
    expect(requests.filter((request) => path(request).startsWith("/users/customers"))).toEqual([]);
  });

  describe("to a dividend (dividends R49, D98)", () => {
    const owed = (overrides: object = {}) => ({ ...ofFund, status: "Pending", expectedAmount: 850, receivedAmount: null, ...overrides });
    const dividendOf = (id: string, symbol: string, fundPayments: object[], currency = "USD") => ({
      id, instrument: { id: "i-1", symbol, name: symbol }, kind: "Dividend", ratioNew: null, ratioHeld: null, exDate: "2026-11-16",
      recordDate: null, paymentDate: null, origin: "Manual", status: "Effective", memo: null, createdBy: null, createdAt: "2026-11-16T00:00:00Z",
      effectiveAt: "2026-11-16T00:00:00Z", effectiveBy: null, appliedAt: null, cancelledAt: null, cancelledBy: null, cancelNote: null,
      entitlements: { total: 1, posted: 0, pending: 1, notApplied: 0 }, election: null, rowVersion: "AAAB", fundPayments,
      dividend: { amountPerShare: 1, currency, taxSource: "Foreign", imputationCreditPerShare: 0, foreignTaxRatePercent: 15, reinvestmentPrice: null },
      payment: { expectedAmount: 93.5, receivedAmount: null, difference: null, currency, statementLineId: null, paidAt: null },
    });
    const waiting = dividendOf("d-1", "ACME", [owed()]);

    function renderMatch(line: object, unit: object | null, dividends: object[] = [waiting]) {
      stubBrowser(matchPath);
      return renderFees(
        feeUser(),
        [{ path: "/statement-lines/:id/match", element: <MatchStatementLinePage /> }, { path: "/statement-lines/:id", element: <p>line detail</p> }],
        matchPath,
        serveLine(line, (request) => {
          if (request.method === "POST") {
            return new Response(null, { status: 204 });
          }
          switch (path(request)) {
            case F:
              return json(fund({ unit }));
            case "/accounts":
              return page([fundAccount]);
            case "/corporate-actions":
              return page(dividends);
            default:
              return undefined;
          }
        }));
    }

    it("offers only the dividends that this fund waits for, once it has units", async () => {
      const { requests, router } = renderMatch(fundLine, fund().unit, [
        waiting,
        dividendOf("d-2", "OTHERFUND", [owed({ managedFundId: "f-2", managedFundName: "Other" })]),
        dividendOf("d-3", "RECEIVED", [owed({ receivedAmount: 850 })]),
        dividendOf("d-4", "POSTED", [owed({ status: "Posted", receivedAmount: 850 })]),
        dividendOf("d-5", "NZDONLY", [owed()], "NZD"),
        dividendOf("d-6", "CUSTOMERS", []),
      ]);

      fireEvent.click(await screen.findByRole("button", { name: "ACME · owed 850.00 USD · ex 2026-11-16" }));
      expect(screen.getAllByRole("button", { name: /· owed/ })).toHaveLength(1);
      expect(screen.getByText("The fund has units, so this receipt can be matched to a dividend only.")).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: /Example Balanced Fund USD/ })).not.toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "To an account" })).not.toBeInTheDocument();
      expect(screen.getByText("The custodian paid 500.00 USD and the fund is owed 850.00 USD. Matching books 850.00 USD on the fund's account."))
        .toBeInTheDocument();
      fireEvent.change(screen.getByLabelText("Note"), { target: { value: "Advice of 19 Nov" } });
      fireEvent.click(screen.getByRole("button", { name: "Confirm match" }));

      await waitFor(() => expect(router.state.location.pathname).toBe(`/statement-lines/${lineId}`));
      expect(await body(requestsTo(requests, "POST", matchPath)[0])).toEqual({ corporateActionId: "d-1", rowVersion: "AAAA", note: "Advice of 19 Nov" });
    });

    it("offers an account or a dividend while the fund has no unit", async () => {
      renderMatch({ ...fundLine, amount: 850 }, null);

      expect(await screen.findByRole("button", { name: /Example Balanced Fund USD/ })).toBeInTheDocument();
      fireEvent.click(screen.getByRole("button", { name: "To a dividend" }));
      fireEvent.click(await screen.findByRole("button", { name: /ACME · owed/ }));
      expect(screen.queryByRole("button", { name: /Example Balanced Fund USD/ })).not.toBeInTheDocument();
      expect(screen.queryByText(/The custodian paid/)).not.toBeInTheDocument();
      fireEvent.click(screen.getByRole("button", { name: "To an account" }));
      expect(await screen.findByRole("button", { name: /Example Balanced Fund USD/ })).toBeInTheDocument();
    });

    it.each([["with a unit", fund().unit], ["with no unit", null]])(
      "offers only the account for the bank's interest of a fund %s (managed-funds R23)", async (_case, unit) => {
        const { requests } = renderMatch({ ...fundLine, kind: "Interest", unmatchedReason: "NoFundAccount" }, unit);

        fireEvent.click(await screen.findByRole("button", { name: /Example Balanced Fund USD/ }));
        expect(screen.getByRole("button", { name: "Confirm match" })).toBeInTheDocument();
        expect(screen.queryByRole("button", { name: "To a dividend" })).not.toBeInTheDocument();
        expect(requestsTo(requests, "GET", "/corporate-actions")).toEqual([]);
      });

    it("says when no dividend waits for the fund", async () => {
      renderMatch(fundLine, fund().unit, [dividendOf("d-6", "CUSTOMERS", [])]);

      expect(await screen.findByText(`No dividend in USD waits for the payment of ${fundName}.`)).toBeInTheDocument();
    });
  });

  it("says when the fund has no open account in the currency", async () => {
    stubBrowser(matchPath);
    renderFees(feeUser(), [{ path: "/statement-lines/:id/match", element: <MatchStatementLinePage /> }], matchPath,
      serveLine(fundLine, (request) => (path(request) === "/accounts" ? page([]) : undefined)));

    expect(await screen.findByText(`${fundName} has no open account in USD.`)).toBeInTheDocument();
  });
});
