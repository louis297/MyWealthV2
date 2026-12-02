import { screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AccountDetailPage } from "@/features/accounts/AccountDetailPage";
import { kindLabel } from "@/features/bankReconciliations/bankReconciliationLabels";
import { accountA, custodialAccount } from "@/test/advisoryFees";
import { feeUser, json, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";

const routes = [{ path: "/accounts/:id", element: <AccountDetailPage /> }];
const path = `/accounts/${accountA}`;

const closing = custodialAccount({
  unpaidAdvisoryFee: 0,
  availableCash: 0,
  closure: {
    id: "cl-g",
    status: "InProgress",
    payoutAmount: 199737.07,
    withdrawalId: null,
    requestedAt: "2027-05-20T01:10:00Z",
    completedAt: null,
  },
});
const closed = custodialAccount({
  status: "Closed",
  unpaidAdvisoryFee: 0,
  availableCash: 0,
  closure: {
    id: "cl-h",
    status: "Completed",
    payoutAmount: 0,
    withdrawalId: null,
    requestedAt: "2027-05-21T01:10:00Z",
    completedAt: "2027-05-21T01:10:00Z",
  },
});

function serve(account: Record<string, unknown>, closure?: Record<string, unknown> | "pending"): Handler {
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
    if (url.pathname.startsWith(`/api/accounts/${accountA}/closures/`) && closure) {
      return closure === "pending" ? new Promise<Response>(() => {}) : json(closure);
    }
    return undefined;
  };
}

describe("the advisory fee of a closure and the reconciliation label (adviser-portal-advisory-fees FA33, FA34)", () => {
  beforeEach(() => {
    stubBrowser(path);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("adds the fee a closing account's closure took to the banner (FA33)", async () => {
    const { requests } = renderFees(
      feeUser(),
      routes,
      path,
      serve(closing, { id: "cl-g", status: "InProgress", advisoryFeeCollected: 98.55, advisoryFeeWaived: 0 }),
    );

    expect(await screen.findByText("An advisory fee of 98.55 NZD was taken first.")).toBeInTheDocument();
    expect(requestsTo(requests, "GET", `/accounts/${accountA}/closures/cl-g`)).toHaveLength(1);
  });

  it("shows the fee taken and waived at the closure of a Closed account (FA33)", async () => {
    renderFees(
      feeUser(),
      routes,
      path,
      serve(closed, { id: "cl-h", status: "Completed", advisoryFeeCollected: 3, advisoryFeeWaived: 40.84 }),
    );

    expect(await screen.findByText("Advisory fee taken at the closure: 3.00 NZD.")).toBeInTheDocument();
    expect(screen.getByText("Advisory fee waived at the closure: 40.84 NZD.")).toBeInTheDocument();
  });

  it("is as before with both amounts 0, or while the read has not answered (FA33)", async () => {
    renderFees(feeUser(), routes, path, serve(closed, "pending"));

    await screen.findByText(/Closed by account closure on/);
    await waitFor(() => expect(screen.queryByText(/Advisory fee (taken|waived) at the closure/)).not.toBeInTheDocument());
  });

  it("labels the reconciliation item AdvisoryFees (FA34)", () => {
    expect(kindLabel("AdvisoryFees")).toBe("Advisory fees held in the trust account");
  });
});
