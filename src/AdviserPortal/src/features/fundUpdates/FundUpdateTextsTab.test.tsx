import { screen, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser } from "@/test/fees";
import { noTexts, people, renderUpdates, textsCall, U, updatedFund, updateTexts } from "@/test/fundUpdates";
import { F, tableRows } from "@/test/managedFunds";
import { formatInstant } from "@/shared/time/instant";

const path = `${U}/texts`;
const section = async (name: string) => (await screen.findByRole("heading", { name })).closest("section") as HTMLElement;
const grid = (of: HTMLElement) => [...of.querySelectorAll("dt")].map((label) => [label.textContent, label.nextElementSibling?.textContent]);
const nothing = 'Nothing is written yet. A document prints "Not stated" where a text is missing.';

describe("The tab Texts (adviser-portal-fund-update UP25)", () => {
  it("shows every text, the people in their order, what the firm states, and who wrote them last", async () => {
    renderUpdates(path, { [textsCall]: updateTexts({ currencyHedging: "Half of the shares overseas are hedged.", notes: "A note." }) });

    expect(grid(await section("Texts"))).toEqual([
      ["Scheme", "Demo Wealth Investment Funds"],
      ["Description", "The fund invests in a mix of shares, listed property and cash."],
      ["Risk profile address", "https://demowealth.example.test/risk-profile"],
      ["Offer register address", "https://disclose-register.example.test/offers/NBF"],
      ["Currency hedging", "Half of the shares overseas are hedged."],
      ["Notes of your firm", "A note."],
    ]);
    expect(screen.getByText(
      "These are your firm's own texts and statements. The platform prints them in a Fund Update and checks only their shape. They are not dated: a document prints them as they are when it is made, and a document that is made keeps what it printed.",
    )).toBeInTheDocument();
    expect(tableRows(screen.getByRole("table", { name: "Key personnel" }))).toEqual([
      ["Name", "Position", "In the position since", "Previous or other position"],
      ["Rua Example", "Chief investment officer", "2026-10-01", "Portfolio manager, Sample Asset Management Limited, 52 months, previous"],
      ["Kit Example", "Senior investment analyst", "2027-02-01", "None"],
    ]);
    expect(screen.getByText(
      "A document works out the time in the position for its quarter end, and leaves out a person whose day is after that quarter end.",
    )).toBeInTheDocument();
    expect(await section("Risk category stated by your firm")).toHaveTextContent(
      "None. A document prints the category the platform works out from the fund's weekly returns.",
    );
    expect(await section("Statement about the Act")).toHaveTextContent("Not stated. A document leaves the sentence about the Act out.");
    expect(screen.getByText(`Last written by Alex Admin, ${formatInstant("2028-03-02T01:15:00Z")}`)).toBeInTheDocument();
    expect(screen.queryByText(nothing)).not.toBeInTheDocument();
  });

  it("says what a document prints of a stated risk category and of the statement about the Act, and which position is held now", async () => {
    renderUpdates(path, {
      [textsCall]: updateTexts({
        statedRiskCategory: { category: 5, basis: "Five years of a comparable index." }, preparedUnderActStated: true,
        keyPersonnel: [{ ...people[0], otherPosition: { ...people[0].otherPosition!, current: true } }],
      }),
    });

    const stated = await section("Risk category stated by your firm");
    expect(within(stated).getByText("Category 5: Five years of a comparable index.")).toBeInTheDocument();
    expect(within(stated).getByText("A document prints this category in the place of the one the platform works out, for every quarter end.")).toBeInTheDocument();
    expect(within(await section("Statement about the Act")).getByText(
      "Your firm states that it prepares the fund updates of this fund in accordance with the Financial Markets Conduct Act 2013. A document prints that sentence.",
    )).toBeInTheDocument();
    expect(screen.getByText("Portfolio manager, Sample Asset Management Limited, 52 months, held now")).toBeInTheDocument();
  });

  it("says that nothing is written yet, also for a fund with no unit", async () => {
    renderUpdates(path, { [F]: updatedFund({ unit: null }), [textsCall]: noTexts() });

    expect(grid(await section("Texts")).map(([, words]) => words)).toEqual(["Not stated", "Not stated", "Not stated", "Not stated", "None", "None"]);
    expect(screen.getByText(nothing)).toBeInTheDocument();
    expect(screen.getByText("No person is named.")).toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
    expect(screen.queryByText(/Last written by/)).not.toBeInTheDocument();
  });

  it.each([
    ["a TenantAdmin of an Open fund", feeUser(), {}, updateTexts(), "Edit"],
    ["a TenantAdmin of an Open fund with no texts", feeUser(), {}, noTexts(), "Write the texts"],
    ["a TenantAdmin of a Closed fund", feeUser(), { status: "Closed", isActive: false }, updateTexts(), null],
    ["a ComplianceOfficer", officer(), {}, updateTexts(), null],
  ])("offers the form to %s as it should (UP27)", async (_who, me, ofFund, texts, action) => {
    renderUpdates(path, { [F]: updatedFund(ofFund), [textsCall]: texts }, me);

    await section("Texts");
    const links = screen.queryAllByRole("link", { name: /^(Edit|Write the texts)$/ });
    expect(links.map((link) => [link.textContent, link.getAttribute("href")])).toEqual(action ? [[action, `${path}/edit`]] : []);
  });
});
