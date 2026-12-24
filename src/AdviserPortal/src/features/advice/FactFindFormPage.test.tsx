import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  admin,
  adviceWorld,
  advicePath,
  adviser,
  factFind,
  factFindPath,
  homeGoalId,
  noFactFind,
  renderAdvice,
  retireGoalId,
  sentBody,
} from "@/test/advice";
import { chooseOption } from "@/test/chooseOption";
import { problem, requestsTo, stubBrowser } from "@/test/fees";
import { fieldWidths } from "@/test/fieldWidths";
import { today } from "@/features/advice/adviceParts";

const formPath = `${advicePath}/fact-find/edit`;
const savedByAnother =
  "Someone saved this while you were writing, so yours is not saved. Load what they saved and lose what you typed, or keep yours: the next save then replaces theirs.";
const loadTheirs = "Load what they saved";
const keepMine = "Keep mine";

/** The answers of the write: 204, or what `answer` gives. */
function onSave(answer: () => Response = () => new Response(null, { status: 204 })) {
  return (request: Request) => (request.method === "PUT" ? answer() : undefined);
}

function part(name: string) {
  return within(screen.getByRole("group", { name }));
}

function save() {
  fireEvent.click(screen.getByRole("button", { name: "Save" }));
}

describe("the form of the fact find (adviser-portal-advice AV6, AV7)", () => {
  beforeEach(() => stubBrowser(formPath));

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it("sends the whole document as it was read, with the ids of the goals and the row version, and opens the tab (AV6)", async () => {
    const { router, requests } = renderAdvice(adviser(), formPath, adviceWorld(), onSave());

    await screen.findByRole("heading", { name: "Edit the fact find" });
    await screen.findByDisplayValue("Salary");
    save();

    await waitFor(() => expect(router.state.location.pathname).toBe(advicePath));
    const { situation, needs, experience, goals, rowVersion } = factFind();
    expect(await sentBody(requests, "PUT", factFindPath)).toEqual({ situation, needs, experience, goals, rowVersion });
  });

  it("starts with no part asked, gives a ticked part today's date and sends the others as null (AV6)", async () => {
    const { requests } = renderAdvice(admin(), formPath, adviceWorld({ factFind: noFactFind() }), onSave());

    await screen.findByRole("group", { name: "Needs" });
    for (const name of ["Financial situation", "Needs", "Investment experience", "Goals"]) {
      expect(part(name).getByRole("checkbox", { name: "Asked" })).not.toBeChecked();
      expect(part(name).queryByLabelText("The customer said this on")).not.toBeInTheDocument();
    }
    fireEvent.click(part("Needs").getByRole("checkbox", { name: "Asked" }));
    expect(part("Needs").getByLabelText("The customer said this on")).toHaveValue(today());
    fireEvent.change(part("Needs").getByLabelText("What the customer needs"), { target: { value: " Wants growth. " } });
    save();

    await waitFor(() => expect(requestsTo(requests, "PUT", factFindPath)).toHaveLength(1));
    expect(await sentBody(requests, "PUT", factFindPath)).toEqual({
      situation: null,
      needs: { statedOn: today(), text: "Wants growth." },
      experience: null,
      goals: null,
      rowVersion: null,
    });
  });

  it("never changes the day of a part that exists by itself (AV6)", async () => {
    const { requests } = renderAdvice(admin(), formPath, adviceWorld(), onSave());

    await screen.findByDisplayValue("Salary");
    fireEvent.change(part("Needs").getByLabelText("What the customer needs"), { target: { value: "Another text." } });
    save();

    await waitFor(() => expect(requestsTo(requests, "PUT", factFindPath)).toHaveLength(1));
    expect(await sentBody(requests, "PUT", factFindPath)).toMatchObject({ needs: { statedOn: "2026-12-28", text: "Another text." } });
  });

  it("adds and removes lines and goals; a new line starts in the currency of the firm and a new goal has no id (AV6)", async () => {
    const { requests } = renderAdvice(admin(), formPath, adviceWorld(), onSave());

    await screen.findByDisplayValue("Salary");
    const situation = part("Financial situation");
    fireEvent.click(situation.getByRole("button", { name: "Remove Home" }));
    fireEvent.click(situation.getByRole("button", { name: "Add a line" }));
    expect(situation.getAllByLabelText("Currency").at(-1)).toHaveTextContent("NZD");
    fireEvent.change(situation.getAllByLabelText("What").at(-1)!, { target: { value: "Rent" } });
    fireEvent.change(situation.getAllByLabelText("Amount").at(-1)!, { target: { value: "24,500.50" } });
    fireEvent.change(situation.getByLabelText("Can put aside in a year"), { target: { value: "" } });

    const goals = part("Goals");
    fireEvent.click(goals.getByRole("button", { name: "Remove Retire at 65" }));
    fireEvent.click(goals.getByRole("button", { name: "Add a goal" }));
    fireEvent.change(goals.getAllByLabelText("Goal").at(-1)!, { target: { value: "A trip" } });
    fireEvent.change(goals.getAllByLabelText("By").at(-1)!, { target: { value: "2028-07-01" } });
    save();

    await waitFor(() => expect(requestsTo(requests, "PUT", factFindPath)).toHaveLength(1));
    const body = (await sentBody(requests, "PUT", factFindPath)) as {
      situation: { lines: { name: string }[]; savingsPerYear: unknown };
      goals: { items: unknown[] };
    };
    expect(body.situation.lines.map((line) => line.name)).toEqual([
      "Salary",
      "Living costs and mortgage payments",
      "Savings at the bank",
      "Mortgage",
      "Rent",
    ]);
    expect(body.situation.lines.at(-1)).toEqual({ kind: "Income", name: "Rent", amount: 24500.5, currency: "NZD" });
    expect(body.situation.savingsPerYear).toBeNull();
    expect(body.goals.items).toEqual([
      { ...factFind().goals!.items[1], id: homeGoalId },
      { name: "A trip", amount: null, targetDate: "2028-07-01", importance: "Important" },
    ]);
    expect(JSON.stringify(body)).not.toContain(retireGoalId);
  });

  it("sends the kind and the currency chosen for a line, and the importance chosen for a goal (AV6)", async () => {
    const one = factFind({
      situation: { statedOn: "2026-12-23", lines: [{ kind: "Asset", name: "Boat", amount: 9000, currency: "NZD" }], savingsPerYear: null, note: null },
      goals: { statedOn: "2026-12-28", items: [factFind().goals!.items[0]] },
    });
    const { requests } = renderAdvice(admin(), formPath, adviceWorld({ factFind: one }), onSave());

    await screen.findByDisplayValue("Boat");
    await chooseOption("Kind", "Debt", part("Financial situation"));
    await chooseOption("Currency", "USD", part("Financial situation"));
    await chooseOption("Importance", "Nice to have", part("Goals"));
    save();

    await waitFor(() => expect(requestsTo(requests, "PUT", factFindPath)).toHaveLength(1));
    expect(await sentBody(requests, "PUT", factFindPath)).toMatchObject({
      situation: { lines: [{ kind: "Debt", name: "Boat", amount: 9000, currency: "USD" }] },
      goals: { items: [{ id: retireGoalId, importance: "NiceToHave" }] },
    });
  });

  it("asks before a part that holds something is unticked, and keeps it on Cancel (AV6)", async () => {
    const confirm = vi.spyOn(window, "confirm").mockReturnValueOnce(false).mockReturnValueOnce(true);
    const { requests } = renderAdvice(admin(), formPath, adviceWorld(), onSave());

    await screen.findByDisplayValue("Salary");
    fireEvent.click(part("Goals").getByRole("checkbox", { name: "Asked" }));
    expect(confirm).toHaveBeenCalledWith("This removes what is written in this part.");
    expect(part("Goals").getByDisplayValue("Retire at 65")).toBeInTheDocument();

    fireEvent.click(part("Goals").getByRole("checkbox", { name: "Asked" }));
    expect(part("Goals").queryByDisplayValue("Retire at 65")).not.toBeInTheDocument();
    save();

    await waitFor(() => expect(requestsTo(requests, "PUT", factFindPath)).toHaveLength(1));
    expect(await sentBody(requests, "PUT", factFindPath)).toMatchObject({ goals: null });
  });

  it("does not ask when the part holds nothing", async () => {
    const confirm = vi.spyOn(window, "confirm");
    renderAdvice(admin(), formPath, adviceWorld({ factFind: noFactFind() }));

    await screen.findByRole("group", { name: "Needs" });
    fireEvent.click(part("Needs").getByRole("checkbox", { name: "Asked" }));
    fireEvent.click(part("Needs").getByRole("checkbox", { name: "Asked" }));
    expect(confirm).not.toHaveBeenCalled();
    expect(part("Needs").getByRole("checkbox", { name: "Asked" })).not.toBeChecked();
  });

  // A form of that many rows is slow to draw while other files run beside this one.
  it("offers no fifty-first line", { timeout: 30_000 }, async () => {
    const lines = Array.from({ length: 49 }, (_, index) => ({ kind: "Asset", name: `Thing ${index}`, amount: 1, currency: "NZD" }));
    const situation = { statedOn: "2026-12-23", lines, savingsPerYear: null, note: null };
    renderAdvice(admin(), formPath, adviceWorld({ factFind: factFind({ situation, goals: null }) }));

    await screen.findByDisplayValue("Thing 0", {}, { timeout: 15_000 });
    fireEvent.click(screen.getByRole("button", { name: "Add a line" }));
    expect(screen.queryByRole("button", { name: "Add a line" })).not.toBeInTheDocument();
  });

  it("offers no twenty-first goal", { timeout: 30_000 }, async () => {
    const items = Array.from({ length: 19 }, (_, index) => ({
      id: `00000000-0000-4000-8000-0000000000${10 + index}`,
      name: `Goal ${index}`,
      amount: null,
      targetDate: null,
      importance: "Important",
    }));
    renderAdvice(
      admin(),
      formPath,
      adviceWorld({ factFind: factFind({ situation: null, goals: { statedOn: "2026-12-23", items } }) }),
    );

    await screen.findByDisplayValue("Goal 0", {}, { timeout: 15_000 });
    fireEvent.click(screen.getByRole("button", { name: "Add a goal" }));
    expect(screen.queryByRole("button", { name: "Add a goal" })).not.toBeInTheDocument();
  });

  it("shows a refusal at its part by its key, and keeps what was typed (AV7)", async () => {
    renderAdvice(admin(), formPath, adviceWorld(), onSave(() =>
      problem(400, {
        title: "Validation",
        errors: {
          Lines: ["Amount of a line is required."],
          SavingsPerYear: ["Amount of SavingsPerYear is required."],
          Needs: ["Needs.Text is required."],
          Goals: ["Name of a goal is required."],
        },
      }),
    ));

    await screen.findByDisplayValue("Salary");
    fireEvent.change(screen.getByDisplayValue("Salary"), { target: { value: "Wages" } });
    save();

    expect(await part("Financial situation").findByText("Amount of a line is required.")).toBeInTheDocument();
    expect(part("Financial situation").getByText("Amount of SavingsPerYear is required.")).toBeInTheDocument();
    expect(part("Needs").getByText("Needs.Text is required.")).toBeInTheDocument();
    expect(part("Goals").getByText("Name of a goal is required.")).toBeInTheDocument();
    expect(screen.getByDisplayValue("Wages")).toBeInTheDocument();
  });

  describe("a 409 of the save (AV7)", () => {
    /** The form with "Wages" typed and refused once: another person wrote the needs again and other goals in the meantime. */
    async function refusedOnce() {
      let stale = true;
      const world = adviceWorld();
      const { requests } = renderAdvice(admin(), formPath, world, (request) => {
        if (request.method !== "PUT") {
          return undefined;
        }
        if (!stale) {
          return new Response(null, { status: 204 });
        }
        stale = false;
        const goals = factFind().goals!;
        world.factFind = factFind({
          rowVersion: "AAAAAAAACCC=",
          needs: { statedOn: "2026-12-22", text: "Written by another." },
          goals: { ...goals, items: [{ ...goals.items[0], id: "another-goal" }] },
        });
        return problem(409, { title: "Conflict", code: "stale_row_version" });
      });
      await screen.findByDisplayValue("Salary");
      fireEvent.change(screen.getByDisplayValue("Salary"), { target: { value: "Wages" } });
      save();
      expect(await screen.findByText(savedByAnother)).toBeInTheDocument();
      expect(screen.getByDisplayValue("Wages")).toBeInTheDocument();
      await waitFor(() => expect(screen.getByRole("button", { name: loadTheirs })).toBeEnabled());
      expect(screen.getByRole("button", { name: "Save" })).toBeDisabled();
      expect(requestsTo(requests, "PUT", factFindPath)).toHaveLength(1);
      return requests;
    }

    async function secondSave(requests: Request[]) {
      save();
      await waitFor(() => expect(requestsTo(requests, "PUT", factFindPath)).toHaveLength(2));
      return requestsTo(requests, "PUT", factFindPath)[1].json();
    }

    it("writes over the other version after Keep mine, with the row version of that one and no id that it lacks", async () => {
      const requests = await refusedOnce();

      fireEvent.click(screen.getByRole("button", { name: keepMine }));
      expect(screen.queryByText(savedByAnother)).not.toBeInTheDocument();

      const second = await secondSave(requests);
      expect(second).toMatchObject({
        rowVersion: "AAAAAAAACCC=",
        situation: { lines: [{ name: "Wages" }, {}, {}, {}, {}] },
        needs: { text: factFind().needs!.text },
      });
      expect(second.goals.items).toHaveLength(factFind().goals!.items.length);
      for (const goal of second.goals.items) {
        expect(goal).not.toHaveProperty("id");
      }
    });

    it("puts the other version in the form after Load", async () => {
      const requests = await refusedOnce();

      fireEvent.click(screen.getByRole("button", { name: loadTheirs }));
      expect(screen.queryByText(savedByAnother)).not.toBeInTheDocument();
      expect(screen.getByDisplayValue("Salary")).toBeInTheDocument();
      expect(screen.getByDisplayValue("Written by another.")).toBeInTheDocument();

      expect(await secondSave(requests)).toMatchObject({
        rowVersion: "AAAAAAAACCC=",
        situation: { lines: [{ name: "Salary" }, {}, {}, {}, {}] },
        needs: { text: "Written by another." },
        goals: { items: [{ id: "another-goal" }] },
      });
    });
  });

  it("returns to the tab on Cancel and sends nothing (AV7)", async () => {
    const { router, requests } = renderAdvice(admin(), formPath);

    await screen.findByDisplayValue("Salary");
    fireEvent.click(screen.getByRole("button", { name: "Cancel" }));

    await waitFor(() => expect(router.state.location.pathname).toBe(advicePath));
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it("gives an amount, a currency and a day a short field (adviser-portal-control-widths CW2)", async () => {
    renderAdvice(admin(), formPath, adviceWorld({ factFind: factFind({ goals: null, situation: { ...factFind().situation!, lines: [factFind().situation!.lines[0]] } }) }));

    await screen.findByDisplayValue("Salary");
    expect(fieldWidths(screen.getByRole("group", { name: "Financial situation" }))).toEqual([
      ["The customer said this on", "short"],
      ["Kind", "standard"],
      ["What", "standard"],
      ["Amount", "short"],
      ["Currency", "short"],
      ["Can put aside in a year", "short"],
      ["Currency of what they put aside", "short"],
      ["Anything else about their situation", "full"],
    ]);
  });
});
