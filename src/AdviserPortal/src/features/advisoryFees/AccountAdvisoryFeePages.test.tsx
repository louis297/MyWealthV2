import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { AccountAdvisoryFeePage } from "@/features/advisoryFees/AccountAdvisoryFeePage";
import { AdvisoryFeeChargePage } from "@/features/advisoryFees/AdvisoryFeeChargePage";
import { chargeStatus } from "@/features/advisoryFees/chargeStatus";
import { accountA, accountSchedule, accrual, chargeA1, custodialAccount, page } from "@/test/advisoryFees";
import { chooseOption } from "@/test/chooseOption";
import { adviser, feeUser, json, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";
import { numericColumns, numericOnly } from "@/test/numeric";
import { filterBar } from "@/test/fieldWidths";

const routes = [
  { path: "/accounts/:id/advisory-fee", element: <AccountAdvisoryFeePage /> },
  { path: "/accounts/:id/advisory-fee/charges/:chargeId", element: <AdvisoryFeeChargePage /> },
];
const feePath = `/accounts/${accountA}/advisory-fee`;
const chargePath = `${feePath}/charges/chg-a1`;

const may = chargeA1({
  id: "chg-a2",
  periodFrom: "2027-05-01",
  periodTo: "2027-05-31",
  days: 31,
  amount: 615.96,
  collectedAmount: 615.96,
  unpaidAmount: 0,
});
const waived = chargeA1({
  id: "chg-b1",
  periodFrom: "2027-03-01",
  periodTo: "2027-03-31",
  days: 31,
  amount: 64.38,
  collectedAmount: 0,
  waivedAmount: 64.38,
  unpaidAmount: 0,
  waiver: { amount: 64.38, note: "Hardship, agreed with the client", waivedBy: { id: "u1", name: "Tina Admin" }, waivedAt: "2027-05-04T02:10:00Z" },
});

function serve(options: { account?: Record<string, unknown>; charge?: Record<string, unknown> } = {}): Handler {
  return (request) => {
    const url = new URL(request.url);
    if (request.method !== "GET") {
      return undefined;
    }
    switch (url.pathname) {
      case `/api/accounts/${accountA}`:
        return json(options.account ?? custodialAccount());
      case `/api/accounts/${accountA}/advisory-fee-schedule`:
        return json(accountSchedule);
      case `/api/accounts/${accountA}/advisory-fee-charges`:
        return json(page(url.searchParams.get("unpaid") === "true" ? [chargeA1()] : [may, chargeA1(), waived]));
      case `/api/accounts/${accountA}/advisory-fee-charges/chg-a1`:
        return json(options.charge ?? chargeA1({ collections: [{ transactionId: "tx-1", amount: 400, bookedAt: "2027-05-02T13:30:02Z" }] }));
      case `/api/accounts/${accountA}/advisory-fee-accruals`:
        return json(
          page([
            accrual(),
            accrual({ date: "2027-04-29", complete: false, value: 799000, amount: 19.8 }),
            accrual({ date: "2027-05-01", chargeId: null }),
            accrual({ date: "2027-03-01", chargeId: null, billable: false }),
          ]),
        );
      default:
        return undefined;
    }
  };
}

function params(requests: Request[], path: string) {
  return requestsTo(requests, "GET", path).map((request) => new URL(request.url).searchParams);
}

function rowOf(table: HTMLElement, text: string) {
  return within(within(table).getByText(text).closest("tr") as HTMLElement);
}

describe("the advisory fee of an account and one charge (adviser-portal-advisory-fees FA21–FA23)", () => {
  beforeEach(() => {
    stubBrowser(feePath);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("works out the status of a charge in five cases (FA21)", () => {
    const status = (collected: number, waivedAmount: number, unpaid: number) =>
      chargeStatus({ collectedAmount: collected, waivedAmount, unpaidAmount: unpaid });
    expect(status(10, 0, 0)).toBe("Paid");
    expect(status(0, 10, 0)).toBe("Waived");
    expect(status(4, 6, 0)).toBe("Part paid, rest waived");
    expect(status(4, 0, 6)).toBe("Part paid");
    expect(status(0, 0, 10)).toBe("Unpaid");
  });

  it("shows the rates, the unpaid fee and the charges with their status (FA21)", async () => {
    renderFees(feeUser(), routes, feePath, serve());

    // adviser-portal-page-structure PS14: the tab has no title and no account line; the header of the account names it.
    expect(await screen.findByRole("link", { name: "1% to 500,000.00 · 0.75% above, a year, since 2027-01-18" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { level: 1, name: "Advisory fee" })).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "A Growth" })).not.toBeInTheDocument();
    const charges = await screen.findByRole("table", { name: "Charges" });
    expect(within(charges).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Period",
      "Days",
      "Average value",
      "Charge",
      "Collected",
      "Waived",
      "Unpaid",
      "Status",
    ]);
    const april = rowOf(charges, "2027-04-01 to 2027-04-30");
    expect(within(charges).getByRole("link", { name: "2027-04-01 to 2027-04-30" })).toHaveAttribute(
      "href",
      `/accounts/${accountA}/advisory-fee/charges/chg-a1`,
    );
    expect(april.getByText("800,000.00 NZD")).toBeInTheDocument();
    expect(april.getByText("595.89 NZD")).toBeInTheDocument();
    expect(april.getByText("400.00 NZD")).toBeInTheDocument();
    expect(april.getByText("—")).toBeInTheDocument();
    expect(april.getByText("195.89 NZD")).toHaveClass("text-destructive");
    expect(april.getByText("Part paid")).toBeInTheDocument();
    expect(rowOf(charges, "2027-05-01 to 2027-05-31").getByText("Paid")).toBeInTheDocument();
    expect(rowOf(charges, "2027-03-01 to 2027-03-31").getByText("Waived")).toBeInTheDocument();
  });

  it("shows the status of each charge as a status badge with its tone (adviser-portal-page-pass PP2, PP3)", async () => {
    renderFees(feeUser(), routes, feePath, serve());

    await screen.findByRole("link", { name: "2027-04-01 to 2027-04-30" });
    const charges = screen.getByRole("table", { name: "Charges" });
    expect(rowOf(charges, "2027-04-01 to 2027-04-30").getByText("Part paid")).toHaveAttribute("data-tone", "progress");
    expect(rowOf(charges, "2027-05-01 to 2027-05-31").getByText("Paid")).toHaveAttribute("data-tone", "done");
    expect(rowOf(charges, "2027-03-01 to 2027-03-31").getByText("Waived")).toHaveAttribute("data-tone", "neutral");
  });

  it("shows the status of one charge as a status badge with its tone (adviser-portal-page-pass PP2, PP3)", async () => {
    renderFees(feeUser(), routes, chargePath, serve());

    expect(await screen.findByText("Part paid")).toHaveAttribute("data-tone", "progress");
  });

  it("has numeric cells in the columns of figures of the charges and the daily amounts (adviser-portal-page-pass PP4)", async () => {
    renderFees(feeUser(), routes, feePath, serve());

    await screen.findByRole("link", { name: "2027-04-01 to 2027-04-30" });
    expect(numericColumns(screen.getByRole("table", { name: "Charges" }))).toEqual(
      numericOnly(["Days", "Average value", "Charge", "Collected", "Waived", "Unpaid"]),
    );
    const days = screen.getByRole("table", { name: "Daily amounts" });
    await within(days).findAllByRole("link", { name: "0.9063%" });
    expect(numericColumns(days)).toEqual(numericOnly(["Value", "Rate a year", "Amount"]));
  });

  it("has numeric cells in the columns of figures of one charge (adviser-portal-page-pass PP4)", async () => {
    renderFees(feeUser(), routes, chargePath, serve());

    const collections = await screen.findByRole("table", { name: "Collections" });
    expect(numericColumns(collections)).toEqual(numericOnly(["Amount"]));
    const days = await screen.findByRole("table", { name: "Days of this charge" });
    await within(days).findAllByRole("link", { name: "0.9063%" });
    expect(numericColumns(days)).toEqual(numericOnly(["Value", "Rate a year", "Amount"]));
  });

  it("sends unpaid=true with Unpaid only (FA21)", async () => {
    const { requests } = renderFees(feeUser(), routes, feePath, serve());
    await screen.findByRole("table", { name: "Charges" });

    fireEvent.click(screen.getByRole("checkbox", { name: "Unpaid only" }));
    await waitFor(() => expect(params(requests, `/accounts/${accountA}/advisory-fee-charges`).at(-1)?.get("unpaid")).toBe("true"));
    expect(params(requests, `/accounts/${accountA}/advisory-fee-charges`)[0].has("unpaid")).toBe(false);
  });

  it("shows the daily amounts with the day of the stored valuation, the incomplete line and the billing (FA22)", async () => {
    renderFees(feeUser(), routes, feePath, serve());

    const days = await screen.findByRole("table", { name: "Daily amounts" });
    await within(days).findByRole("link", { name: "2027-04-30" });
    expect(within(days).getAllByRole("columnheader").map((cell) => cell.textContent)).toEqual([
      "Day",
      "Value",
      "Rate a year",
      "Amount",
      "Billing",
    ]);
    expect(within(days).getByRole("link", { name: "2027-04-30" })).toHaveAttribute(
      "href",
      `/accounts/${accountA}/valuation?date=2027-04-30`,
    );
    const billed = rowOf(days, "2027-04-30");
    expect(billed.getByText("19.86301370")).toBeInTheDocument();
    expect(billed.getByRole("link", { name: "0.9063%" })).toHaveAttribute("href", "/fees/advisory/sch-current");
    expect(billed.getByRole("link", { name: "Billed" })).toHaveAttribute("href", `/accounts/${accountA}/advisory-fee/charges/chg-a1`);
    expect(
      rowOf(days, "2027-04-29").getByText(
        "Incomplete valuation: a holding had no price on this day, so the fee was worked out on the rest.",
      ),
    ).toBeInTheDocument();
    expect(rowOf(days, "2027-05-01").getByText("Not billed yet")).toBeInTheDocument();
    const never = rowOf(days, "2027-03-01");
    expect(never.getByText("Never billed")).toBeInTheDocument();
    expect(never.getByText("Accrued before the account was closed. It is not charged.")).toBeInTheDocument();
  });

  it("has Billing standard and From and To short in the filter bar of the daily amounts (adviser-portal-control-widths CW3)", async () => {
    renderFees(feeUser(), routes, feePath, serve());
    await screen.findByRole("table", { name: "Daily amounts" });

    expect(filterBar(document.body)).toEqual({ wrapped: [], notStandard: { From: "short", To: "short" } });
  });
  it("sends billed, from and to from the filters of the daily amounts (FA22)", async () => {
    const { requests } = renderFees(feeUser(), routes, feePath, serve());
    await screen.findByRole("table", { name: "Daily amounts" });

    await chooseOption("Billing", "Not billed");
    await waitFor(() => expect(params(requests, `/accounts/${accountA}/advisory-fee-accruals`).at(-1)?.get("billed")).toBe("false"));
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2027-04-01" } });
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2027-04-30" } });
    await waitFor(() => {
      const last = params(requests, `/accounts/${accountA}/advisory-fee-accruals`).at(-1);
      expect([last?.get("from"), last?.get("to"), last?.get("billed")]).toEqual(["2027-04-01", "2027-04-30", "false"]);
    });
  });

  it("shows the empty messages (FA21, FA22)", async () => {
    renderFees(feeUser(), routes, feePath, (request) => {
      const url = new URL(request.url);
      if (url.pathname.endsWith("/advisory-fee-charges") || url.pathname.endsWith("/advisory-fee-accruals")) {
        return json(page([]));
      }
      return serve()(request);
    });

    expect(await screen.findByText("No advisory fee has been billed on this account yet.")).toBeInTheDocument();
    expect(screen.getByText("No day has been accrued on this account yet.")).toBeInTheDocument();
  });

  it("says an External account pays no advisory fee and sends no other read (FA21)", async () => {
    const { requests } = renderFees(feeUser(), routes, feePath, serve({ account: custodialAccount({ custodyMode: "External" }) }));

    expect(await screen.findByText("An External account pays no advisory fee.")).toBeInTheDocument();
    expect(requests.filter((request) => new URL(request.url).pathname.includes("/advisory-fee"))).toHaveLength(0);
  });

  it("shows one charge with its figures, its collections and its days, and the run for a TenantAdmin (FA23)", async () => {
    const { requests } = renderFees(feeUser(), routes, chargePath, serve());

    expect(await screen.findByText("2027-04-01 to 2027-04-30 (30 days)")).toBeInTheDocument();
    expect(screen.getByText("800,000.00 NZD")).toBeInTheDocument();
    expect(screen.getByText("595.89041100")).toBeInTheDocument();
    expect(screen.getByText("595.89 NZD")).toBeInTheDocument();
    expect(screen.getByText("Part paid")).toBeInTheDocument();
    expect(screen.getByText("Charged at", { selector: "dt" }).nextElementSibling).toHaveTextContent("2027-05-03 01:30");
    expect(screen.getByRole("link", { name: "Advisory fee run" })).toHaveAttribute("href", "/fees/advisory-runs/run-may-2");
    const collections = screen.getByRole("table", { name: "Collections" });
    const row = rowOf(collections, "400.00 NZD");
    expect(row.getByRole("link", { name: "View the transaction" })).toHaveAttribute("href", "/transactions/tx-1");
    const days = await screen.findByRole("table", { name: "Days of this charge" });
    expect(within(days).queryByRole("columnheader", { name: "Billing" })).not.toBeInTheDocument();
    await waitFor(() => expect(params(requests, `/accounts/${accountA}/advisory-fee-accruals`).at(-1)?.get("chargeId")).toBe("chg-a1"));
    expect(screen.queryByLabelText("Billing")).not.toBeInTheDocument();
  });

  it("shows no run link to an Adviser, Nothing collected yet, and the waiver (FA23)", async () => {
    renderFees(adviser(), routes, chargePath, serve({ charge: { ...waived, id: "chg-a1", collections: [] } }));

    expect(await screen.findByText("Nothing collected yet.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Advisory fee run" })).not.toBeInTheDocument();
    expect(screen.getByText("Waived 64.38 NZD on 2027-05-04 14:10 by Tina Admin: Hardship, agreed with the client")).toBeInTheDocument();
  });

  it("shows Not found for an unknown or other-tenant charge (FA14)", async () => {
    renderFees(feeUser(), routes, `${feePath}/charges/chg-unknown`, serve());

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});
