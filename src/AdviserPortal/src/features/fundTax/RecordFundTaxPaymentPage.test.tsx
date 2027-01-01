import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import {
  activeBankAccount, attributedFund, attributedReads, bankLine, closedBankAccount, dueQuarter, fundBankAccounts, heldQuarter, nothingToPay, quarter, quarterCall,
  quarterId, readyQuarter, refundQuarter, renderTax, T,
} from "@/test/fundTax";
import { F, noContent, page, queriesTo, requestsOf, sentTo, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const quarterPath = `${T}/quarters/${quarterId}`;
const path = `${quarterPath}/record-payment`;
const recordCall = `${quarterCall}/record-payment`;
const linesCall = "/statement-lines";

/** The lines of each bank account, by its id. */
const linesOf = (byAccount: Record<string, unknown[]>) => (request: Request) =>
  page(byAccount[new URL(request.url).searchParams.get("fundBankAccountId") ?? ""] ?? []);
const render = (answers: Record<string, unknown> = {}, at = path, me = feeUser()) =>
  renderTax(at, {
    ...attributedReads, [F]: attributedFund({ bankAccounts: fundBankAccounts }), [quarterCall]: dueQuarter(), [`${quarterCall}/lines`]: page([]),
    [linesCall]: linesOf({ [activeBankAccount.id]: [bankLine()] }), ...answers,
  }, me);
const table = () => screen.findByRole("table", { name: "Lines of the bank" });
const record = () => screen.getByRole("button", { name: "Record" });
const toThePage = (router: { state: { location: { pathname: string } } }) => waitFor(() => expect(router.state.location.pathname).toBe(quarterPath));

async function choose() {
  fireEvent.click(within(await table()).getByRole("radio"));
  fireEvent.click(record());
}

describe("Record the payment of a quarter, its button (adviser-portal-fund-tax FT16)", () => {
  it.each([["to Inland Revenue", dueQuarter()], ["from Inland Revenue", refundQuarter()]])("opens the form for a payment %s", async (_case, item) => {
    render({ [quarterCall]: item }, quarterPath);

    expect(await screen.findByRole("link", { name: "Record the payment" })).toHaveAttribute("href", path);
  });

  it.each([
    ["a payment that is recorded", quarter(), feeUser()],
    ["a quarter with nothing to pay", nothingToPay(), feeUser()],
    ["a ready quarter", readyQuarter(), feeUser()],
    ["a ComplianceOfficer, whose read names it too", dueQuarter(), officer()],
  ])("is not shown for %s", async (_case, item, me) => {
    render({ [quarterCall]: item }, quarterPath, me);

    await screen.findByRole("heading", { level: 2, name: "Payment" });
    expect(screen.queryByRole("link", { name: "Record the payment" })).not.toBeInTheDocument();
  });

  it.each([["recorded", quarter()], ["held", heldQuarter()], ["with nothing to pay", nothingToPay()]])(
    "goes back to the page of a quarter that is %s, with no call for a line", async (_case, item) => {
      const { requests, router } = render({ [quarterCall]: item });

      await toThePage(router);
      expect(requestsOf(requests, "GET", linesCall)).toHaveLength(0);
    });

  it("says that a quarter was not found", async () => {
    render({ [quarterCall]: () => problem(404, {}) });

    expect(await screen.findByText("This quarter was not found.")).toBeInTheDocument();
  });
});

describe("The lines the form lists (adviser-portal-fund-tax FT17)", () => {
  it.each([["a payment", "Debit", dueQuarter()], ["a refund", "Credit", refundQuarter()]])(
    "are read for %s with one call for each bank account in the currency of the quarter, active or not", async (_case, direction, item) => {
      const { requests } = render({ [quarterCall]: item });

      await waitFor(() => expect(requestsOf(requests, "GET", linesCall)).toHaveLength(2));
      await screen.findByText(/unmatched line of|Choose the line/);
      expect(queriesTo(requests, linesCall)).toEqual(
        [activeBankAccount, closedBankAccount].map(({ id }) => ({ status: "Unmatched", fundBankAccountId: id, direction, pageSize: "100" })),
      );
    });

  it("are the debit lines that nobody recognised, for a payment", async () => {
    render({
      [linesCall]: linesOf({
        [activeBankAccount.id]: [bankLine({ id: "s-9", reference: "Other", unmatchedReason: "PaymentMismatch" }), bankLine()],
        [closedBankAccount.id]: [bankLine({ id: "s-2", fundBankAccountId: closedBankAccount.id, payerName: null, reference: null, valueDate: "2028-01-19" })],
      }),
    });

    const lines = await table();
    expect(tableRows(lines)).toEqual([
      ["Choose", "Value date", "Amount", "Reference", "Other party", "Bank account"],
      ["", "2028-01-20", "120.53 NZD", "PIE Q3", "Inland Revenue", "SIM-FUND-NZD"],
      ["", "2028-01-19", "120.53 NZD", "—", "—", "SIM-FUND-OLD"],
    ]);
    expect(numericColumns(lines)).toEqual(numericOnly(["Amount"]));
    expect(screen.getByText("Quarter 3 of tax year 2028: 120.53 NZD, from the fund to Inland Revenue.")).toBeInTheDocument();
    expect(screen.getByText("Choose the line of the fund's bank account that paid it.")).toBeInTheDocument();
  });

  it("are the transfers in that return no line, for a refund", async () => {
    const credit = { direction: "Credit", amount: 42, unmatchedReason: "UnknownReference" };
    render({
      [quarterCall]: refundQuarter(),
      [linesCall]: linesOf({
        [activeBankAccount.id]: [
          bankLine({ ...credit, id: "s-3", reference: "Refund" }), bankLine({ ...credit, id: "s-4", reference: "Interest", kind: "Interest" }),
          bankLine({ ...credit, id: "s-5", reference: "Return", relatedLineId: "s-0" }),
        ],
      }),
    });

    expect(tableRows(await table()).slice(1).map((row) => row[3])).toEqual(["Refund"]);
    expect(screen.getByText("Quarter 3 of tax year 2028: 42.00 NZD, from Inland Revenue to the fund.")).toBeInTheDocument();
    expect(screen.getByText("Choose the line of the fund's bank account that brought the refund.")).toBeInTheDocument();
  });

  it("are not all of them when a call gave 100", async () => {
    const many = Array.from({ length: 100 }, (_, index) => bankLine({ id: `s-${index}`, amount: index + 200 }));
    render({ [linesCall]: linesOf({ [activeBankAccount.id]: many }) });

    expect(await screen.findByText("Only the first 100 unmatched lines of each bank account are shown.")).toBeInTheDocument();
  });

  it("say nothing of 100 for fewer, and that they could not be read", async () => {
    render({ [linesCall]: () => problem(500, {}) });

    expect(await screen.findByText("The lines of the bank could not be read.")).toBeInTheDocument();
    expect(screen.queryByText(/first 100/)).not.toBeInTheDocument();
  });
});

describe("The line a person may choose (adviser-portal-fund-tax FT18)", () => {
  it("is one of the amount of the quarter, and comes first", async () => {
    render({ [linesCall]: linesOf({ [activeBankAccount.id]: [bankLine({ id: "s-7", amount: 120.5, reference: "Rent" }), bankLine()] }) });

    const lines = await table();
    expect(tableRows(lines).slice(1).map((row) => [row[0], row[3]])).toEqual([["", "PIE Q3"], ["Another amount", "Rent"]]);
    expect(within(lines).getAllByRole("radio")).toHaveLength(1);
    expect(screen.queryByText(/^Only the first 100/)).not.toBeInTheDocument();
    expect(record()).toBeDisabled();
    expect(screen.getByText(
      "A transfer of 120.53 NZD is posted on the fund's account, the line is matched to this quarter, and the amount leaves the fund's net asset value from the day it is booked. This is not undone here: a wrong record is corrected by an adjustment, which takes two people.",
    )).toBeInTheDocument();
  });

  it.each([["no line at all", []], ["a line of another amount only", [bankLine({ amount: 99 })]]])("is none with %s, and there is no Record", async (_case, lines) => {
    render({ [linesCall]: linesOf({ [activeBankAccount.id]: lines }) });

    const words = await screen.findByText(
      /^No unmatched line of 120\.53 NZD is on a bank account of this fund\. A line arrives with the statement of the bank\. One payment for two quarters cannot be recorded\./,
    );
    expect(within(words).getByRole("link", { name: "Bank receipts" })).toHaveAttribute("href", "/statement-lines");
    expect(screen.queryByRole("button", { name: "Record" })).not.toBeInTheDocument();
    expect(screen.queryAllByText("Another amount")).toHaveLength(lines.length);
  });
});

describe("Record (adviser-portal-fund-tax FT19)", () => {
  it("sends the line and the rowVersion, and opens the page of the quarter with the payment recorded", async () => {
    let recorded = false;
    const { requests, router } = render({
      [quarterCall]: () => json(recorded ? quarter() : dueQuarter()),
      [`POST ${recordCall}`]: () => {
        recorded = true;
        return noContent();
      },
    });

    await choose();
    await toThePage(router);
    expect(await sentTo(requests, "POST", recordCall)).toEqual({ statementLineId: "s-1", rowVersion: "AAAQ" });
    expect(await screen.findByText(/^120\.53 NZD, from the fund to Inland Revenue\. Recorded by Alex Admin, /)).toBeInTheDocument();
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
  });

  it("shows a 400 of the line at the table, and another over the button", async () => {
    const refused = "The line is 120.53 NZD and the tax of this quarter is 120.54 NZD.";
    render({ [`POST ${recordCall}`]: () => problem(400, { errors: { StatementLineId: [refused], "": ["The fund has no open account in NZD."] } }) });

    await choose();
    const words = await screen.findByText(refused);
    expect(words.closest("[data-slot=form-part]")).toContainElement(await table());
    expect(screen.getByText("The fund has no open account in NZD.").closest("[data-slot=form-part]")).toBeNull();
  });

  it("says that a line was not found, and reads the lines again", async () => {
    const { requests } = render({ [`POST ${recordCall}`]: () => problem(404, {}) });

    await choose();
    expect(await screen.findByText("The line was not found.")).toBeInTheDocument();
    await waitFor(() => expect(requestsOf(requests, "GET", linesCall)).toHaveLength(4));
  });

  it("reads the quarter again after a 409 and sends its new rowVersion", async () => {
    let read = 0;
    const { requests } = render({
      [quarterCall]: () => json(dueQuarter({ rowVersion: read++ === 0 ? "AAAQ" : "AAAR" })),
      [`POST ${recordCall}`]: () => problem(409, { code: "stale_row_version" }),
    });

    await choose();
    expect(await screen.findByText("Another person changed this quarter. It is below as it is now.")).toBeInTheDocument();
    await waitFor(() => expect(requestsOf(requests, "GET", quarterCall)).toHaveLength(2));
    fireEvent.click(record());
    await waitFor(() => expect(requestsOf(requests, "POST", recordCall)).toHaveLength(2));
    expect(JSON.parse(await requestsOf(requests, "POST", recordCall)[1].clone().text())).toEqual({ statementLineId: "s-1", rowVersion: "AAAR" });
  });

  it("goes to the page of the quarter when another person recorded the payment first", async () => {
    let read = 0;
    const { router } = render({
      [quarterCall]: () => json(read++ === 0 ? dueQuarter() : quarter()),
      [`POST ${recordCall}`]: () => problem(409, { code: "stale_row_version" }),
    });

    await choose();
    await toThePage(router);
  });
});
