import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, problem } from "@/test/fees";
import {
  attributedFund, attributedReads, dueQuarter, heldQuarter, nothingToPay, quarter, quarterCall, quarterId, readyQuarter, refundQuarter, release, renderTax, T,
} from "@/test/fundTax";
import { F, page, requestsOf } from "@/test/managedFunds";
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
    expect(block).toHaveTextContent(
      `120.53 NZD, from the fund to Inland Revenue. Recorded by Alex Admin, ${formatInstant("2028-01-21T02:40:00Z")}.`,
    );
    expect(within(block).getByRole("link", { name: "Transaction" })).toHaveAttribute("href", "/transactions/t-1");
    expect(within(block).getByRole("link", { name: "Bank receipt" })).toHaveAttribute("href", "/statement-lines/s-1");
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
