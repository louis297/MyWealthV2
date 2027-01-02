import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import {
  activeBankAccount, attributedFund, attributedReads, bankLine, closedBankAccount, dueQuarter, dueSummary, fundBankAccounts, heldQuarter,
  nothingToPay, partQuarter, quarter, quarterCall, quarterId, quartersCall, readyQuarter, refundQuarter, renderTax, T,
} from "@/test/fundTax";
import { F, noContent, page, queriesTo, requestsOf, sentTo, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const quarterPath = `${T}/quarters/${quarterId}`;
const path = `${quarterPath}/record-payment`;
const paymentsCall = `${F}/tax-payments`;
const linesCall = "/statement-lines";

/** The lines of each bank account, by its id. */
const linesOf = (byAccount: Record<string, unknown[]>) => (request: Request) =>
  page(byAccount[new URL(request.url).searchParams.get("fundBankAccountId") ?? ""] ?? []);
const render = (answers: Record<string, unknown> = {}, at = path, me = feeUser()) =>
  renderTax(at, {
    ...attributedReads, [F]: attributedFund({ bankAccounts: fundBankAccounts }), [quarterCall]: dueQuarter(), [`${quarterCall}/lines`]: page([]),
    [quartersCall]: page([dueSummary()]),
    [linesCall]: linesOf({ [activeBankAccount.id]: [bankLine()] }), ...answers,
  }, me);
const table = () => screen.findByRole("table", { name: "Lines of the bank" });
const record = () => screen.getByRole("button", { name: "Record" });
const toThePage = (router: { state: { location: { pathname: string } } }) => waitFor(() => expect(router.state.location.pathname).toBe(quarterPath));

const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const settle = (quarterName = "Quarter 3 of tax year 2028") => screen.getByLabelText(`Settle of ${quarterName}`);
const fourth = "Quarter 4 of tax year 2028";
/** Another quarter of the fund whose payment waits, in the list. */
const other = (overrides: Record<string, unknown> = {}) => dueSummary({ id: "q-4", quarter: 4, taxPayable: 389.9, outstanding: 389.9, rowVersion: "AAAS", ...overrides });
const chooseLine = async (reference: string) => fireEvent.click(await screen.findByRole("radio", { name: new RegExp(`, ${reference}$`) }));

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
      await screen.findByText(/^No unmatched line|^Choose the line/);
      expect(queriesTo(requests, linesCall)).toEqual(
        [activeBankAccount, closedBankAccount].map(({ id }) => ({ status: "Unmatched", fundBankAccountId: id, direction, pageSize: "100" })),
      );
      expect(queriesTo(requests, quartersCall)).toEqual([{ open: "true", pageSize: "100" }]);
    });

  it("are the debit lines that nobody recognised, for a payment", async () => {
    render({
      [linesCall]: linesOf({
        [activeBankAccount.id]: [bankLine({ id: "s-9", reference: "Other", unmatchedReason: "PaymentMismatch" }), bankLine()],
        [closedBankAccount.id]: [
          bankLine({ id: "s-2", amount: 121.8, fundBankAccountId: closedBankAccount.id, payerName: null, reference: null, valueDate: "2028-01-19" }),
        ],
      }),
    });

    const lines = await table();
    expect(tableRows(lines)).toEqual([
      ["Choose", "Value date", "Amount", "Reference", "Other party", "Bank account"],
      ["", "2028-01-20", "120.53 NZDThe same amount", "PIE Q3", "Inland Revenue", "SIM-FUND-NZD"],
      ["", "2028-01-19", "121.80 NZD", "—", "—", "SIM-FUND-OLD"],
    ]);
    expect(numericColumns(lines)).toEqual(numericOnly(["Amount"]));
    expect(screen.getByText("Quarter 3 of tax year 2028: 120.53 NZD to record, from the fund to Inland Revenue.")).toBeInTheDocument();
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
    expect(screen.getByText("Quarter 3 of tax year 2028: 42.00 NZD to record, from Inland Revenue to the fund.")).toBeInTheDocument();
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

  it("are the credit lines once the amounts net to a refund", async () => {
    const { requests } = render({
      [quartersCall]: page([dueSummary(), other({ taxPayable: -500, outstanding: 500 })]),
      [linesCall]: (request: Request) => (new URL(request.url).searchParams.get("direction") === "Credit"
        ? linesOf({ [activeBankAccount.id]: [bankLine({ id: "s-6", direction: "Credit", amount: 379.47, unmatchedReason: "UnknownReference", reference: "Net" })] })(request)
        : page([])),
    });

    fireEvent.click(await screen.findByRole("checkbox", { name: fourth }));
    expect(tableRows(await table()).slice(1)).toEqual([["", "2028-01-20", "379.47 NZDThe same amount", "Net", "Inland Revenue", "SIM-FUND-NZD"]]);
    expect(queriesTo(requests, linesCall).map(({ direction }) => direction)).toEqual(["Debit", "Debit", "Credit", "Credit"]);
  });
});

