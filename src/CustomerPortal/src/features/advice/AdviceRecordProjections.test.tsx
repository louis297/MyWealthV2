import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import type { MyProjection } from "@/features/advice/adviceApi";
import { adviceRecord, adviceWorld, projection, recordId, renderAdvice, section } from "@/test/advice";

const path = `/advice/records/${recordId}`;

function open(projections: MyProjection[]) {
  return renderAdvice(path, adviceWorld({ records: [adviceRecord({ projections })] }));
}

function withResult(result: Partial<MyProjection["result"]>, overrides: Partial<MyProjection> = {}) {
  return projection({ ...overrides, result: { ...projection().result, ...result } });
}

function rows(table: HTMLElement) {
  return within(table)
    .getAllByRole("row")
    .map((row) => [...row.querySelectorAll("th,td")].map((cell) => cell.textContent));
}

describe("the projections of an advice record (customer-portal-advice C126)", () => {
  it("shows the block after the recommendations, in the words of the advice document", async () => {
    const { requests } = open([
      projection({ accounts: [...projection().accounts, { id: recordId, name: "Shares", value: 1000.5, complete: false }] }),
    ]);

    const block = await section("What this may lead to");
    expect(screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent)).toEqual([
      "What the advice covers",
      "What it was based on",
      "What your adviser recommended",
      "What this may lead to",
      "Other advice",
      "Your decision",
    ]);
    expect(within(block).getByRole("heading", { level: 3, name: "Retire at 65, by 2051-12-28" })).toBeInTheDocument();
    expect([...block.querySelectorAll("p")].map((line) => line.textContent)).toEqual([
      "These are estimates, not promises. They show what the money named below may come to if every assumption holds.",
      "About 326,000 NZD on that day, in today's money.",
      "Spent over 25 years from then, that would be about 270 NZD a week, in today's money.",
      "You told us this goal needs 400,000 NZD in today's money. The estimate is 74,000 NZD below that.",
      "Worked out on 2026-12-28 from:",
      "The assumptions are those of your adviser's firm, version 3.",
      "Our investment committee's view.",
      "An assumed return is after fees and tax, as your adviser's firm estimates them. No fee and no tax is taken off beside it.",
      "The estimates count only the money named above. They take no account of other savings or income you may have or be entitled to, such as New Zealand Superannuation.",
      "The assumptions are about the future: what returns and prices will do, and that the amounts shown are added each year. What happens will differ, and the result may be much lower or higher.",
      "If a figure about you is not right, tell your adviser.",
    ]);
    expect(rows(within(block).getByRole("table"))).toEqual([
      ["Counted or assumed", "Figure"],
      ["In the account Savings", "20,000 NZD"],
      ["In the account Shares", "1,000.50 NZDThis leaves out holdings that had no price on that day."],
      ["Other money you count for this goal", "30,000 NZD"],
      ["Starting amount", "50,000 NZD"],
      ["Added each year", "6,000 NZD, rising by 3.5 % a year"],
      ["Years", "25"],
      ["Assumed return", "4.5 % a year, the return your adviser's firm assumes for the risk profile Growth"],
      ["Assumed inflation", "2 % a year"],
      ["Assumed return while the money is spent", "2.5 % a year"],
    ]);
    // C126: it sends no call of its own.
    expect(requests.filter((request) => request.includes("projection"))).toEqual([]);
  });

  it.each([
    ["Reaches", 26000, "You told us this goal needs 400,000 NZD in today's money. The estimate is 26,000 NZD above that."],
    ["Reaches", 0, "You told us this goal needs 400,000 NZD in today's money. The estimate equals that."],
    ["OtherCurrency", null, "You gave the amount of this goal in NZD. It is not compared with this estimate."],
    ["NoAmount", null, null],
  ])("compares in one sentence for %s and %s, and leaves out what is not counted", async (comparison, difference, sentence) => {
    open([withResult({ comparison, difference, weekly: null }, { otherAmount: 0, contributionPerYear: null, spendingYears: null })]);

    const block = await section("What this may lead to");
    if (sentence) {
      expect(within(block).getByText(sentence)).toBeInTheDocument();
    } else {
      expect(within(block).queryByText(/^You (told|gave)/)).toBeNull();
    }
    expect(within(block).queryByText(/a week/)).toBeNull();
    expect(rows(within(block).getByRole("table")).map(([label]) => label)).toEqual([
      "Counted or assumed",
      "In the account Savings",
      "Starting amount",
      "Years",
      "Assumed return",
      "Assumed inflation",
    ]);
  });

  it("names the assumptions under each projection when they are of different versions, and says one year as one", async () => {
    const other = withResult(
      { assumptions: { ...projection().result.assumptions, version: 4, basis: null } },
      { goal: { ...projection().goal, id: recordId, name: "A house" }, spendingYears: 1 },
    );
    open([projection(), other]);

    const block = await section("What this may lead to");
    expect(within(block).getAllByText(/^The assumptions are those of/).map((line) => line.textContent)).toEqual([
      "The assumptions are those of your adviser's firm, version 3.",
      "The assumptions are those of your adviser's firm, version 4.",
    ]);
    expect(within(block).getByText("Spent over 1 year from then, that would be about 270 NZD a week, in today's money.")).toBeInTheDocument();
  });

  it("shows no such block for a record with no projection, and nothing of one in the list", async () => {
    const { router } = open([]);
    await section("Your decision");
    expect(screen.queryByRole("heading", { name: "What this may lead to" })).toBeNull();

    await router.navigate("/advice");
    await waitFor(() => expect(screen.getByRole("link", { name: "Investing your savings" })).toBeInTheDocument());
    expect(document.body).not.toHaveTextContent(/estimate|may lead to/);
  });
});
