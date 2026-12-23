import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { beforeEach, describe, expect, it } from "vitest";
import { admin, advicePath, customerId, noFactFind, noRiskProfile, officer, sentBody } from "@/test/advice";
import {
  dollarAccountId,
  elsewhereAccountId,
  givenId,
  givenRecord,
  goalProjection,
  homeGoalId,
  openId,
  openRecord,
  projectionResult,
  recordRoute,
  recordsPath,
  recordWorld,
  renderRecords,
  retireGoalId,
  savingsAccountId,
} from "@/test/adviceRecords";
import { chooseOption, openSelect } from "@/test/chooseOption";
import { json, problem, requestsTo, stubBrowser } from "@/test/fees";

const newPath = `${advicePath}/records/new`;
const editPath = recordRoute(openId, "/edit");
const previewPath = `/users/customers/${customerId}/goal-projections/preview`;

const estimates = "These are estimates, not promises. They show what the money named below may come to if every assumption holds.";
const workedOutNow = "Worked out now. It is worked out again, and kept, when the record is given.";

const onWrite = (answer: () => Response) => (request: Request) =>
  request.method !== "GET" && request.url.includes(recordsPath) ? answer() : undefined;
const onPreview = (answer: () => Response) => (request: Request) => (request.url.endsWith(previewPath) ? answer() : undefined);

function projection(number: number) {
  return within(screen.getByRole("group", { name: `Projection ${number}` }));
}

function type(label: string, value: string, scope: Pick<typeof screen, "getByLabelText"> = screen) {
  fireEvent.change(scope.getByLabelText(label), { target: { value } });
}

async function options(label: string, scope: Pick<typeof screen, "getByLabelText">) {
  await openSelect(label, scope);
  const names = (await screen.findAllByRole("option")).map((option) => option.textContent);
  fireEvent.keyDown(screen.getByRole("listbox"), { key: "Escape" });
  await waitFor(() => expect(screen.queryByRole("listbox")).not.toBeInTheDocument());
  return names;
}

function checkboxes(number: number) {
  return projection(number)
    .queryAllByRole("checkbox")
    .map((box) => (box as HTMLInputElement).labels?.[0]?.textContent);
}

async function addProjection() {
  fireEvent.click(await screen.findByRole("button", { name: "Add a projection" }));
}