describe("The line and the quarters a person may choose (adviser-portal-fund-tax FT18)", () => {
  it("are every line, one of the same amount first", async () => {
    render({ [linesCall]: linesOf({ [activeBankAccount.id]: [bankLine({ id: "s-7", amount: 121.8, reference: "Late" }), bankLine()] }) });

    const lines = await table();
    expect(tableRows(lines).slice(1).map((row) => [row[2], row[3]])).toEqual([["120.53 NZDThe same amount", "PIE Q3"], ["121.80 NZD", "Late"]]);
    expect(within(lines).getAllByRole("radio")).toHaveLength(2);
    expect(record()).toBeDisabled();
    expect(screen.queryByText(/^A transfer of/)).not.toBeInTheDocument();

    await chooseLine("Late");
    expect(record()).toBeEnabled();
    expect(screen.getByText(
      "A transfer of 121.80 NZD is posted on the fund's account and the line is matched to the quarters it settles. What is settled is no longer owed in the fund's net asset value from the day it is booked. This is not undone here: a wrong record is corrected by an adjustment, which takes two people.",
    )).toBeInTheDocument();
  });

  it("is none with no line to list, and there is no Record", async () => {
    render({ [linesCall]: page([]) });

    const words = await screen.findByText(
      /^No unmatched line that can be this payment is on a bank account of this fund\. A line arrives with the statement of the bank\./,
    );
    expect(within(words).getByRole("link", { name: "Bank receipts" })).toHaveAttribute("href", "/statement-lines");
    expect(screen.queryByRole("button", { name: "Record" })).not.toBeInTheDocument();
  });

  it("is a refund in the words of a refund", async () => {
    render({ [quarterCall]: refundQuarter(), [linesCall]: page([]) });

    expect(await screen.findByText(/^No unmatched line that can be this refund is on a bank account of this fund\./)).toBeInTheDocument();
  });

  it("settles what the line paid when it is of less than the quarter, until a person types an amount", async () => {
    render({
      [linesCall]: linesOf({
        [activeBankAccount.id]: [bankLine({ id: "s-7", amount: 100, reference: "Part" }), bankLine({ id: "s-8", amount: 119.53, reference: "Rounded" }), bankLine()],
      }),
    });

    await table();
    expect(settle()).toHaveValue("120.53");
    await chooseLine("Part");
    expect(settle()).toHaveValue("100");
    expect(screen.queryByLabelText("Reason for the difference")).not.toBeInTheDocument();

    await chooseLine("Rounded");
    expect(settle()).toHaveValue("120.53");

    type("Settle of Quarter 3 of tax year 2028", "90");
    await chooseLine("Part");
    expect(settle()).toHaveValue("90");
  });

  it("starts from what is outstanding of a quarter that is settled in part", async () => {
    render({ [quarterCall]: partQuarter(), [quartersCall]: page([dueSummary({ outstanding: 20.53 })]) });

    await table();
    expect(screen.getByText("Quarter 3 of tax year 2028: 20.53 NZD to record, from the fund to Inland Revenue.")).toBeInTheDocument();
    expect(settle()).toHaveValue("20.53");
  });

  it("are the other quarters whose payment waits, each with its amount, and only this one alone", async () => {
    render({
      [quartersCall]: page([
        dueSummary({ id: "q-5", taxYear: 2029, quarter: 1, status: "Held", paymentStatus: "None", taxPayable: null, outstanding: null }), other(), dueSummary(),
        other({ id: "q-2", quarter: 2, taxPayable: -51.87, outstanding: 51.87 }),
      ]),
    });

    const quarters = await screen.findByRole("table", { name: "Quarters to settle" });
    await within(quarters).findByText(fourth);
    expect(tableRows(quarters)).toEqual([
      ["Choose", "Quarter", "Outstanding", "Settle"],
      ["", "Quarter 3 of tax year 2028", "120.53 NZDfrom the fund to Inland Revenue", ""],
      ["", fourth, "389.90 NZDfrom the fund to Inland Revenue", ""],
      ["", "Quarter 2 of tax year 2028", "51.87 NZDfrom Inland Revenue to the fund", ""],
    ]);
    const [own, ...others] = within(quarters).getAllByRole("checkbox");
    expect(own).toBeChecked();
    expect(own).toBeDisabled();
    expect(others.map((tick) => (tick as HTMLInputElement).checked)).toEqual([false, false]);
    expect(within(quarters).getAllByRole("textbox")).toHaveLength(1);

    fireEvent.click(others[0]);
    expect(settle(fourth)).toHaveValue("389.9");
  });

  it("has no tick with this quarter alone", async () => {
    render();

    await table();
    expect(screen.queryByRole("checkbox")).not.toBeInTheDocument();
    expect(settle()).toBeInTheDocument();
  });
});

