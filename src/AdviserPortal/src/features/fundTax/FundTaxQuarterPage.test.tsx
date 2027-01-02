import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption, optionsOf } from "@/test/chooseOption";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import {
  attributedFund, attributedReads, cancelledLine, dueQuarter, exitedLine, heldQuarter, holderC, holderE, lineNotApplied, nothingToPay, partQuarter,
  paymentRecord, quarter, quarterCall, quarterId, readyQuarter, refundQuarter, release, renderTax, T, taxLine,
} from "@/test/fundTax";
import { F, page, queriesTo, requestsOf, tableRows } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";
import { formatInstant } from "@/shared/time/instant";

const path = `${T}/quarters/${quarterId}`;
const render = (item: unknown, me = feeUser()) => renderTax(path, { ...attributedReads, [quarterCall]: item, [`${quarterCall}/lines`]: page([]) }, me);
const waits = "text-status-attention-foreground";
const section = async (title: string) => (await screen.findByRole("heading", { level: 2, name: title })).closest("section") as HTMLElement;
const figures = (block: HTMLElement) =>
  [...block.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]);
const twoDays =
  "The platform works out the two days from the last day of the quarter: the last day of the month after it, and of the second month after it. It sends no reminder and stops nothing on either day.";

describe("The head of a quarter (adviser-portal-fund-tax FT7)", () => {
  it("names a held quarter, why it is held and each day that is not complete", async () => {
    render(heldQuarter());

    const head = await section("Quarter 3 of tax year 2028");
    expect(head).toHaveTextContent("2027-12-29 to 2027-12-31");
    expect(within(head).getByText("Held")).toHaveClass(waits);
    expect(within(head).getByText(
      "This quarter is held. 2 day(s) of it are not complete, so its lines are worked out from figures that leave something out. Nothing is applied until a person releases it.",
    )).toHaveClass(waits);
    expect(["2027-12-29", "2027-12-30"].map((day) => within(head).getByRole("link", { name: day }).getAttribute("href"))).toEqual(
      [`${T}/attributions/2027-12-29`, `${T}/attributions/2027-12-30`],
    );
    expect(head).not.toHaveTextContent("Released by");
  });

  it("says of a ready quarter when it is applied", async () => {
    render(readyQuarter());

    const head = await section("Quarter 3 of tax year 2028");
    expect(within(head).getByText("Ready to apply")).not.toHaveClass(waits);
    expect(within(head).getByText(
      "This quarter is ready. The valuation run applies it when it next deals a pricing day of the fund; it runs every day at 13:00 UTC.",
    )).toBeInTheDocument();
    expect(head).not.toHaveTextContent("not complete");
  });

  it("says of an applied quarter the pricing day, the unit price and when", async () => {
    render(quarter());

    const head = await section("Quarter 3 of tax year 2028");
    expect(within(head).getByText("Applied")).toBeInTheDocument();
    expect(within(head).getByText(`Applied on the pricing day 2028-01-03, at the unit price 1.0420. ${formatInstant("2028-01-05T13:01:17Z")}.`)).toBeInTheDocument();
  });

  it.each([["Ready to apply", readyQuarter], ["Applied", quarter]])("names on a quarter that is %s its release and the days it was released with", async (status, item) => {
    render(item({ complete: false, incompleteDays: ["2027-12-30"], release }));

    const head = await section("Quarter 3 of tax year 2028");
    expect(within(head).getByText(status)).toBeInTheDocument();
    expect(within(head).getByText(
      `Released by Robin Admin, ${formatInstant("2028-01-03T01:15:00Z")}: The tax adviser has the income of the holding. Released as worked out.`,
    )).toBeInTheDocument();
    expect(within(head).getByRole("link", { name: "2027-12-30" })).toHaveAttribute("href", `${T}/attributions/2027-12-30`);
  });

  it("says that a quarter was not found, with the link to the tab", async () => {
    const { requests } = render(() => problem(404, {}));

    expect(await screen.findByText("This quarter was not found.")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All quarters" })).toHaveAttribute("href", `${T}/quarters`);
    expect(requestsOf(requests, "GET", `${quarterCall}/lines`)).toHaveLength(0);
  });

  it("is not read for a fund with no tax settings", async () => {
    const { requests } = renderTax(path, { [F]: attributedFund({ multiRatePieFrom: null, incomeThrough: null, attributedThrough: null }) });

    expect(await screen.findByText(/^This fund has no tax settings\./)).toBeInTheDocument();
    expect(requestsOf(requests, "GET", quarterCall)).toHaveLength(0);
  });
});

describe("The totals of a quarter (adviser-portal-fund-tax FT8)", () => {
  const workedOut = [
    ["Lines", "5"], ["Income attributed", "4,500.00000000"], ["Tax before credits", "965.38"], ["Foreign tax credits used", "357.65"],
    ["Imputation credits used", "322.00"], ["Worked out", formatInstant("2028-01-02T13:00:53Z")],
  ];

  it.each([["held", heldQuarter], ["ready", readyQuarter], ["applied", quarter]])("are what was worked out, for a quarter that is %s", async (_status, item) => {
    render(item());

    const block = await section("Worked out");
    expect(figures(block)).toEqual(workedOut);
    expect(block).toHaveTextContent(
      "These three sums are over every line as it was worked out, also a line of a unit holder who then left. What the fund owes is the sum of the amounts of the lines, below.",
    );
    expect(screen.getByText("Every amount is in NZD.")).toBeInTheDocument();
  });

  it("are what was done, by outcome, once the quarter is applied", async () => {
    render(quarter());

    expect(figures(await section("Applied"))).toEqual([
      ["Units cancelled for the tax", "1"], ["Units issued for a tax credit", "2"], ["Nothing to cancel or to issue", "0"],
      ["Rate of 0 %: no tax worked out", "1"], ["Left the fund: no tax for the quarter", "1"],
      ["Units cancelled", "165.4511"], ["Units issued", "49.7792"], ["For Inland Revenue", "120.53"],
    ]);
  });

  it.each([["held", heldQuarter], ["ready", readyQuarter]])("have no part Applied for a quarter that is %s", async (_status, item) => {
    render(item());

    await section("Worked out");
    expect(screen.queryByRole("heading", { level: 2, name: "Applied" })).not.toBeInTheDocument();
  });
});

describe("The payment of a quarter (adviser-portal-fund-tax FT9, FT10)", () => {
  it.each([["held", heldQuarter], ["ready", readyQuarter]])("is not known for a quarter that is %s", async (_status, item) => {
    render(item());

    const block = await section("Payment");
    expect(block).toHaveTextContent("What the fund owes is known when the quarter is applied.");
    expect(block).not.toHaveTextContent("month after the quarter");
  });

  it("is nothing when the amounts add up to 0", async () => {
    render(nothingToPay());

    const block = await section("Payment");
    expect(block).toHaveTextContent("Nothing to pay: the amounts of the lines add up to 0.");
    expect(block).not.toHaveTextContent("month after the quarter");
  });

  it.each([
    ["to Inland Revenue", dueQuarter,
      "The fund owes Inland Revenue 120.53 NZD. Your firm pays it from the fund's bank account, outside the platform. When the bank's line has arrived, record it here.",
      "Until then the amount is a liability in the fund's net asset value, and that much of the fund's cash is reserved."],
    ["from Inland Revenue", refundQuarter,
      "Inland Revenue owes the fund 42.00 NZD. When the refund has arrived on the fund's bank account, record the bank's line here.",
      "Until then the amount is an asset in the fund's net asset value."],
  ])("waits for a person, %s", async (_direction, item, words, until) => {
    render(item());

    const block = await section("Payment");
    expect(within(block).getByText(words)).toHaveClass(waits);
    expect(within(block).getByText(until)).not.toHaveClass(waits);
  });

  it("is recorded, with the person, the Transaction and, for a TenantAdmin, the bank receipt", async () => {
    render(quarter());

    const block = await section("Payment");
    const at = formatInstant("2028-01-21T02:40:00Z");
    expect(block).toHaveTextContent(`120.53 NZD, from the fund to Inland Revenue. Nothing is left to record since ${at}.`);
    expect(block).toHaveTextContent(`120.53 NZD recorded by Alex Admin, ${at}.`);
    expect(block).not.toHaveTextContent(/a difference of|The same payment|was the tax of the quarter/);
    expect(within(block).getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-1");
    expect(within(block).getByRole("link", { name: "Bank receipt" })).toHaveAttribute("href", "/statement-lines/s-1");
  });

  it("shows what is outstanding of a quarter that is settled in part, its tax and its payment", async () => {
    render(partQuarter());

    const block = await section("Payment");
    expect(within(block).getByText(/^The fund owes Inland Revenue 20\.53 NZD\./)).toHaveClass(waits);
    expect(block).toHaveTextContent("120.53 NZD was the tax of the quarter.");
    expect(block).toHaveTextContent(`100.00 NZD recorded by Alex Admin, ${formatInstant("2028-01-21T02:40:00Z")}.`);
    expect(within(block).getByRole("link", { name: "Record the payment" })).toBeInTheDocument();
  });

  it("names each payment, its difference with the reason, and how many quarters it settled", async () => {
    const records = [
      paymentRecord({ amount: 100, lineAmount: 98.5, difference: -1.5, differenceReason: "Interest of the refund.", quarterCount: 2 }),
      paymentRecord({ id: "p-2", amount: 20.53, statementLineId: "s-2", transactionId: "t-2", lineAmount: 21.8, difference: 1.27, differenceReason: "Interest for paying late.", recordedBy: { id: "u-2", name: "Robin Admin" } }),
    ];
    render(quarter({ payment: { ...quarter().payment, records } }));

    const items = within(await section("Payment")).getAllByRole("listitem");
    expect(items).toHaveLength(2);
    expect(items[0]).toHaveTextContent("100.00 NZD recorded by Alex Admin");
    expect(items[0]).toHaveTextContent("The bank's line was 98.50 NZD, a difference of 1.50 NZD: Interest of the refund.");
    expect(items[0]).toHaveTextContent("The same payment settled 2 quarters.");
    expect(items[1]).toHaveTextContent("20.53 NZD recorded by Robin Admin");
    expect(items[1]).toHaveTextContent("The bank's line was 21.80 NZD, a difference of 1.27 NZD: Interest for paying late.");
    expect(items[1]).not.toHaveTextContent("The same payment");
    expect(items.map((item) => within(item).getAllByRole("link").map((link) => link.getAttribute("href")))).toEqual([
      ["/statement-lines/s-1", "/transactions/t-1"], ["/statement-lines/s-2", "/transactions/t-2"],
    ]);
  });

  it("has no link to the bank receipt for a ComplianceOfficer", async () => {
    render(quarter(), officer());

    const block = await section("Payment");
    expect(within(block).getByRole("link", { name: "Transaction" })).toBeInTheDocument();
    expect(within(block).queryByRole("link", { name: "Bank receipt" })).not.toBeInTheDocument();
  });

  it.each([["not recorded", dueQuarter], ["recorded", quarter]])("names the two days by what they are, for a payment that is %s, with no mark on a day that has passed", async (_case, item) => {
    render(item({ paymentDueOn: "2020-01-31", adjustmentDueOn: "2020-02-29" }));

    const block = await section("Payment");
    const days = within(block).getByText("One month after the quarter: 2020-01-31. Two months after the quarter: 2020-02-29.");
    expect(days).not.toHaveClass(waits);
    expect(days.className).not.toMatch(/destructive|failed/);
    expect(block).toHaveTextContent(twoDays);
  });
});

describe("The lines of a quarter (adviser-portal-fund-tax FT11)", () => {
  const linesCall = `${quarterCall}/lines`;
  const first = { page: "1", pageSize: "20" };
  const open = (lines: unknown, search = "", item: unknown = quarter(), me = feeUser()) =>
    renderTax(`${path}${search}`, { ...attributedReads, [quarterCall]: item, [linesCall]: lines }, me);
  const table = () => screen.findByRole("table", { name: "Lines" });

  it("show each account with its rate, its tax and what was done, in the order of the read", async () => {
    const { requests } = open(page([taxLine(), exitedLine(), cancelledLine()]));

    const lines = await table();
    expect(tableRows(lines)).toEqual([
      ["Customer", "Account", "Attributed", "Rate", "Tax", "Net tax", "Outcome", "For Inland Revenue", ""],
      ["Customer C", "C NZD", "549.00000000", "10.5 %the rate the customer notified", "57.65", "-42.00", "Units issued for a tax credit40.3071 issued", "-42.00", "Working"],
      ["Customer E", "E NZD", "840.00000000", "28 %no rate notified", "235.20", "165.20", "Left the fund: no tax for the quarter", "0.00", "Working"],
      ["Customer C", "C NZD", "615.75000000", "28 %no IRD number held", "172.41", "172.41", "Units cancelled for the tax165.4511 cancelled", "172.40", "Working"],
    ]);
    expect(numericColumns(lines)).toEqual(numericOnly(["Attributed", "Tax", "Net tax", "For Inland Revenue"]));
    expect(within(lines).getByRole("link", { name: "Customer E" })).toHaveAttribute("href", `/customers/${holderE.customerId}`);
    expect(within(lines).getByRole("link", { name: "E NZD" })).toHaveAttribute("href", `/accounts/${holderE.accountId}`);
    expect(queriesTo(requests, linesCall)).toEqual([first]);
  });

  it("say that a line is not applied yet", async () => {
    open(page([taxLine(lineNotApplied)]), "", readyQuarter());

    expect(tableRows(await table())[1]).toEqual(
      ["Customer C", "C NZD", "549.00000000", "10.5 %the rate the customer notified", "57.65", "-42.00", "Not applied yet", "", "Working"],
    );
  });

  it("open and shut the working of a line under its row, with no call", async () => {
    const { requests } = open(page([taxLine(), exitedLine()]));

    const lines = await table();
    const sent = requests.length;
    const button = within(lines).getAllByRole("button", { name: "Working" })[1];
    expect(button).toHaveAttribute("aria-expanded", "false");
    fireEvent.click(button);
    expect(button).toHaveAttribute("aria-expanded", "true");
    expect(within(lines).getByText("Attributed 70.00, used 70.00")).toBeInTheDocument();
    expect(within(lines).queryByText("Attributed 42.00, used 42.00")).not.toBeInTheDocument();
    fireEvent.click(button);
    expect(within(lines).queryByText("Attributed 70.00, used 70.00")).not.toBeInTheDocument();
    expect(requests).toHaveLength(sent);
  });

  it("are filtered by outcome and by basis, in the address, and go back to the first page", async () => {
    const { requests, router } = open(page([taxLine()], 60), "?page=2");

    await table();
    expect(await optionsOf("Outcome")).toEqual([
      "All", "Units cancelled for the tax", "Units issued for a tax credit", "Nothing to cancel or to issue", "Rate of 0 %: no tax worked out",
      "Left the fund: no tax for the quarter",
    ]);
    fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
    await chooseOption("Outcome", "Units issued for a tax credit");
    await chooseOption("Basis of the rate", "The rate the customer notified");
    const asked = { outcome: "UnitsIssued", basis: "Notified" };
    await waitFor(() => expect(queriesTo(requests, linesCall).at(-1)).toEqual({ ...asked, ...first }));
    expect(Object.fromEntries(new URLSearchParams(router.state.location.search))).toEqual(asked);
  });

  it("go through their pages", async () => {
    const { requests } = open(page([taxLine()], 41));

    await table();
    fireEvent.click(screen.getByRole("button", { name: "Next" }));
    await waitFor(() => expect(queriesTo(requests, linesCall)).toEqual([first, { page: "2", pageSize: "20" }]));
  });

  it.each([
    ["Outcome", "outcome=Late", { Outcome: ["Outcome must be one or more of UnitsCancelled, comma-separated."] }],
    ["Basis of the rate", "basis=Late", { Basis: ["Basis must be one or more of Notified, comma-separated."] }],
  ])("show a 400 at the filter %s", async (label, search, errors) => {
    open(() => problem(400, { errors }), `?${search}`);

    const words = await screen.findByText(Object.values(errors)[0][0]);
    expect(words.closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText(label));
  });

  it.each([
    ["", "No account was attributed income in this quarter."],
    ["?outcome=Exited", "No line matches these filters."],
    [`?accountId=${holderC.accountId}`, "This account has no line in this quarter."],
  ])("say with the address %s that there is none", async (search, words) => {
    open(page([]), search);

    expect(await screen.findByText(words)).toBeInTheDocument();
  });

  it("are filtered by a count of the part Applied (adviser-portal-fund-tax FT8)", async () => {
    const { requests } = open(page([taxLine()]));

    const block = await section("Applied");
    fireEvent.click(within(block).getByRole("link", { name: "2" }));
    await waitFor(() => expect(queriesTo(requests, linesCall).at(-1)).toEqual({ outcome: "UnitsIssued", ...first }));
    expect(within(block).getAllByRole("link").map((link) => link.getAttribute("href"))).toEqual(
      ["UnitsCancelled", "UnitsIssued", "NothingToAdjust", "ZeroRated", "Exited"].map((outcome) => `${path}?outcome=${outcome}`),
    );
  });
});

describe("One tax line, the address of a quarter with accountId (adviser-portal-fund-tax FT13)", () => {
  const linesCall = `${quarterCall}/lines`;

  it("shows that line with its working open, and All lines drops it", async () => {
    const { requests, router } = renderTax(`${path}?accountId=${holderC.accountId}`, { ...attributedReads, [quarterCall]: quarter(), [linesCall]: page([taxLine()]) });

    const lines = await screen.findByRole("table", { name: "Lines" });
    expect(queriesTo(requests, linesCall)).toEqual([{ accountId: holderC.accountId, page: "1", pageSize: "20" }]);
    expect(within(lines).getByRole("button", { name: "Working" })).toHaveAttribute("aria-expanded", "true");
    expect(within(lines).getByText("Attributed 42.00, used 42.00")).toBeInTheDocument();
    expect(screen.getByText(/^Only one account\./)).toBeInTheDocument();

    fireEvent.click(screen.getByRole("link", { name: "All lines" }));
    await waitFor(() => expect(queriesTo(requests, linesCall).at(-1)).toEqual({ page: "1", pageSize: "20" }));
    expect(router.state.location.search).toBe("");
    await waitFor(() => expect(screen.getByRole("button", { name: "Working" })).toHaveAttribute("aria-expanded", "false"));
  });

  it("links to the days of the quarter for that account, for both roles", async () => {
    renderTax(`${path}?accountId=${holderC.accountId}`, { ...attributedReads, [quarterCall]: quarter(), [linesCall]: page([taxLine()]) }, officer());

    expect(await screen.findByRole("link", { name: "Days of this quarter" })).toHaveAttribute(
      "href", `${T}/attributions?from=2027-12-29&to=2027-12-31&accountId=${holderC.accountId}`,
    );
  });
});
