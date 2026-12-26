import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { admin, advicePath, factFind, noFactFind, noRiskProfile, officer, riskProfile, sentBody } from "@/test/advice";
import {
  balancedId,
  givenId,
  givenRecord,
  growthId,
  homeGoalId,
  incomeId,
  openId,
  openRecord,
  portfolios,
  recommendation,
  recommendationId,
  recordRoute,
  recordsPath,
  recordWorld,
  renderRecords,
  retiredId,
  retireGoalId,
  reviewId,
  savingsAccountId,
  secondRecommendationId,
} from "@/test/adviceRecords";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";
import { sent } from "@/test/dueDiligence";

const newPath = `${advicePath}/records/new`;
const editPath = recordRoute(openId, "/edit");
const savedByAnother =
  "Someone saved this while you were writing, so yours is not saved. Load what they saved and lose what you typed, or keep yours: the next save then replaces theirs.";
const loadTheirs = "Load what they saved";
const keepMine = "Keep mine";
const savings = { id: savingsAccountId, name: "Savings", currency: "NZD" };

const onCreate = (answer: () => Response) => (request: Request) =>
  request.method === "POST" && request.url.endsWith(recordsPath) ? answer() : undefined;
const onSave = (answer: () => Response) => (request: Request) =>
  request.method === "PUT" && request.url.endsWith(`${recordsPath}/${openId}`) ? answer() : undefined;

function type(label: string, value: string, scope: Pick<typeof screen, "getByLabelText"> = screen) {
  fireEvent.change(scope.getByLabelText(label), { target: { value } });
}

function card(number: number) {
  return within(screen.getByRole("group", { name: `Recommendation ${number}` }));
}

async function options(label: string, scope: Pick<typeof screen, "getByLabelText">) {
  await openSelect(label, scope);
  const names = (await screen.findAllByRole("option")).map((option) => option.textContent);
  fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
  await waitFor(() => expect(screen.queryByRole("listbox")).not.toBeInTheDocument());
  return names;
}

