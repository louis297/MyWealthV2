import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { json, problem } from "@/test/fees";
import { F, fund, noContent, pathOf, queriesTo, renderFund, requestsOf, sentTo } from "@/test/managedFunds";
import { check, checksCall, errorId, errorPath, errorsPath, fundWithUnit, pricingError, sameCheck } from "@/test/pricingErrors";

const fresh = `${errorsPath}/new`;
const edit = `${errorPath}/edit`;
const figure = "Net asset value the day should have had, in NZD";
const words = { cause: "Cause", foundOn: "Found on", notice: "What the notice tells a unit holder (optional)" };
const type = (label: string, value: string, row = 0) => fireEvent.change(screen.getAllByLabelText(label)[row], { target: { value } });
const values = (label: string) => screen.getAllByLabelText<HTMLInputElement>(label).map((input) => input.value);
const click = (name: string, row = 0) => fireEvent.click(screen.getAllByRole("button", { name })[row]);
const form = () => screen.findByLabelText(words.cause);
const filledSentence =
  "Filled in from a price check made now: the net asset value of each day as the books stand now. Change a figure where your firm states another.";

describe("The form of a new pricing error (adviser-portal-fund-pricing-errors PE8)", () => {
  it("sends the whole body, and opens the page of the error", async () => {
    const { requests, router } = renderFund(fresh, {
      [F]: fundWithUnit(), [`POST ${errorsPath}`]: () => json({ id: errorId }, 201), [errorPath]: pricingError(),
    });

    await form();
    expect(screen.getByRole("heading", { level: 2, name: "Record a pricing error" })).toBeInTheDocument();
    type(words.cause, " A consolidation was entered late. ");
    type(words.foundOn, "2026-12-28");
    type("Day", "2026-12-21");
    type(figure, "1102160");
    click("Add a day");
    type("Day", "2026-12-22", 1);
    type(figure, "1121550.5", 1);
    click("Save");

    await waitFor(() => expect(router.state.location.pathname).toBe(errorPath));
    expect(await sentTo(requests, "POST", errorsPath)).toEqual({
      cause: "A consolidation was entered late.",
      foundOn: "2026-12-28",
      noticeText: null,
      days: [{ date: "2026-12-21", correctNetAssetValue: 1102160 }, { date: "2026-12-22", correctNetAssetValue: 1121550.5 }],
    });
  });

  it("removes a row, and keeps the last one", async () => {
    renderFund(fresh, { [F]: fundWithUnit() });

    await form();
    expect(screen.queryByRole("button", { name: "Remove" })).not.toBeInTheDocument();
    type("Day", "2026-12-21");
    click("Add a day");
    type("Day", "2026-12-22", 1);
    click("Remove");
    expect(values("Day")).toEqual(["2026-12-22"]);
    expect(screen.queryByRole("button", { name: "Remove" })).not.toBeInTheDocument();
  });

  it("says what each field is, and what saving does", async () => {
    renderFund(fresh, { [F]: fundWithUnit() });

    await form();
    for (const sentence of [
      "The nature and the cause of the error, in your firm's words. It is printed on the Pricing Error Report as written.",
      "The day your firm became aware of the error.",
      "Printed on the notice of each account that got too little, as written. It is needed before the error is proposed as material.",
      "Each day is a pricing day whose price is published and whose dealing is done. The figure is one net asset value, after the fund charges of the day.",
      "Saving works the error out: the correct price of each day, its size beside the threshold of the fund, every instruction dealt at those prices, and what each account got too little or too much. A draft posts nothing and tells nobody. The published prices are not changed.",
    ]) {
      expect(screen.getByText(sentence)).toBeInTheDocument();
    }
    expect(screen.queryByText(filledSentence)).not.toBeInTheDocument();
  });

  it("sends an empty form, and shows each 400 at its field, at its row or over the button", async () => {
    const { requests } = renderFund(fresh, {
      [F]: fundWithUnit(),
      [`POST ${errorsPath}`]: () =>
        problem(400, {
          errors: {
            Cause: ["No cause."], FoundOn: ["No day found."], NoticeText: ["Too long."], Days: ["Too few days."], "Days[1].Date": ["Not a pricing day."],
            "Days[0].CorrectNetAssetValue": ["Not above 0."], "": ["The fund has no unit."],
          },
        }),
    });

    await form();
    click("Add a day");
    click("Save");

    await screen.findByText("No cause.");
    const part = (message: string) => screen.getByText(message).closest("[data-slot=form-part]");
    expect(part("No cause.")).toContainElement(screen.getByLabelText(words.cause));
    expect(part("No day found.")).toContainElement(screen.getByLabelText(words.foundOn));
    expect(part("Too long.")).toContainElement(screen.getByLabelText(words.notice));
    expect(part("Not a pricing day.")).toContainElement(screen.getAllByLabelText("Day")[1]);
    expect(part("Not above 0.")).toContainElement(screen.getAllByLabelText(figure)[0]);
    expect(within(screen.getByRole("group", { name: "Days" })).getByText("Too few days.")).toBeInTheDocument();
    expect(screen.getByText("The fund has no unit.")).toBeInTheDocument();
    expect(await sentTo(requests, "POST", errorsPath)).toEqual({
      cause: "", foundOn: null, noticeText: null, days: [{ date: null, correctNetAssetValue: null }, { date: null, correctNetAssetValue: null }],
    });
  });
});

