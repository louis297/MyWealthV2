import { fireEvent, screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { admin, advicePath, assessmentId, officer } from "@/test/advice";
import {
  accepted,
  advicePortfolio,
  givenId,
  givenRecord,
  growthId,
  lackingRecord,
  openId,
  openRecord,
  recommendation,
  recordRoute,
  recordWorld,
  renderRecords,
  reviewId,
  savingsAccountId,
  withdrawnRecord,
  withdrawnRecordId,
} from "@/test/adviceRecords";
import { stubBrowser } from "@/test/fees";
import { formatInstant } from "@/shared/time/instant";

const isAsItIsNow = "As it is now. It is fixed when the record is given.";

function part(title: string) {
  return within(screen.getByRole("heading", { name: title }).parentElement!);
}

function rows(table: HTMLElement) {
  return within(table)
    .getAllByRole("row")
    .map((row) => [...row.querySelectorAll("th,td")].map((cell) => cell.textContent));
}

describe("the page of an advice record (adviser-portal-advice-records AR3 to AR6)", () => {
  beforeEach(() => stubBrowser(recordRoute(givenId)));

  it("shows the heading, the scope, what it rests on, the other advice and the firm's notes of a given record (AR3)", async () => {
    renderRecords(admin(), recordRoute(givenId));

    expect(await screen.findByRole("heading", { name: "Investing your savings for retirement" })).toBeInTheDocument();
    expect(screen.getByText("Given")).toBeInTheDocument();
    expect(
      screen.getByText(
        `Given on 2026-12-29 by Alex Adviser, Email. Fixed ${formatInstant("2026-12-29T03:20:00Z")}. Adviser of the customer then: Blair Adviser.`,
      ),
    ).toBeInTheDocument();
    const scope = part("Nature and scope");
    expect(scope.getByText("An investment plan for the savings.")).toBeInTheDocument();
    expect(scope.getByText("What it does not cover")).toBeInTheDocument();
    expect(scope.getByText("We give no advice on insurance.")).toBeInTheDocument();
    expect(scope.getByText("Explained to the customer on 2026-12-23")).toBeInTheDocument();
    const basis = part("What it rests on");
    expect(basis.getByRole("link", { name: "Fact find: version 1" })).toHaveAttribute("href", `${advicePath}/fact-find/versions/1`);
    expect(basis.getByRole("link", { name: "Risk profile: Growth, from the answers of 2026-12-23" })).toHaveAttribute(
      "href",
      `${advicePath}/risk-profile/assessments/${assessmentId}`,
    );
    expect(basis.getByText("Net worth on the platform then: 182,500.50 NZD")).toBeInTheDocument();
    expect(screen.queryByText(isAsItIsNow)).not.toBeInTheDocument();
    expect(part("Other advice").getByText("Keep three months of spending at the bank.")).toBeInTheDocument();
    const notes = part("Your firm's notes");
    expect(notes.getByText("The customer does not read these two.")).toBeInTheDocument();
    expect(notes.getByText("Our firm earns its advisory fee on what is held here.")).toBeInTheDocument();
    expect(notes.getByText("Nothing written.")).toBeInTheDocument();
    expect(part("The customer's decision").getByText("No decision recorded.")).toBeInTheDocument();
    expect(screen.queryByText("Before this record can be given")).not.toBeInTheDocument();
  });

  it("says of a record in preparation that what it rests on is as it is now, and shows no decision (AR3, AR4)", async () => {
    renderRecords(admin(), recordRoute(openId), recordWorld([openRecord()]));

    expect(await screen.findByText(isAsItIsNow)).toBeInTheDocument();
    expect(screen.getByText("In preparation")).toBeInTheDocument();
    expect(screen.getByText("Nothing is missing. You can give this record.")).toBeInTheDocument();
    expect(screen.getByText("This is what the platform asks for. It does not say that the advice is good.")).toBeInTheDocument();
    expect(screen.queryByText(/Net worth on the platform/)).not.toBeInTheDocument();
    expect(screen.queryByText("The customer's decision")).not.toBeInTheDocument();
  });

  it("names everything the platform still asks for, of the record and of each recommendation, in the one tone of the page (AR4)", async () => {
    renderRecords(admin(), recordRoute(openId), recordWorld([lackingRecord()]));

    const list = within((await screen.findByRole("heading", { name: "Before this record can be given" })).parentElement!).getByRole("list");
    expect(within(list).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      "The nature and scope",
      "The day the scope was explained",
      "A recommendation or other advice",
      "What this changes of the earlier advice",
      "The earlier advice is no longer in force",
      "Recommendation 1, Savings: The reasons",
      "Recommendation 1, Savings: The risks",
      "Recommendation 1, Savings: What the change means",
      "Recommendation 1, Savings: The reason for a portfolio that your firm does not state for the risk profile",
      "Recommendation 1, Savings: The account no longer fits this action",
      "Recommendation 1, Savings: The portfolio is not active",
      "Recommendation 1, Savings: A goal is no longer on the fact find",
    ]);
    expect([...document.querySelectorAll("[data-tone='attention']")]).toEqual([list]);
    expect(screen.getByText("No fact find.")).toBeInTheDocument();
    expect(screen.getByText("No risk profile.")).toBeInTheDocument();
  });

  it.each([
    ["Named", "Your firm states this portfolio for the customer's risk profile (Growth).", null],
    [
      "NotNamed",
      "Your firm does not state this portfolio for the customer's risk profile (Growth). This is a departure: write the reason.",
      "Why it is a departure",
    ],
    [
      "NotStated",
      "Your firm has stated no risk profile for this portfolio. Nothing was compared.",
      "Why this portfolio, with no risk profile stated",
    ],
    ["NoProfile", "The customer has no risk profile. Nothing was compared.", null],
  ])("says the profile match %s in a sentence with no tone, with the reason under its own label (AR5)", async (profileMatch, sentence, label) => {
    const departureReason = label ? "A third of this money is needed in four years." : null;
    renderRecords(admin(), recordRoute(givenId), recordWorld([givenRecord({ recommendations: [recommendation({ profileMatch, departureReason })] })]));

    const card = (await screen.findByText(sentence)).closest<HTMLElement>("[data-slot=card]")!;
    expect(card.querySelector("[data-tone]")).toBeNull();
    for (const each of ["Why it is a departure", "Why this portfolio, with no risk profile stated"]) {
      if (each === label) {
        expect(within(card).getByText(each).parentElement).toHaveTextContent(`${each}${departureReason}`);
      } else {
        expect(within(card).queryByText(each)).not.toBeInTheDocument();
      }
    }
  });

  it("shows the account, the action, the goals and the texts of a recommendation, and the words of a gap (AR5)", async () => {
    renderRecords(admin(), recordRoute(openId), recordWorld([lackingRecord()]));

    const card = within((await screen.findByRole("heading", { name: "Savings" })).closest<HTMLElement>("[data-slot=card]")!);
    expect(card.getByText("Change to this portfolio: Growth 80/20")).toBeInTheDocument();
    expect(card.getByText("The account follows Balanced model.")).toBeInTheDocument();
    expect(card.getByText("Serves the goals: Retire at 65.")).toBeInTheDocument();
    for (const gap of [
      "The reasons",
      "The risks",
      "What the change means",
      "The reason for a portfolio that your firm does not state for the risk profile",
    ]) {
      expect(card.getByText(`Still missing: ${gap}.`)).toBeInTheDocument();
    }
    // An empty text that is never asked for is left out.
    expect(card.queryByText("What it may bring")).not.toBeInTheDocument();
    expect(card.queryByText("What else was considered")).not.toBeInTheDocument();
  });

  it("shows the texts under their labels, and a new account by that name (AR5)", async () => {
    renderRecords(admin(), recordRoute(givenId));

    const card = within((await screen.findByRole("heading", { name: "A new account" })).closest<HTMLElement>("[data-slot=card]")!);
    expect(card.getByText("Assign this portfolio: Growth 80/20")).toBeInTheDocument();
    for (const [label, text] of [
      ["Why", "You will not need this money for 25 years."],
      ["What it may bring", "Higher expected growth over 25 years."],
      ["What can go wrong", "The value can fall by a third or more in a bad year."],
      ["What else was considered", "Balanced model: smaller falls, and less growth."],
    ]) {
      expect(card.getByText(label).parentElement).toHaveTextContent(`${label}${text}`);
    }
  });

  it("folds the portfolio shut, and opens it as the read gives it, with the portfolio of today as a link (AR6)", async () => {
    renderRecords(admin(), recordRoute(givenId));

    const button = await screen.findByRole("button", { name: "The portfolio" });
    expect(button).toHaveAttribute("aria-expanded", "false");
    expect(screen.queryByRole("table", { name: "Target lines" })).not.toBeInTheDocument();
    fireEvent.click(button);

    expect(button).toHaveAttribute("aria-expanded", "true");
    expect(screen.getByText(/^As it was when the advice was given\./)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "The portfolio today" })).toHaveAttribute("href", `/portfolios/${growthId}`);
    expect(screen.getByText("Shares of large companies, with a fifth in bonds.")).toBeInTheDocument();
    expect(screen.getByText("Growth over ten years or more.")).toBeInTheDocument();
    expect(screen.getByText("Your firm states it for: Growth")).toBeInTheDocument();
    expect(screen.getByText(`Stated ${formatInstant("2026-12-23T02:40:00Z")} by Blair Adviser`)).toBeInTheDocument();
    expect(rows(screen.getByRole("table", { name: "Target lines" }))).toEqual([
      ["Instrument", "Weight", "Asset category"],
      ["VTI — Total market fund", "80", "International equities"],
      ["NZB — Bond fund", "20", "Not categorised"],
    ]);
    expect(rows(screen.getByRole("table", { name: "Asset mix" }))).toEqual([
      ["Category", "Share"],
      ["International equities", "80"],
      ["Not categorised", "20"],
    ]);
    expect(screen.getByText("Growth assets: not known. Some instruments have no asset category.")).toBeInTheDocument();
  });

  it("says of a record in preparation nothing about an earlier day of the portfolio (AR6)", async () => {
    const portfolio = advicePortfolio({
      suitedProfiles: [],
      description: null,
      purposeStatedAt: null,
      purposeStatedBy: null,
      assetMix: { categories: [], notCategorised: 0, growthShare: 80 },
    });
    renderRecords(admin(), recordRoute(openId), recordWorld([openRecord({ recommendations: [recommendation({ portfolio })] })]));

    fireEvent.click(await screen.findByRole("button", { name: "The portfolio" }));
    expect(screen.getByText("Your firm states no risk profile for it.")).toBeInTheDocument();
    expect(screen.queryByText(/^Stated /)).not.toBeInTheDocument();
    expect(screen.getByText("Growth assets: 80%")).toBeInTheDocument();
    expect(screen.queryByText(/As it was when the advice was given/)).not.toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "The portfolio today" })).not.toBeInTheDocument();
  });

  it("links the record it replaces and the one that replaced it, with the change (AR3)", async () => {
    const review = givenRecord({
      id: reviewId,
      title: "After the review",
      replaces: { id: givenId, title: "Investing your savings for retirement", givenOn: "2026-12-29" },
      changeFromEarlier: "You now plan to use a third of the money in four years.",
      recommendations: [recommendation({ action: "Keep", account: { id: savingsAccountId, name: "Savings", currency: "NZD" }, heldPortfolio: { id: growthId, name: "Growth 80/20" } })],
    });
    const first = givenRecord({ replacedBy: { id: reviewId, title: "After the review", givenOn: "2027-11-04" } });
    const { router } = renderRecords(admin(), recordRoute(reviewId), recordWorld([review, first]));

    const earlier = await screen.findByRole("link", { name: "Investing your savings for retirement of 2026-12-29" });
    expect(earlier.parentElement).toHaveTextContent("Replaces Investing your savings for retirement of 2026-12-29.");
    expect(part("Change from the earlier advice").getByText("You now plan to use a third of the money in four years.")).toBeInTheDocument();
    await router.navigate(recordRoute(givenId));
    const later = await screen.findByRole("link", { name: "After the review of 2027-11-04" });
    expect(later.parentElement).toHaveTextContent("Replaced by After the review of 2027-11-04.");
    expect(screen.getByText("Given, replaced by later advice")).toBeInTheDocument();
  });

  it("says that an assessment was withdrawn since, and which parts the fact find lacks (AR3)", async () => {
    const given = givenRecord();
    renderRecords(
      admin(),
      recordRoute(givenId),
      recordWorld([{ ...given, riskProfile: { ...given.riskProfile!, withdrawn: true }, factFind: { version: 1, missing: ["Goals"] } }]),
    );

    expect(await screen.findByText(/That assessment was withdrawn since\.$/)).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "Fact find: version 1" }).parentElement).toHaveTextContent(/Not on it: .*goals/i);
  });

  it("shows a withdrawal with who, when and why (AR10)", async () => {
    renderRecords(admin(), recordRoute(withdrawnRecordId), recordWorld([withdrawnRecord()]));

    expect(
      await screen.findByText(`Withdrawn ${formatInstant("2027-01-02T01:00:00Z")} by Blair Adviser: Given under the wrong customer.`),
    ).toBeInTheDocument();
  });

  it("shows the last line as the decision and the others under Earlier entries (AR9)", async () => {
    const later = {
      ...accepted,
      outcome: "AcceptedInPart",
      decidedOn: "2027-01-10",
      note: "The travel account only.",
      recordedAt: "2027-01-10T01:05:00Z",
    };
    renderRecords(admin(), recordRoute(givenId), recordWorld([givenRecord({ decision: later, decisions: [accepted, later] })]));

    await screen.findByRole("heading", { name: "The customer's decision" });
    expect(part("The customer's decision").getByText("Accepted in part on 2027-01-10. Phone.")).toBeInTheDocument();
    expect(part("The customer's decision").getByText("The travel account only.")).toBeInTheDocument();
    expect(part("Earlier entries").getByText("Accepted on 2026-12-31. Phone.")).toBeInTheDocument();
    expect(part("Earlier entries").getByText(`Recorded ${formatInstant("2026-12-31T01:05:00Z")} by Alex Adviser`)).toBeInTheDocument();
  });

  it("says Not found for a record that is not of the Customer", async () => {
    renderRecords(admin(), recordRoute(reviewId));

    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });

  it("gives a ComplianceOfficer the page with no action and no link to a portfolio (AR22)", async () => {
    renderRecords(officer(), recordRoute(givenId));

    fireEvent.click(await screen.findByRole("button", { name: "The portfolio" }));
    expect(screen.getByText(/As it was when the advice was given/)).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "The portfolio today" })).not.toBeInTheDocument();
    for (const name of ["Give", "Discard", "Withdraw", "Record the customer's decision"]) {
      expect(screen.queryByRole("button", { name })).not.toBeInTheDocument();
    }
    expect(screen.queryByRole("link", { name: "Replace with new advice" })).not.toBeInTheDocument();
  });
});