describe("The difference (adviser-portal-fund-tax FT19)", () => {
  const sentence = "The line is 121.80 NZD and these amounts net to 120.53 NZD, a difference of 1.27 NZD. It changes the fund's net asset value on the day it is booked.";

  it("asks for a reason, and is sent with it", async () => {
    const { requests, router } = render({
      [linesCall]: linesOf({ [activeBankAccount.id]: [bankLine({ amount: 121.8 })] }), [`POST ${paymentsCall}`]: () => noContent(),
    });

    await table();
    expect(screen.queryByLabelText("Reason for the difference")).not.toBeInTheDocument();
    await choose();
    expect(screen.getByText(sentence)).toBeInTheDocument();
    expect(screen.getByText("For example interest, a penalty, or the rounding of a return. A payment settles at most 1.00 NZD more than its line.")).toBeInTheDocument();
    expect((await screen.findByText("Give a reason.")).closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("Reason for the difference"));
    expect(requestsOf(requests, "POST", paymentsCall)).toHaveLength(0);

    type("Reason for the difference", " Interest for paying on 20 February. ");
    fireEvent.click(record());
    await toThePage(router);
    expect(await sentTo(requests, "POST", paymentsCall)).toEqual({
      statementLineId: "s-1", quarters: [{ quarterId, amount: 120.53, rowVersion: "AAAQ" }], differenceReason: "Interest for paying on 20 February.",
    });
  });

  it("is none for a line of the net of two quarters, which are sent each with its rowVersion", async () => {
    const { requests, router } = render({
      [quartersCall]: page([other({ taxPayable: -51.87, outstanding: 51.87 }), dueSummary()]),
      [linesCall]: linesOf({ [activeBankAccount.id]: [bankLine({ amount: 68.66 })] }), [`POST ${paymentsCall}`]: () => noContent(),
    });

    fireEvent.click(await screen.findByRole("checkbox", { name: fourth }));
    expect(await screen.findByText("The same amount")).toBeInTheDocument();
    await choose();
    await toThePage(router);
    expect(await sentTo(requests, "POST", paymentsCall)).toEqual({
      statementLineId: "s-1", quarters: [{ quarterId, amount: 120.53, rowVersion: "AAAQ" }, { quarterId: "q-4", amount: 51.87, rowVersion: "AAAS" }],
    });
  });

  it("is of the size of both for a refund with interest in it", async () => {
    render({
      [quarterCall]: refundQuarter(),
      [linesCall]: linesOf({ [activeBankAccount.id]: [bankLine({ direction: "Credit", amount: 42.34, unmatchedReason: "UnknownReference" })] }),
    });

    fireEvent.click(within(await table()).getByRole("radio"));
    expect(screen.getByText(/^The line is 42\.34 NZD and these amounts net to 42\.00 NZD, a difference of 0\.34 NZD\./)).toBeInTheDocument();
  });
});

