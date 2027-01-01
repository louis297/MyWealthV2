import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { problem } from "@/test/fees";
import { firstMix, laterMixId, mixesCall, mixInEffect, pendingMix, renderUpdates, U, updatedFund } from "@/test/fundUpdates";
import { F, noContent, page, requestsOf, sentTo, tableRows } from "@/test/managedFunds";
import { addDays, utcDate } from "@/shared/time/days";

const tab = `${U}/target-mix`;
const rowsMessage = "Rows must list each asset category at most once, each with a whole percentage from 1 to 100, and the percentages must add up to 100.";
const rangeMessage = "A range needs both Min and Max, each a whole percentage from 0 to 100, with Min not above Percent and Percent not above Max. Only a row with a range may have a Percent of 0.";
const created = () => Response.json({ id: "m-9" }, { status: 201 });
const input = (category: string, column: "Target" | "Lowest" | "Highest") => screen.getByLabelText(`${category}: ${column} %`) as HTMLInputElement;
const values = (category: string) => (["Target", "Lowest", "Highest"] as const).map((column) => input(category, column).value);
function fill(category: string, ...typed: string[]) {
  (["Target", "Lowest", "Highest"] as const).forEach((column, place) => {
    if (typed[place] !== undefined) {
      fireEvent.change(input(category, column), { target: { value: typed[place] } });
    }
  });
}
const lines = () => screen.findByRole("table", { name: "Asset categories" });
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));
const from = (day: string) => fireEvent.change(screen.getByLabelText("From"), { target: { value: day } });
const firstSentence = "The first target mix holds from the fund's first day, 2027-02-01, also for the quarter ends that have passed. It is in effect at once and cannot be changed or removed afterwards.";

describe("The form of a target investment mix (adviser-portal-fund-update UP30)", () => {
  it("has one line for each of the nine asset categories, and none for Unknown", async () => {
    renderUpdates(`${tab}/new`, { [mixesCall]: page([]) });

    expect(tableRows(await lines()).map(([category]) => category)).toEqual([
      "Asset category", "Cash and cash equivalents", "New Zealand fixed interest", "International fixed interest", "Australasian equities", "International equities",
      "Listed property", "Unlisted property", "Commodities", "Other",
    ]);
    expect(tableRows(await lines())[0]).toEqual(["Asset category", "Target %", "Lowest %", "Highest %"]);
    expect(screen.getByText(
      "A mix takes effect on its day and cannot be changed from then on. A range is a limit of the fund as your firm states it; a mix with ranges is checked each day from the day it takes effect. A Fund Update prints the lines with a target above 0, and no range. None of these values is a rule of law: set them to your firm's governing document.",
    )).toBeInTheDocument();
  });

  it("has no From for the first mix, and asks once before it sends it", async () => {
    const { requests, router } = renderUpdates(`${tab}/new`, { [mixesCall]: page([]), [`POST ${mixesCall}`]: created });

    await lines();
    expect(screen.queryByLabelText("From")).not.toBeInTheDocument();
    expect(screen.getByText(firstSentence)).toBeInTheDocument();
    expect(values("Listed property")).toEqual(["", "", ""]);
    fill("Listed property", "100");
    save();
    const dialog = screen.getByRole("dialog", { name: "State this as the target mix from the fund's first day?" });
    expect(within(dialog).getByText("It cannot be changed or removed afterwards.")).toBeInTheDocument();
    expect(requestsOf(requests, "POST", mixesCall)).toHaveLength(0);
    fireEvent.click(within(dialog).getByRole("button", { name: "State the target mix" }));
    await waitFor(() => expect(router.state.location.pathname).toBe(tab));
    expect(await sentTo(requests, "POST", mixesCall)).toEqual({ rows: [{ category: "ListedProperty", percent: 100, min: null, max: null }] });
  });

  it("starts a later mix with the values of the mix of today, needs a day after today, and sends it without asking", async () => {
    const { requests, router } = renderUpdates(`${tab}/new`, {
      [mixesCall]: page([firstMix(), pendingMix()]), [`POST ${mixesCall}`]: created,
    });

    await lines();
    expect(values("Cash and cash equivalents")).toEqual(["10", "0", "20"]);
    expect(values("International fixed interest")).toEqual(["5", "", ""]);
    expect(values("Commodities")).toEqual(["0", "0", "5"]);
    expect(values("Other")).toEqual(["", "", ""]);
    expect(screen.queryByText(firstSentence)).not.toBeInTheDocument();
    expect(screen.getByLabelText("From")).toHaveAttribute("min", addDays(utcDate(), 1));
    from("2029-01-01");
    save();
    await waitFor(() => expect(router.state.location.pathname).toBe(tab));
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(await sentTo(requests, "POST", mixesCall)).toEqual({ effectiveFrom: "2029-01-01", rows: firstMix().rows });
  });

  it.each([
    ["a Closed fund", "new", { [F]: updatedFund({ status: "Closed", isActive: false }), [mixesCall]: page([]) }],
    ["a mix that is in effect", `${laterMixId}/edit`, { [mixesCall]: page([]), [`${mixesCall}/${laterMixId}`]: pendingMix({ state: "InEffect" }) }],
  ])("goes to the tab for %s", async (_case, form, answers) => {
    const { router } = renderUpdates(`${tab}/${form}`, answers);

    await waitFor(() => expect(router.state.location.pathname).toBe(tab));
  });
});

