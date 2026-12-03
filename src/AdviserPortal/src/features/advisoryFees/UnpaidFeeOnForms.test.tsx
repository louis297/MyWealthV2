import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AccountsListPage } from "@/features/accounts/AccountsListPage";
import type { Account } from "@/features/accounts/accountsApi";
import { WithdrawableCash } from "@/features/accounts/WithdrawableCash";
import { PlaceOrderPage } from "@/features/orders/PlaceOrderPage";
import { accountA, custodialAccount, page } from "@/test/advisoryFees";
import { feeUser, json, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";

const line = "An advisory fee of 195.89 NZD is unpaid and is taken off first.";

function serve(account: Record<string, unknown>, list: Record<string, unknown>[] = [account]): Handler {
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
    if (url.pathname === "/api/instruments") {
      return json(page([]));
    }
    if (url.pathname === "/api/accounts") {
      const items = url.searchParams.get("hasUnpaidAdvisoryFee") === "true"
        ? list.filter((item) => (item.unpaidAdvisoryFee as number) > 0)
        : list;
      return json(page(items));
    }
    return undefined;
  };
}

describe("the unpaid advisory fee on the forms and the accounts list (adviser-portal-advisory-fees FA28, FA29)", () => {
  beforeEach(() => {
    stubBrowser("/accounts");
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("adds the line under Available to withdraw of the withdraw, transfer and convert forms when the account owes (FA28)", async () => {
    const owing = custodialAccount() as unknown as Account;
    renderFees(feeUser(), [{ path: "/form", element: <WithdrawableCash account={owing} /> }], "/form");

    expect(await screen.findByText("Available to withdraw 0.00 NZD")).toBeInTheDocument();
    expect(await screen.findByText(line)).toBeInTheDocument();
  });

  it("adds no line when the account owes nothing (FA28)", async () => {
    const clear = custodialAccount({ unpaidAdvisoryFee: 0, availableCash: 0 }) as unknown as Account;
    renderFees(feeUser(), [{ path: "/form", element: <WithdrawableCash account={clear} /> }], "/form");

    await screen.findByText("Available to withdraw 0.00 NZD");
    expect(screen.queryByText(/advisory fee/i)).not.toBeInTheDocument();
  });

  it("shows the line above the Place order form when the account owes, and not otherwise (FA28)", async () => {
    const routes = [{ path: "/accounts/:id/order", element: <PlaceOrderPage /> }];
    renderFees(feeUser(), routes, `/accounts/${accountA}/order`, serve(custodialAccount()));

    expect(await screen.findByText(line)).toBeInTheDocument();
  });

  it("shows no line on Place order for an account that owes nothing (FA28)", async () => {
    const routes = [{ path: "/accounts/:id/order", element: <PlaceOrderPage /> }];
    renderFees(feeUser(), routes, `/accounts/${accountA}/order`, serve(custodialAccount({ unpaidAdvisoryFee: 0 })));

    await screen.findByRole("heading", { name: "Place order" });
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(screen.queryByText(line)).not.toBeInTheDocument();
  });

  it("filters the accounts that owe, keeps the filter in the address and shows Fee unpaid on a row (FA29)", async () => {
    const other = { ...custodialAccount({ unpaidAdvisoryFee: 0, availableCash: 10 }), id: "acc-other", name: "B Income" };
    const { requests, router } = renderFees(
      feeUser(),
      [{ path: "/accounts", element: <AccountsListPage /> }],
      "/accounts",
      serve(custodialAccount(), [custodialAccount(), other]),
    );

    const owing = await screen.findByRole("link", { name: "A Growth" });
    expect(within(owing.closest("tr") as HTMLElement).getByText("Fee unpaid 195.89 NZD")).toBeInTheDocument();
    const clear = screen.getByRole("link", { name: "B Income" });
    expect(within(clear.closest("tr") as HTMLElement).queryByText(/Fee unpaid/)).not.toBeInTheDocument();

    fireEvent.click(screen.getByRole("checkbox", { name: "Unpaid advisory fee" }));
    await waitFor(() => expect(router.state.location.search).toContain("unpaidFee=1"));
    await waitFor(() =>
      expect(requestsTo(requests, "GET", "/accounts").at(-1)?.url).toContain("hasUnpaidAdvisoryFee=true"),
    );
    await waitFor(() => expect(screen.queryByRole("link", { name: "B Income" })).not.toBeInTheDocument());
    expect(requestsTo(requests, "GET", "/accounts")[0].url).not.toContain("hasUnpaidAdvisoryFee");
    // adviser-portal-accounts-list AL2: the list holds the Open accounts, which are every account that owes.
    expect(requestsTo(requests, "GET", "/accounts").at(-1)?.url).toContain("status=Open");
  });

  it("reads the filter from the address and says when no account owes (FA29)", async () => {
    const clear = custodialAccount({ unpaidAdvisoryFee: 0 });
    const { requests } = renderFees(
      feeUser(),
      [{ path: "/accounts", element: <AccountsListPage /> }],
      "/accounts?unpaidFee=1",
      serve(clear, [clear]),
    );

    expect(await screen.findByText("No account has an unpaid advisory fee.")).toBeInTheDocument();
    expect(screen.getByRole("checkbox", { name: "Unpaid advisory fee" })).toBeChecked();
    expect(requestsTo(requests, "GET", "/accounts")[0].url).toContain("hasUnpaidAdvisoryFee=true");
    expect(requestsTo(requests, "GET", "/accounts")[0].url).toContain("status=Open");
  });
});