describe("Record (adviser-portal-fund-tax FT19)", () => {
  it("sends the line and the quarter, and opens the page of the quarter with the payment recorded", async () => {
    let recorded = false;
    const { requests, router } = render({
      [quarterCall]: () => json(recorded ? quarter() : dueQuarter()),
      [`POST ${paymentsCall}`]: () => {
        recorded = true;
        return noContent();
      },
    });

    await choose();
    await toThePage(router);
    expect(await sentTo(requests, "POST", paymentsCall)).toEqual({ statementLineId: "s-1", quarters: [{ quarterId, amount: 120.53, rowVersion: "AAAQ" }] });
    expect(await screen.findByText(/^120\.53 NZD recorded by Alex Admin, /)).toBeInTheDocument();
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
  });

  it.each(["", "abc", "0", "-5"])("sends nothing with the amount %j", async (amount) => {
    const { requests } = render();

    await table();
    type("Settle of Quarter 3 of tax year 2028", amount);
    await choose();
    expect((await screen.findByText("Enter an amount above 0.")).closest("[data-slot=form-part]")).toContainElement(settle());
    expect(requestsOf(requests, "POST", paymentsCall)).toHaveLength(0);
  });

  it("shows a 400 of the line, of the quarters and of the reason at its place, and another over the button", async () => {
    render({
      [linesCall]: linesOf({ [activeBankAccount.id]: [bankLine({ amount: 121.8 })] }),
      [`POST ${paymentsCall}`]: () => problem(400, {
        errors: { StatementLineId: ["Of the line."], Quarters: ["Of the quarters."], DifferenceReason: ["Of the reason."], "": ["The fund has no open account in NZD."] },
      }),
    });

    fireEvent.click(within(await table()).getByRole("radio"));
    type("Reason for the difference", "Interest.");
    fireEvent.click(record());
    const partOf = async (words: string) => (await screen.findByText(words)).closest("[data-slot=form-part]");
    expect(await partOf("Of the line.")).toContainElement(await table());
    expect(await partOf("Of the quarters.")).toContainElement(screen.getByRole("table", { name: "Quarters to settle" }));
    expect(await partOf("Of the reason.")).toContainElement(screen.getByLabelText("Reason for the difference"));
    expect(await partOf("The fund has no open account in NZD.")).toBeNull();
  });

  it("says that a line was not found, and reads the lines again", async () => {
    const { requests } = render({ [`POST ${paymentsCall}`]: () => problem(404, {}) });

    await choose();
    expect(await screen.findByText("The line was not found.")).toBeInTheDocument();
    await waitFor(() => expect(requestsOf(requests, "GET", linesCall)).toHaveLength(4));
  });

  it("reads the quarters again after a 409 and sends the new rowVersion", async () => {
    let read = 0;
    const { requests } = render({
      [quarterCall]: () => json(dueQuarter({ rowVersion: read++ === 0 ? "AAAQ" : "AAAR" })),
      [`POST ${paymentsCall}`]: () => problem(409, { code: "stale_row_version" }),
    });

    await choose();
    expect(await screen.findByText("Another person changed a quarter. They are below as they are now.")).toBeInTheDocument();
    await waitFor(() => expect(requestsOf(requests, "GET", quarterCall)).toHaveLength(2));
    await waitFor(() => expect(requestsOf(requests, "GET", quartersCall)).toHaveLength(2));
    fireEvent.click(record());
    await waitFor(() => expect(requestsOf(requests, "POST", paymentsCall)).toHaveLength(2));
    expect(JSON.parse(await requestsOf(requests, "POST", paymentsCall)[1].clone().text())).toEqual({
      statementLineId: "s-1", quarters: [{ quarterId, amount: 120.53, rowVersion: "AAAR" }],
    });
  });

  it("goes to the page of the quarter when another person recorded the payment first", async () => {
    let read = 0;
    const { router } = render({
      [quarterCall]: () => json(read++ === 0 ? dueQuarter() : quarter()),
      [`POST ${paymentsCall}`]: () => problem(409, { code: "stale_row_version" }),
    });

    await choose();
    await toThePage(router);
  });
});