describe("The form opened from a price check (adviser-portal-fund-pricing-errors PE9)", () => {
  it("has a row for each day, filled in from the one check call of their range", async () => {
    const { requests } = renderFund(`${fresh}?days=2026-12-22,2026-12-18,2026-12-21`, {
      [F]: fundWithUnit(),
      [checksCall]: {
        items: [
          sameCheck({ date: "2026-12-18", checkedNetAssetValue: 1100000.5 }),
          check({ date: "2026-12-19", checkedNetAssetValue: 1 }),
          check({ date: "2026-12-21", complete: false, checkedPrice: null, checkedNetAssetValue: 2 }),
          check({ date: "2026-12-22" }),
        ],
      },
    });

    await form();
    expect(values("Day")).toEqual(["2026-12-18", "2026-12-21", "2026-12-22"]);
    expect(values(figure)).toEqual(["1100000.5", "", "1102160"]);
    expect(screen.getByText(filledSentence)).toBeInTheDocument();
    expect(queriesTo(requests, checksCall)).toEqual([{ from: "2026-12-18", to: "2026-12-22" }]);
  });

  it.each([
    ["the check fails", "2026-12-21", () => problem(500, {}), 1],
    ["the check leaves the day out", "2026-12-21", () => json({ items: [] }), 1],
    ["the days are more than 31 days apart", "2026-11-01,2026-12-21", () => json({ items: [] }), 0],
  ])("leaves the figures empty when %s", async (_what, days, answer, calls) => {
    const { requests } = renderFund(`${fresh}?days=${days}`, { [F]: fundWithUnit(), [checksCall]: answer });

    await form();
    expect(values("Day")).toEqual(days.split(","));
    expect(values(figure).every((value) => value === "")).toBe(true);
    expect(screen.queryByText(filledSentence)).not.toBeInTheDocument();
    expect(queriesTo(requests, checksCall)).toHaveLength(calls);
  });

  it("asks for no second check when the error is saved", async () => {
    const { requests, router } = renderFund(`${fresh}?days=2026-12-22`, {
      [F]: fundWithUnit(), [checksCall]: { items: [check()] }, [`POST ${errorsPath}`]: () => json({ id: errorId }, 201), [errorPath]: pricingError(),
    });

    await form();
    click("Save");

    await waitFor(() => expect(router.state.location.pathname).toBe(errorPath));
    await waitFor(() => expect(queriesTo(requests, F).length).toBeGreaterThan(1));
    expect(queriesTo(requests, checksCall)).toHaveLength(1);
  });

  it("shows no correct price and no deal before the save", async () => {
    const { requests } = renderFund(`${fresh}?days=2026-12-22`, { [F]: fundWithUnit(), [checksCall]: { items: [check()] } });

    await form();
    expect(screen.queryByText(/1\.1005/)).not.toBeInTheDocument();
    expect(screen.queryByRole("table")).not.toBeInTheDocument();
    expect(requests.map(pathOf).filter((path) => path.startsWith(`${F}/`))).toEqual([checksCall]);
  });
});