describe("the form of an advice record (adviser-portal-advice-records AR12 to AR15)", () => {
  beforeEach(() => stubBrowser(newPath));

  it("sends the whole document built from the read, with the ids and the row version, and opens the page (AR12)", async () => {
    const stored = openRecord({
      replaces: { id: givenId, title: "Investing your savings for retirement", givenOn: "2026-12-29" },
      changeFromEarlier: "Less in shares.",
      recommendations: [
        recommendation({ action: "Change", account: savings, whatChanges: "About a quarter of the shares are sold.", departureReason: "Because of when the money is needed." }),
        recommendation({ id: secondRecommendationId, goals: [] }),
      ],
    });
    const { requests, router } = renderRecords(admin(), editPath, recordWorld([stored, givenRecord()]), onSave(() => new Response(null, { status: 204 })));

    expect(await screen.findAllByText("Asked for when your firm states the portfolio for other risk profiles, or for none.")).toHaveLength(2);
    expect(card(1).getByLabelText("Why this portfolio, when your firm does not state it for the risk profile")).toHaveValue(
      "Because of when the money is needed.",
    );
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(recordRoute(openId)));
    const texts = {
      reasons: "You will not need this money for 25 years.",
      benefits: "Higher expected growth over 25 years.",
      risks: "The value can fall by a third or more in a bad year.",
      alternatives: "Balanced model: smaller falls, and less growth.",
    };
    expect(await sentBody(requests, "PUT", `${recordsPath}/${openId}`)).toEqual({
      title: "A first plan",
      scope: { text: "An investment plan for the savings.", limits: "We give no advice on insurance.", explainedOn: "2026-12-23" },
      replaces: givenId,
      changeFromEarlier: "Less in shares.",
      recommendations: [
        {
          ...texts,
          id: recommendationId,
          accountId: savingsAccountId,
          action: "Change",
          portfolioId: growthId,
          goalIds: [retireGoalId],
          whatChanges: "About a quarter of the shares are sold.",
          departureReason: "Because of when the money is needed.",
        },
        { ...texts, id: secondRecommendationId, accountId: null, action: "Assign", portfolioId: growthId, goalIds: [], whatChanges: null, departureReason: null },
      ],
      projections: [],
      otherAdvice: "Keep three months of spending at the bank.",
      conduct: { conflicts: "Our firm earns its advisory fee on what is held here.", extraCare: null },
      rowVersion: "AAAAAAAAC2E=",
    });
  });

  it("creates a new record from what was typed and opens its page (AR12)", async () => {
    const { requests, router } = renderRecords(admin(), newPath, recordWorld([]), onCreate(() => json({ id: reviewId }, 201)));

    await screen.findByRole("button", { name: "Save" });
    expect(screen.getByText("The customer sees this.")).toBeInTheDocument();
    type("Title", " A new plan ");
    type("What the advice covers", "One account.");
    type("Explained to the customer on", "2026-12-20");
    fireEvent.click(screen.getByRole("button", { name: "Add a recommendation" }));
    await chooseOption("Account", "Savings", card(1));
    await chooseOption("What to do", "Change to this portfolio", card(1));
    await chooseOption("Portfolio", "Balanced model. States: Balanced, Growth", card(1));
    fireEvent.click(card(1).getByRole("checkbox", { name: "Help with a first home for a niece" }));
    type("Why", "Smaller falls.", card(1));
    type("What the change means", "Shares are sold.", card(1));
    type("Extra care taken", "We met twice.");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(recordRoute(reviewId)));
    expect(await sentBody(requests, "POST", recordsPath)).toEqual({
      title: "A new plan",
      scope: { text: "One account.", limits: null, explainedOn: "2026-12-20" },
      replaces: null,
      changeFromEarlier: null,
      recommendations: [
        {
          accountId: savingsAccountId,
          action: "Change",
          portfolioId: balancedId,
          goalIds: [homeGoalId],
          reasons: "Smaller falls.",
          benefits: null,
          risks: null,
          alternatives: null,
          whatChanges: "Shares are sold.",
          departureReason: null,
        },
      ],
      projections: [],
      otherAdvice: null,
      conduct: { conflicts: null, extraCare: "We met twice." },
    });
  });

  it("sends an unfinished record as it is (AR14)", async () => {
    const { requests, router } = renderRecords(admin(), newPath, recordWorld([]), onCreate(() => json({ id: reviewId }, 201)));

    await screen.findByRole("button", { name: "Save" });
    expect(screen.getByText("You can save an unfinished record and give it later.")).toBeInTheDocument();
    type("Title", "Later");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(recordRoute(reviewId)));
    expect(await sentBody(requests, "POST", recordsPath)).toEqual({
      title: "Later",
      scope: null,
      replaces: null,
      changeFromEarlier: null,
      recommendations: [],
      projections: [],
      otherAdvice: null,
      conduct: null,
    });
  });

  it("offers an account once, Assign only for a new account, and the portfolio for Assign and Change (AR13)", async () => {
    renderRecords(admin(), newPath);

    await screen.findByRole("button", { name: "Save" });
    fireEvent.click(screen.getByRole("button", { name: "Add a recommendation" }));
    fireEvent.click(screen.getByRole("button", { name: "Add a recommendation" }));
    expect(card(1).getByLabelText("Account")).toHaveTextContent("A new account");
    expect(await options("What to do", card(1))).toEqual(["Assign this portfolio"]);
    await chooseOption("Account", "Savings", card(1));
    expect(await options("Account", card(2))).toEqual(["Travel", "A new account"]);
    expect(await options("What to do", card(1))).toEqual([
      "Assign this portfolio",
      "Keep the portfolio it has",
      "Change to this portfolio",
      "Take the portfolio off",
    ]);
    expect(card(1).queryByLabelText("What the change means")).not.toBeInTheDocument();

    await chooseOption("What to do", "Keep the portfolio it has", card(1));
    expect(card(1).queryByLabelText("Portfolio")).not.toBeInTheDocument();
    await chooseOption("What to do", "Take the portfolio off", card(1));
    expect(card(1).queryByLabelText("Portfolio")).not.toBeInTheDocument();
    expect(card(1).getByLabelText("What the change means")).toBeInTheDocument();
    await chooseOption("What to do", "Change to this portfolio", card(1));
    expect(card(1).getByLabelText("Portfolio")).toBeInTheDocument();
    // Back to a new account, the action is Assign again.
    await chooseOption("Account", "A new account", card(1));
    expect(card(1).getByLabelText("What to do")).toHaveTextContent("Assign this portfolio");

    fireEvent.click(screen.getByRole("button", { name: "Remove recommendation 2" }));
    expect(screen.queryByRole("group", { name: "Recommendation 2" })).not.toBeInTheDocument();
  });

  it("lists every active portfolio in the order of the read with what the firm states for it, and chooses none (AR13, AR24)", async () => {
    // A customer whose profile only the second portfolio names: neither the order nor the choice follows it.
    const current = { ...riskProfile().current!, profile: "Balanced" };
    renderRecords(admin(), newPath, recordWorld([], { riskProfile: riskProfile({ current }) }));

    await screen.findByRole("button", { name: "Save" });
    fireEvent.click(screen.getByRole("button", { name: "Add a recommendation" }));
    expect(card(1).getByText("The customer's risk profile: Balanced.")).toBeInTheDocument();
    expect(card(1).getByLabelText("Portfolio")).toHaveTextContent(/^$/);
    expect(await options("Portfolio", card(1))).toEqual([
      "Growth 80/20. States: Growth",
      "Balanced model. States: Balanced, Growth",
      "Income model. States no risk profile",
    ]);
    // The form works out no profile match (AR14).
    expect(screen.queryByText(/Your firm (states|does not state) this portfolio/)).not.toBeInTheDocument();
  });

  it("says that the customer has no risk profile, and shows no goals when the fact find has none (AR14)", async () => {
    renderRecords(admin(), newPath, recordWorld([], { riskProfile: noRiskProfile(), factFind: noFactFind() }));

    await screen.findByRole("button", { name: "Save" });
    fireEvent.click(screen.getByRole("button", { name: "Add a recommendation" }));
    expect(card(1).getByText("The customer has no risk profile.")).toBeInTheDocument();
    expect(card(1).queryByText("Serves the goals")).not.toBeInTheDocument();
  });

  it("keeps an account and a portfolio that are no longer offered, and drops a goal that left the fact find", async () => {
    const stored = openRecord({
      recommendations: [
        recommendation({
          account: { id: reviewId, name: "Closed since", currency: "NZD" },
          action: "Change",
          portfolio: portfolios[3],
          goals: [
            { id: secondRecommendationId, name: null },
            { id: homeGoalId, name: "Help with a first home for a niece" },
          ],
        }),
      ],
    });
    const { requests } = renderRecords(admin(), editPath, recordWorld([stored], { factFind: factFind({ version: 2 }) }), onSave(() => new Response(null, { status: 204 })));

    await screen.findByRole("button", { name: "Save" });
    expect(card(1).getByLabelText("Account")).toHaveTextContent("Closed since");
    expect(card(1).getByLabelText("Portfolio")).toHaveTextContent("Retired model (not active). States: Growth");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "PUT", `${recordsPath}/${openId}`)).toHaveLength(1));
    expect(await sentBody(requests, "PUT", `${recordsPath}/${openId}`)).toMatchObject({
      recommendations: [{ accountId: reviewId, portfolioId: retiredId, goalIds: [homeGoalId] }],
    });
  });

  it("asks what the advice changes only with an earlier record, and offers those in force (AR11, AR12)", async () => {
    const replaced = { ...givenRecord({ title: "Replaced", replacedBy: { id: givenId, title: "Later", givenOn: "2026-12-29" } }), id: reviewId };
    renderRecords(admin(), `${newPath}?replaces=${givenId}`, recordWorld([givenRecord(), replaced, openRecord()]));

    expect(await screen.findByLabelText("What this changes of the earlier advice")).toBeInTheDocument();
    expect(await options("Replaces", screen)).toEqual(["Nothing", "Investing your savings for retirement of 2026-12-29"]);
    await chooseOption("Replaces", "Nothing");
    expect(screen.queryByLabelText("What this changes of the earlier advice")).not.toBeInTheDocument();
  });

  it("shows a refusal at its field and keeps what was typed (AR15)", async () => {
    const errors = {
      Title: ["Title is required."],
      Scope: ["ExplainedOn must be a day."],
      Recommendations: ["PortfolioId of a recommendation is required for Assign and Change."],
      OtherAdvice: ["OtherAdvice is too long."],
      Conduct: ["Conduct is too long."],
      Replaces: ["Replaces must be a given record of the customer."],
    };
    const { router } = renderRecords(admin(), newPath, recordWorld([]), onCreate(() => problem(400, { title: "Validation", errors })));

    await screen.findByRole("button", { name: "Save" });
    type("Title", "Typed");
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("Title is required.")).toBeInTheDocument();
    for (const [message] of Object.values(errors)) {
      expect(screen.getByText(message)).toBeInTheDocument();
    }
    expect(screen.getByLabelText("Title")).toHaveValue("Typed");
    expect(router.state.location.pathname).toBe(newPath);
  });

  describe("a 409 of the save (AR15)", () => {
    /** The form with "Mine" typed and refused once: another person saved a title and no recommendation in the meantime. */
    async function refusedOnce() {
      const world = recordWorld([openRecord()]);
      let refused = false;
      const rendered = renderRecords(admin(), editPath, world, onSave(() => {
        if (refused) {
          return new Response(null, { status: 204 });
        }
        refused = true;
        world.records = [openRecord({ title: "Written by another", recommendations: [], rowVersion: "AAAAAAAAC9E=" })];
        return problem(409, { title: "Conflict", code: "stale_row_version" });
      }));
      await screen.findByRole("button", { name: "Save" });
      type("Title", "Mine");
      fireEvent.click(screen.getByRole("button", { name: "Save" }));
      expect(await screen.findByText(savedByAnother)).toBeInTheDocument();
      return rendered;
    }

    const bodiesOf = (requests: Request[]) =>
      Promise.all(requestsTo(requests, "PUT", `${recordsPath}/${openId}`).map((request) => request.json()));

    it("keeps what was typed and saves nothing until the person has chosen", async () => {
      const { requests } = await refusedOnce();

      expect(screen.getByLabelText("Title")).toHaveValue("Mine");
      await waitFor(() => expect(screen.getByRole("button", { name: loadTheirs })).toBeEnabled());
      expect(screen.getByRole("button", { name: "Save" })).toBeDisabled();
      fireEvent.submit(screen.getByLabelText("Title").closest("form") as HTMLFormElement);
      expect(requestsTo(requests, "PUT", `${recordsPath}/${openId}`)).toHaveLength(1);
    });

    it("writes over the other version after Keep mine, with the row version of that one and no id that it lacks", async () => {
      const { requests, router } = await refusedOnce();

      await waitFor(() => expect(screen.getByRole("button", { name: keepMine })).toBeEnabled());
      fireEvent.click(screen.getByRole("button", { name: keepMine }));
      expect(screen.queryByText(savedByAnother)).not.toBeInTheDocument();
      expect(screen.getByLabelText("Title")).toHaveValue("Mine");
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      await waitFor(() => expect(router.state.location.pathname).toBe(recordRoute(openId)));
      const [first, second] = await bodiesOf(requests);
      expect([first.title, first.rowVersion, second.title, second.rowVersion]).toEqual(["Mine", "AAAAAAAAC2E=", "Mine", "AAAAAAAAC9E="]);
      expect(first.recommendations[0]).toHaveProperty("id");
      expect(second.recommendations).toHaveLength(first.recommendations.length);
      expect(second.recommendations[0]).not.toHaveProperty("id");
    });

    it("puts the other version in the form after Load, and saves that with what is typed next", async () => {
      const { requests, router } = await refusedOnce();

      await waitFor(() => expect(screen.getByRole("button", { name: loadTheirs })).toBeEnabled());
      fireEvent.click(screen.getByRole("button", { name: loadTheirs }));
      expect(screen.getByLabelText("Title")).toHaveValue("Written by another");
      expect(screen.queryByText("Recommendation 1")).not.toBeInTheDocument();
      expect(screen.queryByText(savedByAnother)).not.toBeInTheDocument();
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      await waitFor(() => expect(router.state.location.pathname).toBe(recordRoute(openId)));
      const [, second] = await bodiesOf(requests);
      expect([second.title, second.rowVersion, second.recommendations]).toEqual(["Written by another", "AAAAAAAAC9E=", []]);
    });

    it("offers to read again when the other version could not be read", async () => {
      let answers = false;
      let refused = false;
      const { requests } = renderRecords(admin(), editPath, recordWorld([openRecord()]), (request) => {
        if (request.method === "PUT") {
          refused = true;
          return problem(409, { title: "Conflict", code: "stale_row_version" });
        }
        return refused && !answers && request.url.endsWith(`${recordsPath}/${openId}`) ? problem(500, { title: "Error" }) : undefined;
      });
      await screen.findByRole("button", { name: "Save" });
      fireEvent.click(screen.getByRole("button", { name: "Save" }));

      const again = await screen.findByRole("button", { name: "Read it again" });
      expect(screen.queryByRole("button", { name: keepMine })).not.toBeInTheDocument();
      expect(screen.getByRole("button", { name: "Save" })).toBeDisabled();
      answers = true;
      fireEvent.click(again);
      await waitFor(() => expect(screen.getByRole("button", { name: keepMine })).toBeEnabled());
      expect(requestsTo(requests, "PUT", `${recordsPath}/${openId}`)).toHaveLength(1);
    });
  });

  it("shows the sentence and no form for a record that was given (AR15)", async () => {
    renderRecords(admin(), recordRoute(givenId, "/edit"));

    expect(await screen.findByText("This record was given and cannot be changed.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
  });

  it("returns on Cancel to the page of the record, or to the tab for a new one, and sends nothing", async () => {
    const { router, requests } = renderRecords(admin(), editPath, recordWorld([openRecord()]));

    fireEvent.click(await screen.findByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(router.state.location.pathname).toBe(recordRoute(openId)));
    await router.navigate(newPath);
    fireEvent.click(await screen.findByRole("button", { name: "Cancel" }));
    await waitFor(() => expect(router.state.location.pathname).toBe(advicePath));
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it.each([newPath, editPath])("says on %s to a ComplianceOfficer that the role reads, and sends no call of the form (AR22)", async (path) => {
    const { requests } = renderRecords(officer(), path);

    expect(await screen.findByText("Your role reads this and does not change it.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Save" })).not.toBeInTheDocument();
    expect(sent(requests).filter((call) => /advice-records|fact-find|risk-profile|portfolios/.test(call))).toEqual([]);
  });

  it("offers no twenty-first recommendation", async () => {
    const twenty = Array.from({ length: 19 }, (_, index) =>
      recommendation({ id: `00000000-0000-4000-8000-0000000000${10 + index}`, portfolio: portfolios.find((item) => item.id === incomeId)! }),
    );
    renderRecords(admin(), editPath, recordWorld([openRecord({ recommendations: twenty })]));

    fireEvent.click(await screen.findByRole("button", { name: "Add a recommendation" }, { timeout: 15_000 }));
    expect(screen.getByRole("group", { name: "Recommendation 20" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Add a recommendation" })).not.toBeInTheDocument();
  }, 30_000);
});
