import { fireEvent, screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { accountId, adviceRecord, adviceWorld, recommendation, recordId, renderAdvice, reviewId, section } from "@/test/advice";
import type { MyAdviceRecord, MyRecommendation } from "@/features/advice/adviceApi";

const path = `/advice/records/${recordId}`;

function open(overrides: Partial<MyAdviceRecord> = {}) {
  return renderAdvice(path, adviceWorld({ records: [adviceRecord(overrides)] }));
}

const openWith = (overrides: Partial<MyRecommendation>) => open({ recommendations: [recommendation(overrides)] });

describe("the page of an advice record (customer-portal-advice C115)", () => {
  it("shows who gave the advice, what it covers, what it was based on and the other advice", async () => {
    open();

    expect(await screen.findByRole("heading", { level: 1, name: "Investing your savings" })).toBeInTheDocument();
    expect(
      screen.getByText("Given to you on 2026-12-28, by video call, by Alex Adviser. Your adviser then: Blair Adviser."),
    ).toBeInTheDocument();
    expect(screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent)).toEqual([
      "What the advice covers",
      "What it was based on",
      "What your adviser recommended",
      "Other advice",
      "Your decision",
    ]);
    const covers = await section("What the advice covers");
    expect(within(covers).getByText("How to invest your savings.")).toBeInTheDocument();
    expect(within(covers).getByRole("heading", { name: "What it does not cover" })).toBeInTheDocument();
    expect(within(covers).getByText("Only the portfolios of our firm.")).toBeInTheDocument();
    expect(within(covers).getByText("Explained to you on 2026-12-20")).toBeInTheDocument();
    const basedOn = await section("What it was based on");
    expect(within(basedOn).getByRole("link", { name: "What you had told us then" })).toHaveAttribute("href", "/advice/fact-find/1");
    expect(within(basedOn).getByText("Your risk profile then: Growth")).toBeInTheDocument();
    expect(within(basedOn).getByText("Accepts large falls in some years.")).toBeInTheDocument();
    expect(within(await section("Other advice")).getByText("Keep three months of spending at the bank.")).toBeInTheDocument();
    expect(
      screen.getByText("This is a record of what your adviser told you. If it is not what you were told, tell your adviser or the firm."),
    ).toBeInTheDocument();
  });

  it("says when no situation and no risk profile was used", async () => {
    open({ factFind: null, riskProfile: null, recommendations: [], otherAdvice: "Pay off the card first." });

    const basedOn = await section("What it was based on");
    expect(within(basedOn).getByText("No record of your situation was used.")).toBeInTheDocument();
    expect(within(basedOn).getByText("No risk profile was recorded for you when this advice was given.")).toBeInTheDocument();
    expect(within(basedOn).queryByRole("link")).toBeNull();
    expect(screen.queryByRole("heading", { name: "What your adviser recommended" })).toBeNull();
  });

  it.each([
    ["Accepted", "You accepted this advice."],
    ["Declined", "You declined this advice."],
    ["AcceptedInPart", "You accepted part of this advice."],
  ])("shows the decision %s in words, with the earlier entries under it", async (outcome, sentence) => {
    const decision = { outcome, decidedOn: "2026-12-30", channel: "Email", note: "Said so again.", recordedAt: "2026-12-30T02:00:00Z" };
    const earlier = { outcome: "Declined", decidedOn: "2026-12-29", channel: "Other", note: null, recordedAt: "2026-12-29T02:00:00Z" };
    open({ decision, decisions: [decision, earlier] });

    const yours = await section("Your decision");
    const texts = [...yours.querySelectorAll("p, h3")].map((item) => item.textContent);
    expect(texts).toEqual([
      sentence,
      "On 2026-12-30, by email",
      "Said so again.",
      "Earlier entries",
      "You declined this advice.",
      "On 2026-12-29, another way",
    ]);
  });

  it("asks the customer to tell the adviser while no decision is recorded", async () => {
    open();

    expect(await screen.findByText("No decision is recorded yet. Tell your adviser what you decide.")).toBeInTheDocument();
  });
});

