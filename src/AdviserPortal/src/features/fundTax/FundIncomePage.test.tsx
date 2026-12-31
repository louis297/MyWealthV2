import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import {
  dividendLine, firstDay, holdingLine, incomeCall, incompleteDay, interestLine, lossDay, managementFeeLine, renderTax, settingsCall, T, taxedFund, taxSettings,
} from "@/test/fundTax";
import { F, fundAccountId, otherFundAccountId, requestsOf } from "@/test/managedFunds";
import { numericColumns, numericOnly } from "@/test/numeric";

const path = (date: string) => `${T}/income/${date}`;
const call = (date: string) => `${incomeCall}/${date}`;
const head = async (date: string) =>
  (await screen.findByRole("heading", { level: 2, name: `Fund income of ${date}` })).closest("section") as HTMLElement;

/** Each label of the head with the figure and the note under it. */
function figures(root: HTMLElement) {
  const labels = ["Assessable income", "Deductions", "Taxable amount", "Not income", "Imputation credits", "Foreign tax credits"];
  return Object.fromEntries(
    labels.map((label) => [label, [...(within(root).getByText(label).parentElement as HTMLElement).children].slice(1).map((part) => part.textContent)]),
  );
}

describe("The head of the income of a day (adviser-portal-fund-income FI21)", () => {
  it("shows the six figures, the tax year with its days, when it was worked out and its links", async () => {
    const { requests } = renderTax(path("2027-10-01"), { [call("2027-10-01")]: firstDay() });

    const root = await head("2027-10-01");
    expect(figures(root)).toEqual({
      "Assessable income": ["4,215.63196721"],
      Deductions: ["50.09786301"],
      "Taxable amount": ["4,165.53410420"],
      "Not income": ["0.00000000"],
      "Imputation credits": ["1,050.00"],
      "Foreign tax credits": ["0.00"],
    });
    expect(root).toHaveTextContent("Tax year 2028, of 366 days.");
    expect(root).toHaveTextContent("Worked out 2027-10-04 02:00.");
    expect(within(root).getByRole("link", { name: "Fund valuation of this day" })).toHaveAttribute("href", `${F}/valuations/2027-10-01`);
    expect(within(root).getByRole("link", { name: "All days" })).toHaveAttribute("href", `${T}/income`);
    expect(root).not.toHaveTextContent("Tax loss of the day");
    expect(root).not.toHaveTextContent("This day is not complete");
    expect(requestsOf(requests, "GET", call("2027-10-01"))).toHaveLength(1);
    expect(requestsOf(requests, "GET", incomeCall)).toHaveLength(0);
  });

  it("says under a taxable amount below 0 that the day has a tax loss", async () => {
    renderTax(path("2027-10-06"), { [call("2027-10-06")]: lossDay() });

    const root = await head("2027-10-06");
    expect(figures(root)).toMatchObject({
      "Taxable amount": ["-16.08432518", "Tax loss of the day"],
      "Not income": ["2,361.60000000"],
      "Foreign tax credits": ["354.24"],
    });
  });

  it.each([
    ["2027-10-01", null, "2027-10-02"],
    ["2027-10-06", "2027-10-05", "2027-10-07"],
    ["2027-10-07", "2027-10-06", null],
  ])("opens the neighbouring days of %s that have an income", async (date, before, after) => {
    renderTax(path(date), { [call(date)]: firstDay({ date }) });

    const root = await head(date);
    const to = (name: string) => within(root).queryByRole("link", { name })?.getAttribute("href") ?? null;
    expect([to("Day before"), to("Day after")]).toEqual([before && path(before), after && path(after)]);
  });
});