describe("The form of a pricing error that exists (adviser-portal-fund-pricing-errors PE8, PE10)", () => {
  it("changes a draft with its rowVersion", async () => {
    const { requests, router } = renderFund(edit, { [F]: fundWithUnit(), [errorPath]: pricingError(), [`PUT ${errorPath}`]: noContent });

    await form();
    expect(screen.getByLabelText(words.cause)).toHaveValue("A consolidation was entered three days late.");
    expect(screen.getByLabelText(words.foundOn)).toHaveValue("2026-12-28");
    expect(screen.getByLabelText(words.notice)).toHaveValue("One holding of the fund was counted at too high a value.");
    expect(values("Day")).toEqual(["2026-12-21", "2026-12-22"]);
    expect(values(figure)).toEqual(["1102160", "1121550"]);
    click("Remove");
    click("Save");

    await waitFor(() => expect(router.state.location.pathname).toBe(errorPath));
    expect(await sentTo(requests, "PUT", errorPath)).toEqual({
      cause: "A consolidation was entered three days late.",
      foundOn: "2026-12-28",
      noticeText: "One holding of the fund was counted at too high a value.",
      days: [{ date: "2026-12-22", correctNetAssetValue: 1121550 }],
      rowVersion: "AAAR",
    });
  });

  it("starts again from the error as it is now after a 409", async () => {
    let changed = false;
    const { requests } = renderFund(edit, {
      [F]: fundWithUnit(),
      [errorPath]: () => json(changed ? pricingError({ cause: "Another cause.", rowVersion: "AAAS" }) : pricingError()),
      [`PUT ${errorPath}`]: () => {
        changed = true;
        return problem(409, { code: "stale_row_version" });
      },
    });

    await form();
    type(words.cause, "My words.");
    click("Save");

    expect(await screen.findByText("Another person changed this pricing error. It is below as it is now.")).toBeInTheDocument();
    await waitFor(() => expect(screen.getByLabelText(words.cause)).toHaveValue("Another cause."));
    click("Save");
    await waitFor(() => expect(requestsOf(requests, "PUT", errorPath)).toHaveLength(2));
    expect(JSON.parse(await requestsOf(requests, "PUT", errorPath)[1].clone().text())).toMatchObject({ rowVersion: "AAAS" });
  });

  it("goes to the page of an error that cannot be changed", async () => {
    const { router } = renderFund(edit, { [F]: fundWithUnit(), [errorPath]: pricingError({ status: "Proposed", allowed: ["Withdraw", "Approve"] }) });

    await waitFor(() => expect(router.state.location.pathname).toBe(errorPath));
  });

  it.each([
    ["the new form on a Closed fund", fresh, fundWithUnit({}, { status: "Closed", isActive: false })],
    ["the edit form on a Closed fund", edit, fundWithUnit({}, { status: "Closed", isActive: false })],
    ["the new form on a fund with no unit", fresh, fund({ unit: null })],
  ])("goes to the list from %s", async (_what, path, ofFund) => {
    const { router } = renderFund(path, { [F]: ofFund, [errorPath]: pricingError() });

    await waitFor(() => expect(router.state.location.pathname).toBe(errorsPath));
  });
});
