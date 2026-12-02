import { fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { CloseAccountPage } from "@/features/accountClosures/CloseAccountPage";
import { advisoryFeeEstimate } from "@/features/accounts/custodyRules";
import { accountA, custodialAccount } from "@/test/advisoryFees";
import { chooseOption } from "@/test/chooseOption";
import { adviser, feeUser, json, problem, renderFees, requestsTo, stubBrowser, type Handler } from "@/test/fees";

const routes = [
  { path: "/accounts/:id/close", element: <CloseAccountPage /> },
  { path: "/accounts/:id", element: <p>Account page</p> },
];
const closePath = `/accounts/${accountA}/close`;

const payee = {
  id: "payee-1",
  customerId: "cccccccc-cccc-cccc-cccc-cccccccccccc",
  currency: "NZD",
  bankName: "ANZ",
  accountName: "J Smith",
  accountNumber: "06-0123-0456789-00",
  status: "Verified",
  added: { by: { id: "x", name: "Ann Adviser" }, at: "2027-05-01T03:00:00Z" },
  review: null,
  removal: null,
  rowVersion: "AAAA",
};

/** advisory-fee-at-closure §1.1 G on Thursday 20 May at 13:10, and H on Friday 21 May. */
const g = custodialAccount({ cashBalance: 199835.62, availableCash: 199835.62, unpaidAdvisoryFee: 0, accruedAdvisoryFee: 93.07862789 });
const h = custodialAccount({ cashBalance: 3, availableCash: 3, unpaidAdvisoryFee: 0, accruedAdvisoryFee: 43.8370959 });

const feeSentence =
  "The advisory fee is worked out when you confirm, up to the last valued day, so it can be a little higher. The withdrawal shows the amount that is paid.";
const shortfallSentence =
  "The cash may not cover the advisory fee: about 40.84 NZD would be left unpaid. A firm administrator can close the account and waive it.";
const waiveLabel = "Waive the advisory fee that the cash does not cover";

function serve(account: Record<string, unknown>, post?: Handler): Handler {
  return async (request) => {
    const url = new URL(request.url);
    if (request.method === "POST") {
      return (await post?.(request)) ?? json({ id: "closure-1" }, 201);
    }
    switch (url.pathname) {
      case `/api/accounts/${accountA}`:
        return json(account);
      case `/api/accounts/${accountA}/holdings`:
        return json({ items: [] });
      case `/api/accounts/${accountA}/portfolio`:
        return problem(404, { title: "Not found" });
      case "/api/withdrawals":
      case "/api/orders":
      case "/api/adjustment-requests":
        return json({ items: [], page: 1, pageSize: 20, totalCount: 0 });
      case "/api/nominated-bank-accounts":
        return json({ items: [payee], page: 1, pageSize: 20, totalCount: 1 });
      default:
        return undefined;
    }
  };
}

function detail(label: string) {
  return screen.getByText(label, { selector: "dt" }).nextElementSibling as HTMLElement;
}

async function review(memo = "Moving away") {
  fireEvent.change(await screen.findByLabelText("Memo"), { target: { value: memo } });
  fireEvent.click(screen.getByRole("button", { name: "Review" }));
}

async function sent(requests: Request[]) {
  await waitFor(() => expect(requestsTo(requests, "POST", `/accounts/${accountA}/closures`)).toHaveLength(1));
  return requestsTo(requests, "POST", `/accounts/${accountA}/closures`)[0].json();
}

describe("the advisory fee on the Close account page (adviser-portal-advisory-fees FA30–FA32)", () => {
  beforeEach(() => {
    stubBrowser(closePath);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("works out the estimate from the unpaid fee and the rounded accrued fee (FA30)", () => {
    expect(advisoryFeeEstimate(199835.62, 93.07862789, 0, 2)).toEqual({ fee: 93.08, payout: 199742.54, shortfall: 0 });
    expect(advisoryFeeEstimate(3, 43.8370959, 0, 2)).toEqual({ fee: 43.84, payout: 0, shortfall: 40.84 });
    expect(advisoryFeeEstimate(1000, 0.005, 195.89, 2)).toEqual({ fee: 195.9, payout: 804.1, shortfall: 0 });
    expect(advisoryFeeEstimate(300.004, 0, 0, 2)).toEqual({ fee: 0, payout: 300, shortfall: 0 });
  });

  it("shows the fee taken first and the payout after it for G, and sends no waiveAdvisoryFee (FA30, FA32)", async () => {
    const { requests } = renderFees(adviser(), routes, closePath, serve(g));

    expect(await screen.findByText("Advisory fee, taken first", { selector: "dt" })).toBeInTheDocument();
    expect(detail("Advisory fee, taken first")).toHaveTextContent("about 93.08 NZD");
    expect(detail("Advisory fee, taken first")).toHaveTextContent("unpaid 0.00 NZD, accrued and not billed yet 93.08 NZD");
    expect(detail("To pay out")).toHaveTextContent("about 199,742.54 NZD");
    expect(screen.getByText(feeSentence)).toBeInTheDocument();
    expect(screen.queryByLabelText(waiveLabel)).not.toBeInTheDocument();

    await chooseOption("To", "ANZ J Smith ****8900");
    await review();
    expect(
      await screen.findByText(
        "Pay about 199,742.54 NZD to ANZ J Smith ****8900, after an advisory fee of about 93.08 NZD, and close the account when the bank has paid. A firm administrator must approve the payment. Until then the account accepts no new activity.",
      ),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));
    expect(await sent(requests)).toEqual({ nominatedBankAccountId: "payee-1", memo: "Moving away" });
  });

  it("is as before when the account owes and has accrued nothing (FA30)", async () => {
    renderFees(adviser(), routes, closePath, serve(custodialAccount({ cashBalance: 300, availableCash: 300, unpaidAdvisoryFee: 0, accruedAdvisoryFee: 0 })));

    expect(await screen.findByText("To pay out", { selector: "dt" })).toBeInTheDocument();
    expect(detail("To pay out")).toHaveTextContent("300.00 NZD");
    expect(detail("To pay out")).not.toHaveTextContent("about");
    expect(screen.queryByText("Advisory fee, taken first")).not.toBeInTheDocument();
    expect(screen.queryByText(feeSentence)).not.toBeInTheDocument();
  });

  it("with a shortfall gives a TenantAdmin the waive box, not ticked, and the two review sentences; Confirm sends it ticked (FA31, FA32)", async () => {
    const { requests } = renderFees(feeUser(), routes, closePath, serve(h));

    expect(await screen.findByText(shortfallSentence)).toBeInTheDocument();
    expect(detail("Advisory fee, taken first")).toHaveTextContent("about 43.84 NZD");
    expect(screen.queryByLabelText("To")).not.toBeInTheDocument();
    const box = screen.getByRole("checkbox", { name: waiveLabel });
    expect(box).not.toBeChecked();

    await review();
    expect(
      await screen.findByText(
        "Close the account now. The cash may not cover the advisory fee; the request is then refused and nothing is written.",
      ),
    ).toBeInTheDocument();
    fireEvent.click(box);
    expect(screen.queryByRole("button", { name: "Confirm" })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Review" }));
    expect(
      await screen.findByText(
        "Close the account now. The advisory fee takes the cash, and about 40.84 NZD of it is waived: the firm gives it up. A waiver cannot be undone.",
      ),
    ).toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));
    expect(await sent(requests)).toEqual({ nominatedBankAccountId: null, memo: "Moving away", waiveAdvisoryFee: true });
  });

  it("never gives an Adviser the waive box, and sends no waiveAdvisoryFee (FA31)", async () => {
    const { requests } = renderFees(adviser(), routes, closePath, serve(h));

    expect(await screen.findByText(shortfallSentence)).toBeInTheDocument();
    expect(screen.queryByRole("checkbox", { name: waiveLabel })).not.toBeInTheDocument();
    await review();
    fireEvent.click(await screen.findByRole("button", { name: "Confirm" }));
    expect(await sent(requests)).toEqual({ nominatedBankAccountId: null, memo: "Moving away" });
  });

  it("offers the waive box after a 400 at AccountId while the estimate is above 0, and says the fee takes the cash (FA31, FA32)", async () => {
    const exact = custodialAccount({ cashBalance: 43.84, availableCash: 43.84, unpaidAdvisoryFee: 0, accruedAdvisoryFee: 43.8370959 });
    renderFees(
      feeUser(),
      routes,
      closePath,
      serve(exact, () => problem(400, { errors: { AccountId: ["The cash does not cover the advisory fee: 0.01 NZD would be left unpaid."] } })),
    );

    await review();
    expect(await screen.findByText("Close the account now. The advisory fee takes the cash.")).toBeInTheDocument();
    expect(screen.queryByRole("checkbox", { name: waiveLabel })).not.toBeInTheDocument();
    fireEvent.click(screen.getByRole("button", { name: "Confirm" }));

    expect(await screen.findByText("The cash does not cover the advisory fee: 0.01 NZD would be left unpaid.")).toBeInTheDocument();
    expect(screen.getByRole("checkbox", { name: waiveLabel })).not.toBeChecked();
  });

  it("shows its sentence on a 403 (FA31)", async () => {
    renderFees(feeUser(), routes, closePath, serve(h, () => problem(403, { title: "Forbidden" })));

    fireEvent.click(await screen.findByRole("checkbox", { name: waiveLabel }));
    await review();
    fireEvent.click(await screen.findByRole("button", { name: "Confirm" }));
    expect(await screen.findByText("Only a firm administrator can waive an advisory fee.")).toBeInTheDocument();
  });

  it("shows the To select after a 400 at NominatedBankAccountId when the estimate has no payout (FA32)", async () => {
    const exact = custodialAccount({ cashBalance: 43.84, availableCash: 43.84, unpaidAdvisoryFee: 0, accruedAdvisoryFee: 43.8370959 });
    const { requests } = renderFees(
      adviser(),
      routes,
      closePath,
      serve(exact, () => problem(400, { errors: { NominatedBankAccountId: ["The account has 0.01 NZD to pay out. Choose a verified bank account."] } })),
    );

    await review();
    expect(screen.queryByLabelText("To")).not.toBeInTheDocument();
    fireEvent.click(await screen.findByRole("button", { name: "Confirm" }));

    expect(await screen.findByText("The account has 0.01 NZD to pay out. Choose a verified bank account.")).toBeInTheDocument();
    expect(await screen.findByLabelText("To")).toBeInTheDocument();
    await waitFor(() => expect(requestsTo(requests, "GET", "/nominated-bank-accounts").length).toBeGreaterThan(0));
  });
});