describe("A day that is not complete or has no income (adviser-portal-fund-income FI20, FI22)", () => {
  it("says how many lines could not be worked out, in the tone of something that waits", async () => {
    renderTax(path("2027-10-01"), { [call("2027-10-01")]: firstDay({ complete: false, incompleteLines: 2 }) });

    expect(within(await head("2027-10-01")).getByText(
      "This day is not complete: 2 line(s) could not be worked out. The totals leave out those lines and their credits, so they are not the income of the fund. The day is not worked out again.",
    )).toHaveClass("text-status-attention-foreground");
  });

  it.each([["2027-10-09", 404], ["yesterday", 400]])("says of %s, which answers %i, that no income is worked out", async (date, status) => {
    renderTax(path(date), { [call(date)]: () => problem(status, { errors: { Date: ["Date must be a date in the format yyyy-MM-dd."] } }) });

    const root = await head(date);
    expect(root).toHaveTextContent("No income is worked out for this day.");
    expect(within(root).getByRole("link", { name: "All days" })).toHaveAttribute("href", `${T}/income`);
    expect(root).not.toHaveTextContent("Date must be");
  });

  it("says that the income could not be read", async () => {
    renderTax(path("2027-10-01"), { [call("2027-10-01")]: () => problem(500, {}) });

    expect(await screen.findByText("The fund income could not be read.")).toBeInTheDocument();
  });

  it("sends no read for a fund with no tax settings", async () => {
    const { requests } = renderTax(path("2027-10-01"), {
      [F]: taxedFund({ multiRatePieFrom: null, incomeThrough: null }), [settingsCall]: taxSettings(), [call("2027-10-01")]: firstDay(),
    });

    expect(within(await screen.findByText(/^This fund has no tax settings\./)).getByRole("link", { name: "Overview" })).toHaveAttribute("href", T);
    await waitFor(() => expect(requestsOf(requests, "GET", F)).toHaveLength(1));
    expect(requestsOf(requests, "GET", call("2027-10-01"))).toHaveLength(0);
  });
});

const tables = () => screen.queryAllByRole("table").map((table) => table.getAttribute("aria-label"));
/** Each line of the text of a cell: what the line is, then its details. */
const lines = (cell: Element) => [...cell.childNodes].map((part) => part.textContent);
/** Each row of a table under its header, as the lines of its first cell and the text of the others. */
const rows = (table: HTMLElement) =>
  [...table.querySelectorAll("tbody tr")].map((row) => [lines(row.children[0]), ...[...row.children].slice(1).map((cell) => cell.textContent)]);
const headers = (table: HTMLElement) => within(table).getAllByRole("columnheader").map((cell) => cell.textContent);
const table = (name: string) => screen.findByRole("table", { name });
const show = (day: Record<string, unknown>, me = feeUser()) => renderTax(path(String(day.date)), { [call(String(day.date))]: day }, me);
const usd = "Example Balanced Fund USD";
const nzd = "Example Balanced Fund NZD";
const method =
  "A holding under the fair dividend rate periodic method gives an amount for each day it is held at the start of: the rate, times its value in NZD at the end of the day before, divided by the days in the tax year.";

describe("The tables of the lines of a day (adviser-portal-fund-income FI23)", () => {
  it("are Income and Deductions for a day with no other line, each line in the order of the read", async () => {
    show(firstDay());

    const income = await table("Income");
    expect(tables()).toEqual(["Income", "Deductions"]);
    expect(rows(income).map(([what]) => what[0])).toEqual([
      "Holding: ACME.SIM Acme Corporation", "Holding: GLOBEX.SIM Globex Corporation", "Dividend: KORU Koru Limited, ex day 2027-10-01", "Interest the bank paid",
    ]);
    expect(headers(income)).toEqual(["What", "Currency", "Amount read", "Exchange rate", "Amount in NZD"]);
    expect(numericColumns(income)).toEqual(numericOnly(["Amount read", "Exchange rate", "Amount in NZD"]));
    expect(headers(await table("Deductions"))).toEqual(headers(income));
    expect(screen.queryByRole("heading", { name: "Not income" })).not.toBeInTheDocument();
    expect(screen.getByText(
      "A change in the value of a holding, a buy, a conversion between the fund's accounts and interest that the bank has not paid have no line. Tax that was withheld before money reached the fund is not seen by the platform.",
    )).toBeInTheDocument();
  });

  it("are four, by status, for a day that has each", async () => {
    show(firstDay({ lines: [...incompleteDay().lines, ...firstDay().lines] }));

    await table("Income");
    expect(tables()).toEqual(["Income", "Deductions", "Not income", "Not worked out"]);
    expect(headers(await table("Not income"))).toEqual(["What", "Currency", "Amount read", "Exchange rate", "Amount in NZD", "Why"]);
    expect(headers(await table("Not worked out"))).toEqual(["What", "Currency", "Amount read", "Exchange rate", "Why"]);
  });

  it("say that nothing was income and that no charge accrued, when they have no line", async () => {
    show(firstDay({ lines: [] }));

    expect(await screen.findByText("Nothing was income on this day.")).toBeInTheDocument();
    expect(screen.getByText("No fund charge accrued on this day.")).toBeInTheDocument();
    expect(tables()).toEqual([]);
  });
});