describe("a recommendation (customer-portal-advice C116)", () => {
  it("shows the account, what to do, the match, the texts and the goals", async () => {
    openWith({});

    const recommended = await section("What your adviser recommended");
    expect(within(recommended).getByRole("link", { name: "Savings" })).toHaveAttribute("href", `/accounts/${accountId}`);
    expect(within(recommended).getByText("Put this account into the portfolio: Growth 80/20")).toBeInTheDocument();
    expect(within(recommended).getByText("Your adviser's firm lists this portfolio for your risk profile (Growth).")).toBeInTheDocument();
    expect(within(recommended).getAllByRole("heading", { level: 3 }).map((heading) => heading.textContent)).toEqual([
      "Savings",
      "Why",
      "What it may bring",
      "What can go wrong",
      "What else was considered",
    ]);
    expect(within(recommended).getByText("For your goals: Retire at 65")).toBeInTheDocument();
  });

  it.each([
    ["Keep", "Keep the portfolio the account has: Growth 80/20"],
    ["Change", "Change the account to this portfolio: Growth 80/20"],
  ])("puts %s in words, with what the change means", async (action, sentence) => {
    openWith({ action, heldPortfolio: { id: "11111111-aaaa-4000-8000-000000000002", name: "Balanced model" }, whatChanges: "Two funds are sold." });

    expect(await screen.findByText(sentence)).toBeInTheDocument();
    expect(screen.getByRole("heading", { name: "What the change means" })).toBeInTheDocument();
    expect(screen.getByText("Two funds are sold.")).toBeInTheDocument();
  });

  it("names the portfolio that comes off, with no match and no portfolio to open", async () => {
    openWith({ action: "Remove", portfolio: null, profileMatch: null, heldPortfolio: { id: "11111111-aaaa-4000-8000-000000000002", name: "Balanced model" } });

    const recommended = await section("What your adviser recommended");
    expect(within(recommended).getByText("Take the portfolio off the account: Balanced model")).toBeInTheDocument();
    expect(within(recommended).queryByRole("button")).toBeNull();
    expect(recommended).not.toHaveTextContent(/adviser's firm/);
  });

  it("names a new account with no link", async () => {
    openWith({ account: null, goals: [] });

    const recommended = await section("What your adviser recommended");
    expect(within(recommended).getByRole("heading", { name: "A new account" })).toBeInTheDocument();
    expect(within(recommended).queryByRole("link")).toBeNull();
    expect(recommended).not.toHaveTextContent("For your goals");
  });

  it("gives the reason when the firm does not list the portfolio for the profile", async () => {
    openWith({ profileMatch: "NotNamed", departureReason: "It is a tenth of what you own." });

    expect(await screen.findByText("Your adviser's firm does not list this portfolio for your risk profile (Growth).")).toBeInTheDocument();
    expect(screen.getByText("Your adviser's reason: It is a tenth of what you own.")).toBeInTheDocument();
  });

  it("says that the firm lists no profile for the portfolio, with the reason", async () => {
    openWith({ profileMatch: "NotStated", departureReason: "It is a tenth of what you own." });

    expect(await screen.findByText("Your adviser's firm lists no risk profile for this portfolio.")).toBeInTheDocument();
    expect(screen.getByText("Your adviser's reason: It is a tenth of what you own.")).toBeInTheDocument();
  });

  it("says that alone for a record that was given before a reason was asked for", async () => {
    openWith({ profileMatch: "NotStated", departureReason: null });

    expect(await screen.findByText("Your adviser's firm lists no risk profile for this portfolio.")).toBeInTheDocument();
    expect(screen.queryByText(/Your adviser's reason/)).toBeNull();
  });

  it("says that no profile was recorded", async () => {
    open({ riskProfile: null, recommendations: [recommendation({ profileMatch: "NoProfile" })] });

    const recommended = await section("What your adviser recommended");
    expect(within(recommended).getByText("No risk profile was recorded for you when this advice was given.")).toBeInTheDocument();
  });
});

describe("the portfolio as it was recommended (customer-portal-advice C117)", () => {
  it("is folded shut, and opens from the record with no other call", async () => {
    const { requests } = open();

    const button = await screen.findByRole("button", { name: "The portfolio as it was recommended to you" });
    expect(button).toHaveAttribute("aria-expanded", "false");
    expect(screen.queryByText("Shares of large companies with some bonds.")).toBeNull();
    fireEvent.click(button);

    expect(button).toHaveAttribute("aria-expanded", "true");
    expect(screen.getByText("Portfolios change over time. This is how it was on the day of the advice.")).toBeInTheDocument();
    expect(screen.getByText("Shares of large companies with some bonds.")).toBeInTheDocument();
    expect(screen.getByText("Growth over ten years or more.")).toBeInTheDocument();
    const rows = (name: string) =>
      within(screen.getByRole("table", { name })).getAllByRole("row").map((row) => [...row.children].map((cell) => cell.textContent));
    expect(rows("Investments")).toEqual([
      ["Investment", "Share"],
      ["Total market fund (VTI)", "80%"],
      ["Bond fund (NZB)", "20%"],
    ]);
    expect(rows("Kinds of asset")).toEqual([
      ["Kind of asset", "Share"],
      ["International equities", "80%"],
      ["No kind recorded", "20%"],
    ]);
    expect(requests).toEqual(["GET /users/me", `GET /users/me/advice-records/${recordId}`]);
  });
});

describe("advice that was replaced (customer-portal-advice C118)", () => {
  const review = { id: reviewId, title: "Your account after a year", givenOn: "2027-12-20" };

  it("links the later advice, and the earlier one with what changed", async () => {
    const first = adviceRecord({ replacedBy: review });
    const second = adviceRecord({
      id: reviewId,
      title: review.title,
      replaces: { id: recordId, title: first.title, givenOn: "2026-12-28" },
      changeFromEarlier: "Nothing changes for your account.",
    });
    renderAdvice(path, adviceWorld({ records: [second, first] }));

    const later = await screen.findByRole("link", { name: "Your account after a year" });
    expect(later.closest("p")).toHaveTextContent("This advice was replaced by Your account after a year of 2027-12-20.");
    fireEvent.click(later);

    const earlier = await screen.findByRole("link", { name: "Investing your savings" });
    expect(earlier.closest("p")).toHaveTextContent("This advice replaced Investing your savings of 2026-12-28.");
    expect(earlier).toHaveAttribute("href", path);
    expect(within(await section("What changed from the earlier advice")).getByText("Nothing changes for your account.")).toBeInTheDocument();
  });

  it("says nothing when the read names no other record", async () => {
    open();

    const heading = await screen.findByRole("heading", { level: 1, name: "Investing your savings" });
    expect(heading.closest("main")).not.toHaveTextContent(/This advice (was )?replaced/);
  });
});
