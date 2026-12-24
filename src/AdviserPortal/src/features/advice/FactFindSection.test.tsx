import { screen, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import {
  admin,
  adviceWorld,
  advicePath,
  adviceReviewPath,
  disclosuresPath,
  adviser,
  customerId,
  factFind,
  factFindPath,
  noFactFind,
  officer,
  renderAdvice,
  riskProfilePath,
} from "@/test/advice";
import { sent } from "@/test/dueDiligence";
import { stubBrowser } from "@/test/fees";
import { formatInstant } from "@/shared/time/instant";

function rowsOf(table: HTMLElement) {
  return within(table)
    .getAllByRole("row")
    .map((row) => [...row.querySelectorAll("th,td")].map((cell) => cell.textContent));
}

async function section() {
  return (await screen.findByRole("heading", { name: "Fact find" })).closest("section")!;
}

describe("the section Fact find (adviser-portal-advice AV1 to AV5)", () => {
  beforeEach(() => stubBrowser(advicePath));

  it("says who reads the tab, and reads the fact find, the risk profile, the review, the advice records and the disclosure and no other tab's read (AV1)", async () => {
    const { requests } = renderAdvice(admin());

    expect(
      await screen.findByText(
        "What your firm holds for its advice to this customer. The customer reads it in their portal, except who wrote it.",
      ),
    ).toBeInTheDocument();
    await screen.findByText("Every part holds something.");
    await screen.findByText("Risk profile: Balanced");
    await screen.findByRole("heading", { name: "Disclosure" });
    expect(sent(requests).sort()).toEqual([
      `GET /users/customers/${customerId}`,
      `GET /users/customers/${customerId}/advice-records`,
      `GET ${adviceReviewPath}`,
      `GET ${disclosuresPath}`,
      `GET ${factFindPath}`,
      `GET ${riskProfilePath}`,
    ]);
  });

  it.each([
    ["a TenantAdmin", admin()],
    ["an Adviser", adviser()],
  ])("shows a Customer with no fact find the sentence and, to %s, the start of the form (AV2)", async (_who, me) => {
    renderAdvice(me, advicePath, adviceWorld({ factFind: noFactFind() }));

    const part = within(await section());
    expect(await part.findByText("No fact find yet.")).toBeInTheDocument();
    expect(part.getByRole("link", { name: "Start the fact find" })).toHaveAttribute("href", `${advicePath}/fact-find/edit`);
    expect(part.queryByText(/Still missing/)).not.toBeInTheDocument();
    expect(part.queryByRole("heading", { name: "On the platform" })).not.toBeInTheDocument();
  });

  it("does not offer the start of the form to a ComplianceOfficer (AV2)", async () => {
    renderAdvice(officer(), advicePath, adviceWorld({ factFind: noFactFind() }));

    expect(await screen.findByText("No fact find yet.")).toBeInTheDocument();
    expect(screen.queryByRole("link", { name: "Start the fact find" })).not.toBeInTheDocument();
  });

  it("shows each part with its day, the lines in the order of the read, savings, the note, the texts and the goals (AV3)", async () => {
    renderAdvice(admin());

    const part = within(await section());
    await part.findByRole("heading", { name: "Financial situation" });
    const situation = within(part.getByRole("heading", { name: "Financial situation" }).parentElement!);
    expect(situation.getByText("Said on 2026-12-23")).toBeInTheDocument();
    expect(rowsOf(situation.getByRole("table"))).toEqual([
      ["What", "Kind", "Amount"],
      ["Salary", "Income (a year)", "95,000 NZD"],
      ["Living costs and mortgage payments", "Spending (a year)", "71,000 NZD"],
      ["Home", "Asset", "900,000 NZD"],
      ["Savings at the bank", "Asset", "50,000 NZD"],
      ["Mortgage", "Debt", "420,000 NZD"],
    ]);
    expect(situation.getByText("Can put aside in a year: 6,000 NZD")).toBeInTheDocument();
    expect(situation.getByText(/^Single, no dependants\./)).toBeInTheDocument();

    const needs = within(part.getByRole("heading", { name: "Needs" }).parentElement!);
    expect(needs.getByText("Said on 2026-12-28")).toBeInTheDocument();
    expect(needs.getByText(/^Wants the savings invested/)).toBeInTheDocument();
    expect(within(part.getByRole("heading", { name: "Investment experience" }).parentElement!).getByText(/^Has had a growth fund/)).toBeInTheDocument();

    const goals = within(part.getByRole("heading", { name: "Goals" }).parentElement!);
    expect(rowsOf(goals.getByRole("table"))).toEqual([
      ["Goal", "Importance", "Amount in today's money", "By"],
      ["Retire at 65", "Essential", "—", "2051-06-30"],
      ["Help with a first home for a niece", "Nice to have", "40,000 NZD", "—"],
    ]);
    expect(part.getByText(`Last changed ${formatInstant("2026-12-28T02:09:30Z")} by Alex Adviser`)).toBeInTheDocument();
    expect(part.getByRole("link", { name: "Edit the fact find" })).toHaveAttribute("href", `${advicePath}/fact-find/edit`);
  });

  it("says of a part that was not asked that it was not, and leaves out what a situation does not hold (AV3)", async () => {
    renderAdvice(
      admin(),
      advicePath,
      adviceWorld({
        factFind: factFind({
          situation: { statedOn: "2026-12-23", lines: [], savingsPerYear: null, note: "Lives with family." },
          experience: null,
          goals: null,
          missing: ["Goals"],
          totals: [],
        }),
      }),
    );

    const part = within(await section());
    await part.findByText("Lives with family.");
    for (const name of ["Investment experience", "Goals"]) {
      expect(within(part.getByRole("heading", { name }).parentElement!).getByText("Not asked yet.")).toBeInTheDocument();
    }
    expect(part.queryByRole("table")).not.toBeInTheDocument();
    expect(part.queryByText(/Can put aside/)).not.toBeInTheDocument();
    // AV4: with no line there are no sums.
    expect(part.queryByRole("heading", { name: "Sums of the lines" })).not.toBeInTheDocument();
  });

  it("says that advice rests on the version, and links the earlier versions that advice rests on (adviser-portal-advice-records AR2)", async () => {
    const versions = [
      { number: 4, keptAt: "2027-11-04T21:05:00Z" },
      { number: 3, keptAt: "2027-06-01T21:05:00Z" },
      { number: 2, keptAt: null },
      { number: 1, keptAt: "2026-12-29T03:20:00Z" },
    ];
    renderAdvice(admin(), advicePath, adviceWorld({ factFind: factFind({ version: 4, kept: true, versions }) }));

    const part = within(await section());
    expect(await part.findByText("Advice or a review of advice rests on this version. The next change starts version 5.")).toBeInTheDocument();
    expect(part.getAllByRole("link", { name: /^Version / }).map((link) => [link.textContent, link.getAttribute("href")])).toEqual([
      ["Version 3", `${advicePath}/fact-find/versions/3`],
      ["Version 1", `${advicePath}/fact-find/versions/1`],
    ]);
  });

  it("says nothing of versions while no advice rests on one (adviser-portal-advice-records AR2)", async () => {
    renderAdvice(admin());

    await screen.findByText("Every part holds something.");
    expect(screen.queryByText(/rests on this version/)).not.toBeInTheDocument();
    expect(screen.queryByText(/Earlier versions/)).not.toBeInTheDocument();
  });

  it("names the missing parts in words, and says what that does not mean (AV4)", async () => {
    renderAdvice(admin(), advicePath, adviceWorld({ factFind: factFind({ situation: null, needs: null, missing: ["FinancialSituation", "Needs"], totals: [] }) }));

    expect(await screen.findByText("Still missing: Financial situation, Needs.")).toBeInTheDocument();
    expect(
      screen.getByText("This says which parts hold something. It does not say that the facts are enough for a piece of advice."),
    ).toBeInTheDocument();
  });

  it("shows the sums as one row per currency, with nothing subtracted (AV4)", async () => {
    renderAdvice(
      admin(),
      advicePath,
      adviceWorld({
        factFind: factFind({
          totals: [
            { currency: "AUD", income: 0, spending: 0, assets: 12000.5, debts: 0 },
            { currency: "NZD", income: 95000, spending: 71000, assets: 950000, debts: 420000 },
          ],
        }),
      }),
    );

    const sums = within((await screen.findByRole("heading", { name: "Sums of the lines" })).parentElement!);
    expect(rowsOf(sums.getByRole("table"))).toEqual([
      ["Currency", "Income", "Spending", "Assets", "Debts"],
      ["AUD", "0 AUD", "0 AUD", "12,000.50 AUD", "0 AUD"],
      ["NZD", "95,000 NZD", "71,000 NZD", "950,000 NZD", "420,000 NZD"],
    ]);
    expect((await section()).textContent).not.toMatch(/24,000|530,000/);
  });

  it("shows the folded net worth of the platform with the sentence about debts and the link to the tab Accounts (AV5)", async () => {
    renderAdvice(admin());

    const platform = within((await screen.findByRole("heading", { name: "On the platform" })).parentElement!);
    expect(platform.getByText(`182,500.50 NZD at ${formatInstant("2026-12-28T02:10:00Z")}`)).toBeInTheDocument();
    expect(platform.getByRole("link", { name: "Net worth" })).toHaveAttribute("href", `/customers/${customerId}`);
    expect(
      platform.getByText(
        "What the customer holds in accounts with your firm and in accounts recorded here. Debts are not counted in it, so do not add it to the sums above.",
      ),
    ).toBeInTheDocument();
  });

  it("links a ComplianceOfficer to their address of the tab Accounts, and offers no edit (AV5, AV15)", async () => {
    renderAdvice(officer());

    expect(await screen.findByRole("link", { name: "Net worth" })).toHaveAttribute("href", `/customers/${customerId}/accounts`);
    expect(screen.queryByRole("link", { name: "Edit the fact find" })).not.toBeInTheDocument();
  });
});