describe("A line of a holding (adviser-portal-fund-income FI24)", () => {
  it("shows the quantity, the account with its valuation of the day before, the value then, the rate and the treatment", async () => {
    show(firstDay());

    const income = await table("Income");
    expect(rows(income)[0]).toEqual([
      [
        "Holding: ACME.SIM Acme Corporation", `Held at the start of the day: 2,000, in ${usd}`, "Value at the end of 2027-09-30: 247,500.00 NZD.",
        "Fair dividend rate 0.05.", "Classified as Attributing interest.",
      ],
      "USD", "150,000.00", "1.652027-09-30, Frankfurter", "33.81147541",
    ]);
    expect(within(income).getAllByRole("link", { name: usd })[0]).toHaveAttribute("href", `/accounts/${otherFundAccountId}/valuation?date=2027-09-30`);
    expect(screen.getByText(method)).toBeInTheDocument();
  });

  it("shows the decimals that a quantity has", async () => {
    show(firstDay({ lines: [holdingLine({ quantity: 12.3456789 })] }));
    expect(rows(await table("Income"))[0][0][1]).toBe(`Held at the start of the day: 12.3456789, in ${usd}`);
  });

  it("has no sentence of the method over a table with no holding", async () => {
    show(firstDay({ lines: [interestLine()] }));

    await table("Income");
    expect(screen.queryByText(method)).not.toBeInTheDocument();
  });
});

describe("A line of a dividend (adviser-portal-fund-income FI25)", () => {
  it.each([["a TenantAdmin", feeUser(), ["Corporate action"]], ["a ComplianceOfficer", officer(), []]])(
    "shows %s the gross amount in its currency, the two tax figures in NZD and the treatment",
    async (_who, me, link) => {
      show(lossDay(), me);

      const row = await table("Not income");
      expect(rows(row)).toEqual([[
        [
          "Dividend: ACME.SIM Acme Corporation, ex day 2027-10-06", `In ${usd}`, "Gross 1,440.00 USD.", "Imputation credit 0.00 NZD, foreign tax 354.24 NZD.",
          "Classified as Attributing interest.", ...link,
        ],
        "USD", "1,440.00", "1.642027-10-06, Frankfurter", "2,361.60000000",
        "Not counted as income: the holding is under the fair dividend rate periodic method.",
      ]]);
      expect(within(row).getByRole("link", { name: usd })).toHaveAttribute("href", `/accounts/${otherFundAccountId}`);
      expect(within(row).queryAllByRole("link", { name: "Corporate action" }).map((item) => item.getAttribute("href"))).toEqual(link.map(() => "/corporate-actions/ca-2"));
    },
  );
});