describe("the projections in the form of a record (adviser-portal-advice-records AR29, AR30)", () => {
  beforeEach(() => stubBrowser(newPath));

  it("sends each projection as it was typed, with the whole document (AR29)", async () => {
    const { requests } = renderRecords(admin(), newPath, recordWorld([]), onWrite(() => json({ id: givenId }, 201)));

    await addProjection();
    type("Title", "A plan");
    await chooseOption("Goal", "Retire at 65, by 2051-06-30", projection(1));
    fireEvent.click(projection(1).getByRole("checkbox", { name: "Shares elsewhere" }));
    type("Other money that counts", "50,000.50", projection(1));
    type("Added each year", "6000", projection(1));
    await chooseOption("Assume the return of", "Growth: 4.5 % a year", projection(1));
    type("Spent over this many years", "25", projection(1));
    await addProjection();
    await chooseOption("Goal", "Help with a first home for a niece, no target date", projection(2));
    await chooseOption("Currency", "USD", projection(2));
    fireEvent.click(projection(2).getByRole("checkbox", { name: "Dollars" }));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "POST", recordsPath)).toHaveLength(1));
    expect(await sentBody(requests, "POST", recordsPath)).toMatchObject({
      title: "A plan",
      projections: [
        {
          goalId: retireGoalId,
          currency: "NZD",
          accountIds: [elsewhereAccountId],
          otherAmount: 50000.5,
          contributionPerYear: 6000,
          returnProfile: "Growth",
          spendingYears: 25,
        },
        {
          goalId: homeGoalId,
          currency: "USD",
          accountIds: [dollarAccountId],
          otherAmount: null,
          contributionPerYear: null,
          returnProfile: null,
          spendingYears: null,
        },
      ],
    });
  });

  it("sends back what it read, unchanged (AR29)", async () => {
    const stored = openRecord({ projections: [goalProjection(), goalProjection({ goal: { ...goalProjection().goal, id: homeGoalId }, accounts: [], spendingYears: null })] });
    const { requests } = renderRecords(admin(), editPath, recordWorld([stored]), onWrite(() => new Response(null, { status: 204 })));

    fireEvent.click(await screen.findByRole("button", { name: "Save" }));

    await waitFor(() => expect(requestsTo(requests, "PUT", `${recordsPath}/${openId}`)).toHaveLength(1));
    const inputs = { currency: "NZD", otherAmount: 30000, contributionPerYear: 6000, returnProfile: "Growth" };
    expect(await sentBody(requests, "PUT", `${recordsPath}/${openId}`)).toMatchObject({
      projections: [
        { ...inputs, goalId: retireGoalId, accountIds: [savingsAccountId], spendingYears: 25 },
        { ...inputs, goalId: homeGoalId, accountIds: [], spendingYears: null },
      ],
    });
  });

  it("offers a goal and an account once, accounts of either custody mode in the currency, and chooses no return (AR29)", async () => {
    renderRecords(admin(), newPath, recordWorld([]));

    await addProjection();
    expect(await options("Goal", projection(1))).toEqual([
      "Retire at 65, by 2051-06-30",
      "Help with a first home for a niece, no target date",
    ]);
    expect(projection(1).getByLabelText("Currency")).toHaveTextContent("NZD");
    expect(checkboxes(1)).toEqual(["Savings", "Travel", "Shares elsewhere"]);
    expect(projection(1).getByText("The customer's risk profile: Balanced.")).toBeInTheDocument();
    expect(projection(1).getByLabelText("Assume the return of")).toHaveTextContent(/^$/);
    expect(await options("Assume the return of", projection(1))).toEqual(["Defensive: 1.5 % a year", "Growth: 4.5 % a year"]);
    expect(projection(1).getByText("Money that is in none of these accounts, such as savings the customer will pay in.")).toBeInTheDocument();
    expect(projection(1).getByText("The customer said they can put aside 6,000 NZD a year.")).toBeInTheDocument();

    await chooseOption("Goal", "Retire at 65, by 2051-06-30", projection(1));
    fireEvent.click(projection(1).getByRole("checkbox", { name: "Savings" }));
    await addProjection();
    expect(await options("Goal", projection(2))).toEqual(["Help with a first home for a niece, no target date"]);
    expect(checkboxes(2)).toEqual(["Travel", "Shares elsewhere"]);
    // Every goal of the fact find has its projection.
    expect(screen.queryByRole("button", { name: "Add a projection" })).not.toBeInTheDocument();

    await chooseOption("Currency", "USD", projection(1));
    expect(checkboxes(1)).toEqual(["Dollars"]);
    expect(projection(1).queryByText(/can put aside/)).not.toBeInTheDocument();
    expect(checkboxes(2)).toEqual(["Savings", "Travel", "Shares elsewhere"]);

    fireEvent.click(screen.getByRole("button", { name: "Remove projection 2" }));
    expect(screen.queryByRole("group", { name: "Projection 2" })).not.toBeInTheDocument();
  });

  it("offers no projection without a goal, and says so (AR29)", async () => {
    renderRecords(admin(), newPath, recordWorld([], { factFind: noFactFind() }));

    expect(await screen.findByText("A projection is of a goal, and the fact find has none.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Add a projection" })).not.toBeInTheDocument();
  });

  it("says that the customer has no risk profile above the returns (AR29)", async () => {
    renderRecords(admin(), newPath, recordWorld([], { riskProfile: noRiskProfile() }));

    await addProjection();
    expect(projection(1).getByText("The customer has no risk profile.")).toBeInTheDocument();
  });

  it("keeps what can no longer be chosen in sight: the goal, the account and the return (AR29)", async () => {
    const gone = goalProjection({
      goal: { id: givenId, name: null, amount: null, targetDate: null },
      accounts: [{ id: givenId, name: "Closed since", value: 0, complete: true }],
      returnProfile: "Balanced",
      missing: ["Goal", "Account", "Return"],
      result: null,
    });
    renderRecords(admin(), editPath, recordWorld([openRecord({ projections: [gone] })]));

    await screen.findByRole("button", { name: "Save" });
    expect(projection(1).getByLabelText("Goal")).toHaveTextContent("A goal that is no longer on the fact find");
    expect(projection(1).getByRole("checkbox", { name: "Closed since (no longer open)" })).toBeChecked();
    expect(projection(1).getByLabelText("Assume the return of")).toHaveTextContent("Balanced: no return assumed");
  });

  it("keeps an account that was closed in sight when another goal is chosen, since a save still sends it (AR29)", async () => {
    const stored = goalProjection({ accounts: [{ id: givenId, name: "Closed since", value: 0, complete: true }], missing: ["Account"], result: null });
    renderRecords(admin(), editPath, recordWorld([openRecord({ projections: [stored] })]));

    await screen.findByRole("button", { name: "Save" });
    await chooseOption("Goal", "Help with a first home for a niece, no target date", projection(1));

    expect(projection(1).getByRole("checkbox", { name: "Closed since (no longer open)" })).toBeChecked();
  });

  it("shows a refusal over the section and keeps what was typed (AR29)", async () => {
    const message = "ReturnProfile of a projection is required.";
    renderRecords(admin(), newPath, recordWorld([]), onWrite(() => problem(400, { title: "Validation", errors: { Projections: [message] } })));

    await addProjection();
    type("Title", "A plan");
    type("Added each year", "100", projection(1));
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText(message)).toBeInTheDocument();
    expect(projection(1).getByLabelText("Added each year")).toHaveValue("100");
  });

  it("sends nothing while an amount is no number, and says where (AR29)", async () => {
    const { requests } = renderRecords(admin(), newPath, recordWorld([]));

    await addProjection();
    type("Title", "A plan");
    type("Other money that counts", "a lot", projection(1));
    expect(projection(1).getByText("Enter a number.")).toBeInTheDocument();
    expect(projection(1).getByRole("button", { name: "Work it out" })).toBeDisabled();
    fireEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("A projection holds something that is not a number.")).toBeInTheDocument();
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it("works a projection out on the server, shows the answer until something changes, and saves nothing (AR30)", async () => {
    const { requests } = renderRecords(admin(), newPath, recordWorld([]), onPreview(() => json(goalProjection())));

    await addProjection();
    await chooseOption("Goal", "Retire at 65, by 2051-06-30", projection(1));
    type("Other money that counts", "50000", projection(1));
    await chooseOption("Assume the return of", "Growth: 4.5 % a year", projection(1));
    expect(screen.queryByText(workedOutNow)).not.toBeInTheDocument();
    fireEvent.click(projection(1).getByRole("button", { name: "Work it out" }));

    expect(await projection(1).findByText(workedOutNow)).toBeInTheDocument();
    expect(projection(1).getByText(estimates)).toBeInTheDocument();
    expect(projection(1).getByText("About 326,000 NZD on that day, in today's money.")).toBeInTheDocument();
    expect(projection(1).getByText("The assumptions are those of your firm, version 3.")).toBeInTheDocument();
    expect(await sentBody(requests, "POST", previewPath)).toEqual({
      goalId: retireGoalId,
      currency: "NZD",
      accountIds: [],
      otherAmount: 50000,
      contributionPerYear: null,
      returnProfile: "Growth",
      spendingYears: null,
    });
    expect(requests.filter((request) => request.method !== "GET")).toHaveLength(1);

    type("Other money that counts", "60000", projection(1));
    expect(projection(1).queryByText(workedOutNow)).not.toBeInTheDocument();
  });

  it("shows the words of what stops the figures, and a refusal at its field (AR30)", async () => {
    let refused = true;
    renderRecords(admin(), newPath, recordWorld([]), onPreview(() =>
      refused
        ? problem(400, { title: "Validation", errors: { OtherAmount: ["OtherAmount is too large."], Projection: ["Name some money."] } })
        : json(goalProjection({ missing: ["TargetDate"], result: null })),
    ));

    await addProjection();
    fireEvent.click(projection(1).getByRole("button", { name: "Work it out" }));
    expect(await projection(1).findByText("OtherAmount is too large.")).toBeInTheDocument();
    expect(projection(1).getByText("Name some money.")).toBeInTheDocument();

    refused = false;
    fireEvent.click(projection(1).getByRole("button", { name: "Work it out" }));
    expect(await projection(1).findByText("The goal has no target date from 1 to 100 years ahead")).toBeInTheDocument();
    expect(projection(1).queryByText("OtherAmount is too large.")).not.toBeInTheDocument();
    expect(projection(1).queryByText(/on that day, in today's money/)).not.toBeInTheDocument();
  });
});

describe("the projections on the page of a record (adviser-portal-advice-records AR31)", () => {
  beforeEach(() => stubBrowser(recordRoute(givenId)));

  const asItIsNow = "As it is now. It is fixed when the record is given.";

  async function block() {
    return within((await screen.findByRole("heading", { name: "What this may lead to" })).parentElement!);
  }

  function rows(table: HTMLElement) {
    return within(table)
      .getAllByRole("row")
      .map((row) => [...row.querySelectorAll("th,td")].map((cell) => cell.textContent));
  }

  it("shows a kept projection with its sentences, its table and its assumptions", async () => {
    const shares = { id: elsewhereAccountId, name: "Shares elsewhere", value: 1000.5, complete: false };
    const kept = goalProjection({ accounts: [...goalProjection().accounts, shares] });
    renderRecords(admin(), recordRoute(givenId), recordWorld([givenRecord({ projections: [kept] })]));

    const shown = await block();
    for (const text of [
      estimates,
      "About 326,000 NZD on that day, in today's money.",
      "Spent over 25 years from then, that would be about 270 NZD a week, in today's money.",
      "The customer said this goal needs 400,000 NZD in today's money. The estimate is 74,000 NZD below that.",
      "Worked out on 2026-12-29 from:",
      "The assumptions are those of your firm, version 3.",
      "Our investment committee's view.",
      "An assumed return is after fees and tax, as your firm estimates them. No fee and no tax is taken off beside it.",
    ]) {
      expect(shown.getByText(text)).toBeInTheDocument();
    }
    expect(shown.getByText(/such as New Zealand Superannuation\.$/)).toBeInTheDocument();
    expect(shown.getByText(/the result may be much lower or higher\.$/)).toBeInTheDocument();
    expect(shown.getByRole("heading", { name: "Retire at 65, by 2051-12-29" })).toBeInTheDocument();
    expect(rows(shown.getByRole("table"))).toEqual([
      ["Counted or assumed", "Figure"],
      ["In the account Savings", "20,000 NZD"],
      ["In the account Shares elsewhere", "1,000.50 NZDThis leaves out holdings that had no price on that day."],
      ["Other money that counts", "30,000 NZD"],
      ["Starting amount", "50,000 NZD"],
      ["Added each year", "6,000 NZD, rising by 3.5 % a year"],
      ["Years", "25"],
      ["Assumed return", "4.5 % a year, the return your firm assumes for the risk profile Growth"],
      ["Assumed inflation", "2 % a year"],
      ["Assumed return while the money is spent", "2.5 % a year"],
    ]);
    expect(shown.queryByText(asItIsNow)).not.toBeInTheDocument();
  });

  it.each([
    ["Reaches", 26000, "The customer said this goal needs 400,000 NZD in today's money. The estimate is 26,000 NZD above that."],
    ["Reaches", 0, "The customer said this goal needs 400,000 NZD in today's money. The estimate equals that."],
    ["OtherCurrency", null, "The customer gave the amount of this goal in NZD. It is not compared with this estimate."],
    ["NoAmount", null, null],
  ])("compares in one sentence for %s and %s", async (comparison, difference, sentence) => {
    const kept = goalProjection({ otherAmount: null, contributionPerYear: 0, spendingYears: null, result: { ...projectionResult, comparison, difference, weekly: null } });
    renderRecords(admin(), recordRoute(givenId), recordWorld([givenRecord({ projections: [kept] })]));

    const shown = await block();
    if (sentence) {
      expect(shown.getByText(sentence)).toBeInTheDocument();
    } else {
      expect(shown.queryByText(/^The customer (said|gave)/)).not.toBeInTheDocument();
    }
    expect(shown.queryByText(/a week/)).not.toBeInTheDocument();
    expect(rows(shown.getByRole("table")).map(([label]) => label)).toEqual([
      "Counted or assumed", "In the account Savings", "Starting amount", "Years", "Assumed return", "Assumed inflation",
    ]);
  });

  it("says of a record in preparation that it is as it is now, names the gaps, and does not let it be given", async () => {
    const lacking = goalProjection({
      goal: { id: homeGoalId, name: null, amount: null, targetDate: null },
      missing: ["Goal", "TargetDate", "Account", "Return", "StartingAmount"],
      result: null,
    });
    renderRecords(admin(), recordRoute(openId), recordWorld([openRecord({ projections: [goalProjection(), lacking] })]));

    const words = [
      "The goal is no longer on the fact find",
      "The goal has no target date from 1 to 100 years ahead",
      "An account is no longer open",
      "The firm assumes no return for this risk profile",
      "The starting amount is below zero",
    ];
    const shown = await block();
    expect(shown.getByText(asItIsNow)).toBeInTheDocument();
    expect(shown.getByRole("heading", { name: "A goal that is no longer on the fact find" })).toBeInTheDocument();
    expect(shown.getAllByRole("listitem").map((item) => item.textContent)).toEqual(words);
    expect(shown.getAllByRole("table")).toHaveLength(1);
    const needed = within(screen.getByRole("heading", { name: "Before this record can be given" }).parentElement!);
    expect(needed.getAllByRole("listitem").map((item) => item.textContent)).toEqual(
      words.map((word) => `Projection 2, a goal that is no longer on the fact find: ${word}`),
    );
    expect(screen.getByRole("button", { name: "Give" })).toBeDisabled();
  });

  it("names the version once for all, and under each when they differ", async () => {
    const four = goalProjection({
      goal: { ...goalProjection().goal, id: homeGoalId, name: "A house" },
      result: { ...projectionResult, assumptions: { ...projectionResult.assumptions, version: 4, basis: null } },
    });
    renderRecords(admin(), recordRoute(givenId), recordWorld([givenRecord({ projections: [goalProjection(), four] })]));

    expect((await block()).getAllByText(/^The assumptions are those of your firm, version/).map((line) => line.textContent)).toEqual([
      "The assumptions are those of your firm, version 3.",
      "The assumptions are those of your firm, version 4.",
    ]);
  });

  it("shows the block to a ComplianceOfficer, and none for a record with no projection", async () => {
    const world = recordWorld([givenRecord({ projections: [goalProjection()] }), openRecord()]);
    const { router } = renderRecords(officer(), recordRoute(givenId), world);

    expect((await block()).getByText("About 326,000 NZD on that day, in today's money.")).toBeInTheDocument();
    await router.navigate(recordRoute(openId));
    expect(await screen.findByRole("heading", { name: "A first plan" })).toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "What this may lead to" })).not.toBeInTheDocument();
  });
});
