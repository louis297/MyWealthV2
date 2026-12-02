import { fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AdvisoryFeeChargePage } from "@/features/advisoryFees/AdvisoryFeeChargePage";
import { accountA, chargeA1, custodialAccount, page } from "@/test/advisoryFees";
import { adviser, feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";

const routes = [{ path: "/accounts/:id/advisory-fee/charges/:chargeId", element: <AdvisoryFeeChargePage /> }];
const chargePath = `/accounts/${accountA}/advisory-fee/charges/chg-a1`;
const apiCharge = `/accounts/${accountA}/advisory-fee-charges/chg-a1`;

function serve(options: { account?: Record<string, unknown>; charges?: Record<string, unknown>[]; waive?: Handler } = {}): Handler {
  let served = 0;
  const charges = options.charges ?? [chargeA1({ collections: [] })];
  return async (request) => {
    const url = new URL(request.url);
    if (request.method === "POST" && url.pathname === `/api${apiCharge}/waive`) {
      return (await options.waive?.(request)) ?? new Response(null, { status: 204 });
    }
    if (request.method !== "GET") {
      return undefined;
    }
    if (url.pathname === `/api/accounts/${accountA}`) {
      return json(options.account ?? custodialAccount());
    }
    if (url.pathname === `/api${apiCharge}`) {
      const charge = charges[Math.min(served, charges.length - 1)];
      served += 1;
      return json(charge);
    }
    if (url.pathname.endsWith("/advisory-fee-accruals")) {
      return json(page([]));
    }
    return undefined;
  };
}

async function openDialog() {
  fireEvent.click(await screen.findByRole("button", { name: "Waive" }));
  return screen.findByRole("dialog");
}

function typeNote(value: string) {
  fireEvent.change(screen.getByLabelText("Why is it waived?"), { target: { value } });
}

describe("waive an advisory fee charge (adviser-portal-advisory-fees FA24, FA25)", () => {
  beforeEach(() => {
    stubBrowser(chargePath);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("offers Waive to a TenantAdmin while part of the charge is unpaid, also on a Closed account (FA24)", async () => {
    renderFees(feeUser(), routes, chargePath, serve({ account: custodialAccount({ status: "Closed" }) }));

    expect(await screen.findByRole("button", { name: "Waive" })).toBeInTheDocument();
  });

  it("does not offer Waive on a charge with nothing unpaid (FA24)", async () => {
    renderFees(feeUser(), routes, chargePath, serve({ charges: [chargeA1({ collectedAmount: 595.89, unpaidAmount: 0, collections: [] })] }));

    await screen.findByText("Paid");
    expect(screen.queryByRole("button", { name: "Waive" })).not.toBeInTheDocument();
  });

  it("never offers Waive to an Adviser (FA24)", async () => {
    renderFees(adviser(), routes, chargePath, serve());

    await screen.findByText("Part paid");
    expect(screen.queryByRole("button", { name: "Waive" })).not.toBeInTheDocument();
  });

  it("names the amount, asks for a note and sends note and rowVersion, then reads the charge and the account again (FA24)", async () => {
    const { requests } = renderFees(
      feeUser(),
      routes,
      chargePath,
      serve({ charges: [chargeA1({ collections: [] }), chargeA1({ waivedAmount: 195.89, unpaidAmount: 0, collections: [] })] }),
    );
    const dialog = await openDialog();
    expect(dialog).toHaveTextContent("Waive 195.89 NZD?");
    expect(dialog).toHaveTextContent("The firm gives this amount up. No transaction is written, and a waiver cannot be undone.");
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));
    expect(await screen.findByText("Enter a note.")).toBeInTheDocument();
    expect(requestsTo(requests, "POST", `${apiCharge}/waive`)).toHaveLength(0);

    typeNote("  Hardship, agreed with the client ");
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    await waitFor(() => expect(requestsTo(requests, "POST", `${apiCharge}/waive`)).toHaveLength(1));
    const [sent] = requestsTo(requests, "POST", `${apiCharge}/waive`);
    expect(sent.headers.get("X-MyWealth-Request")).toBe("1");
    expect(sent.headers.has("Idempotency-Key")).toBe(false);
    expect(await sent.json()).toEqual({ note: "Hardship, agreed with the client", rowVersion: "c1" });
    await waitFor(() => expect(requestsTo(requests, "GET", apiCharge)).toHaveLength(2));
    expect(requestsTo(requests, "GET", `/accounts/${accountA}`)).toHaveLength(2);
    await waitFor(() => expect(screen.queryByRole("button", { name: "Waive" })).not.toBeInTheDocument());
  });

  it("on 409 stale_row_version says the charge changed, closes the dialog and reads the charge again (FA25)", async () => {
    const { requests } = renderFees(
      feeUser(),
      routes,
      chargePath,
      serve({
        charges: [chargeA1({ collections: [] }), chargeA1({ unpaidAmount: 64.38, collectedAmount: 531.51, rowVersion: "c2", collections: [] })],
        waive: () => problem(409, { code: "stale_row_version", detail: "Stale." }),
      }),
    );
    await openDialog();
    typeNote("Hardship");
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    expect(await screen.findByText("This charge changed. Check it and try again.")).toBeInTheDocument();
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    await waitFor(() => expect(requestsTo(requests, "GET", apiCharge)).toHaveLength(2));
    const again = await openDialog();
    expect(again).toHaveTextContent("Waive 64.38 NZD?");
  });

  it("shows a 400 at Note at the note (FA25)", async () => {
    renderFees(
      feeUser(),
      routes,
      chargePath,
      serve({ waive: () => problem(400, { errors: { Note: ["Note must be 500 characters or fewer."] } }) }),
    );
    await openDialog();
    typeNote("x");
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    expect(await screen.findByText("Note must be 500 characters or fewer.")).toBeInTheDocument();
    expect(screen.getByRole("dialog")).toBeInTheDocument();
  });

  it("shows the sentence of any other 400 and reads the charge again (FA25)", async () => {
    const { requests } = renderFees(
      feeUser(),
      routes,
      chargePath,
      serve({ waive: () => problem(400, { errors: { Id: ["Nothing is unpaid on this charge."] } }) }),
    );
    await openDialog();
    typeNote("Hardship");
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    expect(await screen.findByText("Nothing is unpaid on this charge.")).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", apiCharge)).toHaveLength(2));
  });
});
