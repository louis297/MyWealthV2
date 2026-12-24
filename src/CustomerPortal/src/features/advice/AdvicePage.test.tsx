import { screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import {
  adviceRecord,
  adviceWorld,
  assessment,
  assessmentId,
  earlierId,
  factFind,
  noFactFind,
  plainAssessment,
  recordId,
  renderAdvice,
  reviewId,
  riskProfile,
  section,
} from "@/test/advice";
import { formatInstant } from "@/shared/time/instant";

describe("the nav item Advice (customer-portal-advice C108)", () => {
  it.each(["/advice", `/advice/risk-profile/${assessmentId}`, `/advice/records/${recordId}`, "/advice/fact-find/1"])(
    "is between Accounts and Reports and is current on %s",
    async (path) => {
      renderAdvice(path);

      const nav = await screen.findByRole("navigation", { name: "Main" });
      expect(within(nav).getAllByRole("link").map((link) => link.textContent)).toEqual([
        "Dashboard",
        "Accounts",
        "Advice",
        "Reports",
        "Profile",
      ]);
      const current = within(nav).getAllByRole("link").filter((link) => link.hasAttribute("data-active"));
      expect(current.map((link) => link.textContent)).toEqual(["Advice"]);
    },
  );
});

describe("the page Advice (customer-portal-advice C109 to C112, C114)", () => {
  it("says what it is and shows a sentence for each section with nothing recorded (C109)", async () => {
    renderAdvice("/advice", adviceWorld({ factFind: noFactFind(), riskProfile: riskProfile(null), records: [] }));

    expect(await screen.findByText("Your adviser has not recorded this yet.")).toBeInTheDocument();
    expect(await screen.findByText("Your adviser has not recorded a risk profile for you yet.")).toBeInTheDocument();
    expect(await screen.findByText("You have no recorded advice yet.")).toBeInTheDocument();
    expect(
      screen.getByText(
        "This is what your adviser's firm has recorded for its advice to you. You cannot change it here. If something is wrong or has changed, tell your adviser.",
      ),
    ).toBeInTheDocument();
    expect(screen.getAllByRole("heading", { level: 2 }).map((heading) => heading.textContent)).toEqual([
      "What you told us",
      "Your risk profile",
      "Advice you were given",
      "What the firm told you about itself",
    ]);
    const main = screen.getByRole("heading", { level: 1, name: "Advice" }).closest("main") as HTMLElement;
    expect(within(main).queryByText(/Last changed/)).toBeNull();
    expect(within(main).queryByText("Earlier:")).toBeNull();
  });

  it("sends one read for each of its four sections (customer-portal-disclosure C127, C136)", async () => {
    const { requests } = renderAdvice("/advice");

    await screen.findByRole("link", { name: "Investing your savings" });
    await waitFor(() =>
      expect(requests.filter((request) => request !== "GET /users/me").sort()).toEqual([
        "GET /users/me/advice-records",
        "GET /users/me/disclosures",
        "GET /users/me/fact-find",
        "GET /users/me/risk-profile",
      ]),
    );
  });

  it("shows each part of what the customer told the firm with its day (C110)", async () => {
    renderAdvice("/advice");

    const told = await section("What you told us");
    const money = await within(told).findByRole("table", { name: "Your money" });
    expect(within(money).getAllByRole("row").map((row) => [...row.children].map((cell) => cell.textContent))).toEqual([
      ["What", "Kind", "Amount"],
      ["Salary", "Income (a year)", "95,000 NZD"],
      ["Living costs", "Spending (a year)", "71,000 NZD"],
      ["Savings at the bank", "Something you own", "50,000.50 NZD"],
      ["Mortgage", "Something you owe", "420,000 NZD"],
    ]);
    const goals = within(told).getByRole("table", { name: "Your goals" });
    expect(within(goals).getAllByRole("row").map((row) => [...row.children].map((cell) => cell.textContent))).toEqual([
      ["Goal", "How much it matters", "Amount in today's money", "By"],
      ["Retire at 65", "Essential", "—", "2051-06-30"],
      ["Help a niece", "Nice to have", "40,000 NZD", "—"],
    ]);
    for (const text of [
      "You told us on 2026-12-23",
      "You can put aside in a year: 6,000 NZD",
      "Single, no dependants.",
      "You told us on 2026-12-28",
      "Wants the savings invested for the long term.",
      "You told us on 2026-12-22",
      "Has never bought shares.",
      "You told us on 2026-12-27",
      `Last changed ${formatInstant("2026-12-28T02:09:30Z")}`,
    ]) {
      expect(within(told).getByText(text)).toBeInTheDocument();
    }
  });

  it("says that a part is not recorded yet, and lists no missing part, no sum and no net worth (C110)", async () => {
    renderAdvice("/advice", adviceWorld({ factFind: factFind({ situation: null, goals: null }) }));

    const told = await section("What you told us");
    expect(await within(told).findAllByText("Not recorded yet.")).toHaveLength(2);
    expect(within(told).getAllByRole("heading", { level: 3 }).map((heading) => heading.textContent)).toEqual([
      "Your money",
      "What you need",
      "What you have invested in before",
      "Your goals",
    ]);
    expect(within(told).queryByRole("table")).toBeNull();
    expect(told).not.toHaveTextContent(/missing|182,500|950,000|net worth/i);
  });

  it("shows the profile with its description, its day and the answers, and no sentence that does not apply (C111)", async () => {
    renderAdvice("/advice", adviceWorld({ riskProfile: riskProfile(plainAssessment()) }));

    const profile = await section("Your risk profile");
    expect(await within(profile).findByRole("heading", { level: 3, name: "Growth" })).toBeInTheDocument();
    expect(within(profile).getByText("Accepts some falls in value for moderate growth.")).toBeInTheDocument();
    expect(within(profile).getByText(/From the answers you gave on 2026-12-23\./)).toBeInTheDocument();
    expect(within(profile).getByRole("link", { name: "See your answers" })).toHaveAttribute("href", `/advice/risk-profile/${assessmentId}`);
    expect(
      within(profile).getByText(
        "A risk profile is your adviser's firm's own name for how much risk fits you. It comes from the firm's own questions.",
      ),
    ).toBeInTheDocument();
    expect(profile).not.toHaveTextContent(/Your adviser set|above the limit|reason|Earlier:/);
  });

  it.each([
    ["Lower", false, "Your adviser set a lower profile than your answers give."],
    ["Higher", true, "Your adviser set a higher profile than your answers give."],
  ])("says that another profile was set, with the reason: %s (C111)", async (departure, aboveCeiling, sentence) => {
    renderAdvice("/advice", adviceWorld({ riskProfile: riskProfile(assessment({ departure, aboveCeiling })) }));

    const profile = await section("Your risk profile");
    expect(await within(profile).findByText(sentence)).toBeInTheDocument();
    expect(within(profile).queryAllByText("This is above the limit that some of your answers set.")).toHaveLength(aboveCeiling ? 1 : 0);
    expect(within(profile).getByText("Your adviser's reason: You will spend this money over twenty years.")).toBeInTheDocument();
  });

  it("links each earlier assessment by its day and its profile (C112)", async () => {
    const earlier = [{ id: earlierId, statedOn: "2025-11-02", profile: "Conservative", current: false }];
    renderAdvice("/advice", adviceWorld({ riskProfile: riskProfile(plainAssessment(), earlier) }));

    const profile = await section("Your risk profile");
    expect(await within(profile).findByText("Earlier:")).toBeInTheDocument();
    const list = within(profile).getByRole("list");
    expect(within(list).getAllByRole("link").map((link) => [link.textContent, link.getAttribute("href")])).toEqual([
      ["2025-11-02, Conservative", `/advice/risk-profile/${earlierId}`],
    ]);
  });

  it("lists the given records with who gave them and the decision in words (C114)", async () => {
    const decision = { outcome: "AcceptedInPart", decidedOn: "2026-12-29", channel: "Phone", note: "The first part.", recordedAt: "2026-12-29T02:00:00Z" };
    const review = adviceRecord({ id: reviewId, title: "Your account after a year", given: { on: "2027-12-20", channel: "Phone", by: "Blair Adviser", adviser: "Blair Adviser" } });
    const first = adviceRecord({ decision, decisions: [decision], replacedBy: { id: reviewId, title: review.title, givenOn: "2027-12-20" } });
    renderAdvice("/advice", adviceWorld({ records: [review, first] }));

    const given = await section("Advice you were given");
    await within(given).findByRole("link", { name: "Your account after a year" });
    expect(within(given).getAllByRole("listitem").map((item) => [...item.children].map((child) => child.textContent))).toEqual([
      ["Your account after a year", "Given on 2027-12-20 by Blair Adviser", "No decision recorded yet."],
      ["Investing your savings", "Given on 2026-12-28 by Alex Adviser", "You accepted part of this advice.", "Replaced by later advice"],
    ]);
    expect(within(given).getByRole("link", { name: "Investing your savings" })).toHaveAttribute("href", `/advice/records/${recordId}`);
  });

  it("keeps the other sections when one read fails", async () => {
    renderAdvice("/advice", adviceWorld({ factFind: null }));

    expect(await within(await section("What you told us")).findByText("This could not be read.")).toBeInTheDocument();
    await waitFor(() => expect(screen.getByRole("link", { name: "Investing your savings" })).toBeInTheDocument());
  });
});