describe("What the form of a mix sends (adviser-portal-fund-update UP31)", () => {
  it("sends a row for each line with a target above 0 or a range, and a percent of 0 for a range with no target", async () => {
    const { requests } = renderUpdates(`${tab}/new`, { [mixesCall]: page([]), [`POST ${mixesCall}`]: created });

    await lines();
    fill("International equities", "60", "50", "70");
    fill("Australasian equities", "40");
    fill("Commodities", "", "0", "5");
    fill("Other", "0");
    save();
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "State the target mix" }));
    await waitFor(async () => expect(await sentTo(requests, "POST", mixesCall)).toEqual({
      rows: [
        { category: "AustralasianEquities", percent: 40, min: null, max: null },
        { category: "InternationalEquities", percent: 60, min: 50, max: 70 },
        { category: "Commodities", percent: 0, min: 0, max: 5 },
      ],
    }));
  });

  it("sends a change of a pending mix whole, with its rowVersion", async () => {
    const call = `${mixesCall}/${laterMixId}`;
    const { requests, router } = renderUpdates(`${tab}/${laterMixId}/edit`, { [mixesCall]: page([]), [call]: pendingMix(), [`PUT ${call}`]: noContent });

    await lines();
    expect(screen.getByLabelText("From")).toHaveValue("2028-07-01");
    fill("Cash and cash equivalents", "15");
    fill("International equities", "85");
    from("2028-10-01");
    save();
    await waitFor(() => expect(router.state.location.pathname).toBe(tab));
    expect(await sentTo(requests, "PUT", call)).toEqual({
      effectiveFrom: "2028-10-01", rowVersion: "AAAN",
      rows: [{ category: "CashAndCashEquivalents", percent: 15, min: null, max: null }, { category: "InternationalEquities", percent: 85, min: 70, max: 90 }],
    });
  });
});