describe("A line of interest and of a sale (adviser-portal-fund-income FI26)", () => {
  it("shows the account, the time booked and the Transaction, and a sale its Instrument and treatment", async () => {
    show(incompleteDay({ lines: [interestLine(), ...incompleteDay().lines] }), officer());

    const income = await table("Income");
    expect(rows(income)).toEqual([[["Interest the bank paid", `In ${nzd}`, "Booked 2027-10-01 15:10.", "Transaction"], "NZD", "120.55", "", "120.55000000"]]);
    expect(within(income).getByRole("link", { name: nzd })).toHaveAttribute("href", `/accounts/${fundAccountId}`);
    expect(within(income).getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-1");

    const sales = await table("Not income");
    expect(rows(sales)[0].slice(0, 5)).toEqual([
      ["Sale of GLOBEX.SIM Globex Corporation", `In ${usd}`, "Booked 2027-10-05 04:00.", "Classified as Attributing interest.", "Transaction"],
      "USD", "50,900.00", "1.6482027-10-04, Frankfurter", "83,883.20000000",
    ]);
    expect(within(sales).getAllByRole("link", { name: "Transaction" })[0]).toHaveAttribute("href", "/transactions/t-2");
  });
});

describe("A line of a charge of the fund (adviser-portal-fund-income FI27)", () => {
  it("links to its accrual of the day or names its expense, names no account and shows 8 decimals", async () => {
    show(firstDay());

    const charges = await table("Deductions");
    expect(rows(charges)).toEqual([
      [["Management fee of the day", "Its accrual"], "NZD", "30.09786301", "", "30.09786301"],
      [["Expense: Supervisor fee, year to February 2028"], "NZD", "20.00000000", "", "20.00000000"],
    ]);
    expect(within(charges).getByRole("link", { name: "Its accrual" })).toHaveAttribute(
      "href", `${F}/charges/accruals?kind=ManagementFee&from=2027-10-01&to=2027-10-01`,
    );
    expect(within(charges).getByRole("link", { name: "Expense: Supervisor fee, year to February 2028" })).toHaveAttribute("href", `${F}/charges/expenses/e-1`);
  });
});

describe("Why a line is not income or not worked out (adviser-portal-fund-income FI28)", () => {
  it("is said for both reasons of a line that is not income", async () => {
    show(incompleteDay());

    expect(rows(await table("Not income")).map((row) => row.at(-1))).toEqual([
      "Not counted as income: the holding is under the fair dividend rate periodic method.",
      "Not counted as income: the proceeds of a sale of a share classified as not foreign or as an exempt ASX-listed share.",
    ]);
  });

  it("is said for the three reasons of a line that is not worked out, with no sentence of a field that was left out", async () => {
    show(incompleteDay());

    const gaps = await table("Not worked out");
    expect(rows(gaps)).toEqual([
      [
        ["Holding: ACME.SIM Acme Corporation", `Held at the start of the day: 2,000, in ${usd}`, "Value at the end of 2027-09-30: 247,500.00 NZD.", "Classified as Attributing interest, FDR not allowed."],
        "USD", "150,000.00", "1.652027-09-30, Frankfurter", "The platform has no rule for a holding with this FIF treatment.",
      ],
      [
        ["Holding: GLOBEX.SIM Globex Corporation", `Held at the start of the day: 2,000, in ${usd}`, "Classified as Exempt: other."],
        "USD", "—", "", "The stored valuation of the account has no value for this holding.",
      ],
      [
        ["Dividend: GLOBEX.SIM Globex Corporation, ex day 2027-10-01", `In ${usd}`, "Gross 100.00 USD.", "Classified as Attributing interest.", "Corporate action"],
        "USD", "100.00", "", "No exchange rate.",
      ],
    ]);
    expect(within(gaps).getByText("No exchange rate.")).toHaveClass("text-status-attention-foreground");
    expect(within(await table("Not income")).getAllByText(/^Not counted as income/)[0]).not.toHaveClass("text-status-attention-foreground");
  });
});

describe("A word that the page does not know (adviser-portal-fund-income FI29)", () => {
  it("is shown as the server sent it, and the line is still drawn", async () => {
    show(firstDay({
      lines: [
        managementFeeLine({ kind: "Rebate", status: "Income", sourceAmount: 5, amount: 5 }),
        dividendLine({ treatment: "NewTreatment" }),
        interestLine({ status: "NotIncome", reason: "NewReason" }),
        interestLine({ status: "Deferred", transactionId: "t-9" }),
      ],
    }));

    const income = await table("Income");
    expect(rows(income)[0]).toEqual([["Rebate"], "NZD", "5.00", "", "5.00000000"]);
    expect(rows(income)[1][0]).toContain("Classified as NewTreatment.");
    expect(rows(await table("Not income"))[0].at(-1)).toBe("NewReason");
    expect(tables()).toEqual(["Income", "Not income", "Deferred"]);
    expect(rows(await table("Deferred"))[0][0][0]).toBe("Interest the bank paid");
  });
});