describe("What the form of a mix refuses (adviser-portal-fund-update UP32)", () => {
  it("shows the sum of the targets that are typed", async () => {
    renderUpdates(`${tab}/new`, { [mixesCall]: page([]) });

    await lines();
    expect(screen.getByText("Sum of the targets: 0%")).toBeInTheDocument();
    fill("Listed property", "60");
    fill("Other", "30", "20", "40");
    expect(screen.getByText("Sum of the targets: 90%")).toBeInTheDocument();
  });

  it.each([
    ["targets that do not add up to 100", [["Listed property", "60"], ["Other", "30"]], rowsMessage],
    ["no target at all", [], rowsMessage],
    ["a target above 100", [["Listed property", "101"]], rowsMessage],
    ["a target below 1 with no range", [["Listed property", "100"], ["Other", "-5"]], rowsMessage],
    ["a target that is no whole number", [["Listed property", "99.5"], ["Other", "0.5"]], rowsMessage],
    ["a target that is no number", [["Listed property", "100"], ["Other", "ten"]], rowsMessage],
    ["a range with one end", [["Listed property", "100", "90"]], rangeMessage],
    ["an end above 100", [["Listed property", "100", "90", "110"]], rangeMessage],
    ["an end that is no whole number", [["Listed property", "100", "90.5", "100"]], rangeMessage],
    ["a lowest above the target", [["Listed property", "60", "70", "80"], ["Other", "40"]], rangeMessage],
    ["a highest below the target", [["Listed property", "60", "40", "50"], ["Other", "40"]], rangeMessage],
    ["a range that does not hold 0 with no target", [["Listed property", "100"], ["Other", "", "5", "10"]], rangeMessage],
  ])("refuses %s before it sends, in the server's words", async (_case, typed, message) => {
    const { requests } = renderUpdates(`${tab}/new`, { [mixesCall]: page([]), [`POST ${mixesCall}`]: created });

    await lines();
    for (const [category, ...cells] of typed) {
      fill(category, ...cells);
    }
    save();
    expect(screen.getByText(message)).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(requests.filter((request) => request.method !== "GET")).toEqual([]);
  });

  it.each([
    ["at From", { EffectiveFrom: ["The fund already has a target investment mix from this date."] }],
    ["over the lines", { Rows: [rowsMessage] }],
    ["over the button", { "": ["The fund is closed."] }],
  ])("shows a refusal of the server %s, and keeps what was typed", async (_place, errors) => {
    renderUpdates(`${tab}/new`, { [mixesCall]: page([firstMix()]), [`POST ${mixesCall}`]: () => problem(400, { errors }) });

    await lines();
    from("2029-01-01");
    fill("Listed property", "10", "5", "15");
    save();
    const shown = await screen.findByText(Object.values(errors)[0][0]);
    if ("EffectiveFrom" in errors) {
      expect(shown.closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("From"));
    }
    expect(values("Listed property")).toEqual(["10", "5", "15"]);
  });

  it("shows a refusal of the first mix in the form, and not in the dialog", async () => {
    renderUpdates(`${tab}/new`, { [mixesCall]: page([]), [`POST ${mixesCall}`]: () => problem(400, { errors: { Rows: [rowsMessage] } }) });

    await lines();
    fill("Listed property", "100");
    save();
    fireEvent.click(within(screen.getByRole("dialog")).getByRole("button", { name: "State the target mix" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(screen.getByText(rowsMessage)).toBeInTheDocument();
  });

  it("opens the tab with the server's sentence when the mix has taken effect", async () => {
    const call = `${mixesCall}/${laterMixId}`;
    const { router } = renderUpdates(`${tab}/${laterMixId}/edit`, {
      [mixesCall]: page([firstMix()]), [call]: pendingMix(), [`PUT ${call}`]: () => problem(409, { code: "target_investment_mix_in_effect", detail: mixInEffect }),
    });

    await lines();
    save();
    await waitFor(() => expect(router.state.location.pathname).toBe(tab));
    expect(await screen.findByText(mixInEffect)).toBeInTheDocument();
  });

  it("starts again from the read when another person changed the mix", async () => {
    const call = `${mixesCall}/${laterMixId}`;
    let reads = 0;
    renderUpdates(`${tab}/${laterMixId}/edit`, {
      [mixesCall]: page([]), [call]: () => Response.json(++reads === 1 ? pendingMix() : pendingMix({ effectiveFrom: "2028-09-01", rowVersion: "AAAO" })),
      [`PUT ${call}`]: () => problem(409, { code: "stale_row_version" }),
    });

    await lines();
    from("2028-10-01");
    save();
    expect(await screen.findByText("Another person changed this mix. It is below as it is now.")).toBeInTheDocument();
    await waitFor(() => expect(screen.getByLabelText("From")).toHaveValue("2028-09-01"));
  });
});
