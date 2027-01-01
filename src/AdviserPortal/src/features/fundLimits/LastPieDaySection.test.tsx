import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import { renderTax, settingsCall, T, taxedFund, taxSettings } from "@/test/fundTax";
import { F, fundName, noContent, requestsOf, sentTo } from "@/test/managedFunds";

const lastDayCall = `${settingsCall}/last-day`;
const stated = { multiRatePieTo: "2029-03-31", lastDayStatedBy: { id: "u-2", name: "Robin Admin" }, lastDayStatedAt: "2028-05-19T01:30:00Z" };
const render = (settings: Record<string, unknown> = {}, answers: Record<string, unknown> = {}, me = feeUser()) =>
  renderTax(T, { [F]: taxedFund({ multiRatePieTo: settings.multiRatePieTo ?? null }), [settingsCall]: taxSettings(settings), ...answers }, me);
const section = async () => (await screen.findByRole("heading", { level: 2, name: "Last PIE day" })).closest("section") as HTMLElement;
const buttons = (root: HTMLElement) => within(root).queryAllByRole("button").map((button) => button.textContent);
const state = "State the last PIE day";
const change = "Change the last PIE day";
const takeAway = "Take the last PIE day away";

async function open(name: string) {
  fireEvent.click(within(await section()).getByRole("button", { name }));
  return screen.findByRole("dialog");
}
const press = (dialog: HTMLElement, name: string) => fireEvent.click(within(dialog).getByRole("button", { name }));
const type = (dialog: HTMLElement, value: string) => fireEvent.change(within(dialog).getByLabelText("Last PIE day"), { target: { value } });

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2028-05-20T20:00:00Z"));
});
afterEach(() => vi.useRealTimers());

describe("The section Last PIE day (adviser-portal-fund-limits FL25)", () => {
  const never = "The platform never writes this day. No check, breach or quarter end ends the tax of a fund.";

  it("says that no last day is stated", async () => {
    render();

    const root = await section();
    expect(within(root).getByText("No last PIE day is stated: the income and the tax of the fund have no last day.")).toBeInTheDocument();
    expect(within(root).getByText(never)).toBeInTheDocument();
  });

  it("names the day that is stated, who stated it and when, and that it can still be changed", async () => {
    render(stated);

    const root = await section();
    expect(within(root).getByText("Last PIE day: 2029-03-31")).toBeInTheDocument();
    expect(within(root).getByText("Stated by Robin Admin, 2028-05-19 13:30")).toBeInTheDocument();
    expect(within(root).getByText("Until that day has passed it can be changed or taken away.")).toBeInTheDocument();
    expect(within(root).getByText(never)).toBeInTheDocument();
  });

  it("says that the tax has ended, and what can no longer be written", async () => {
    render({ ...stated, multiRatePieTo: "2028-05-19", ended: true });

    const root = await section();
    expect(within(root).getByText("Last PIE day: 2028-05-19")).toBeInTheDocument();
    expect(within(root).getByText(
      "Ended: the last PIE day has passed. The tax settings of this fund cannot be written again, and the platform has no way to state this fund as a multi-rate PIE again. The IRD number can still be changed.",
    )).toBeInTheDocument();
    expect(within(root).queryByText("Until that day has passed it can be changed or taken away.")).not.toBeInTheDocument();
    expect(within(root).getByText(never)).toBeInTheDocument();
  });

  it("is last on the tab, and is not there for a fund with no tax settings", async () => {
    const { unmount } = render();
    await section();
    expect(screen.getAllByRole("heading", { level: 2 }).at(-1)).toHaveTextContent("Last PIE day");
    unmount();

    renderTax(T, { [F]: taxedFund({ multiRatePieFrom: null, incomeThrough: null }) });
    expect(await screen.findByText("This fund has no tax settings. The platform works out no income for it.")).toBeInTheDocument();
    expect(screen.queryByRole("heading", { level: 2, name: "Last PIE day" })).not.toBeInTheDocument();
  });
});

describe("The actions of the last PIE day (adviser-portal-fund-limits FL26)", () => {
  const closed = { status: "Closed", isActive: false };

  it.each([
    ["with no day", {}, {}, feeUser(), [state]],
    ["with a day", stated, {}, feeUser(), [change, takeAway]],
    ["with pending settings", { state: "Pending", multiRatePieFrom: "2028-06-01" }, {}, feeUser(), [state]],
    ["once the day has passed", { ...stated, multiRatePieTo: "2028-05-19", ended: true }, {}, feeUser(), []],
    ["of a Closed fund", stated, closed, feeUser(), []],
    ["for a ComplianceOfficer", stated, {}, officer(), []],
  ])("are those that can be taken %s", async (_case, settings, fund, me, offered) => {
    render(settings, { [F]: taxedFund({ multiRatePieTo: null, ...fund }) }, me);

    expect(buttons(await section())).toEqual(offered);
  });

  it.each([[state, {}, ""], [change, stated, "2029-03-31"]])("says in the dialog of %s what the day does and what cannot be undone", async (name, settings, start) => {
    render(settings);

    const dialog = await open(name);
    expect(within(dialog).getAllByRole("listitem").map((item) => item.textContent)).toEqual([
      `With this day your firm states that ${fundName} is a multi-rate PIE through that day, and not after it.`,
      "The income of the fund and its attribution to the unit holders are worked out through that day, and for no day after it.",
      "The last tax quarter of the fund ends on that day. It is worked out, released and applied as any quarter, and no quarter follows it.",
      "The tax year that holds that day is final when that last quarter is applied. Its statements and its files wait for it.",
      "From the day after, the platform checks no investor requirement, and the open breaches of the two requirements are ended.",
      "A fund update of a later quarter counts no tax after that day, and says so in a note.",
      "The fund is valued, priced, dealt in and charged as before. The platform tells no unit holder and nobody outside, and works out nothing else that the Act may ask of a fund that stops being a PIE.",
      "What cannot be undone: until that day has passed you can change it or take it away. Once it has passed it stays, the tax settings cannot be written again, and the fund cannot be stated as a multi-rate PIE again on the platform.",
    ]);
    expect(within(dialog).getByLabelText("Last PIE day")).toHaveValue(start);
  });

  it.each([
    ["today, for settings in effect", {}, "2028-05-20"],
    ["the first day of settings that are not in effect yet", { state: "Pending", multiRatePieFrom: "2028-06-01" }, "2028-06-01"],
  ])("offers no day before %s", async (_case, settings, first) => {
    render(settings);

    const field = within(await open(state)).getByLabelText("Last PIE day");
    expect([field.getAttribute("type"), field.getAttribute("min"), field.getAttribute("max")]).toEqual(["date", first, null]);
  });
});

describe("What the dialogs of the last PIE day send (adviser-portal-fund-limits FL27)", () => {
  it.each([[state, {}], [change, stated]])("%s sends the day with the rowVersion of the tax settings, and reads the settings and the fund again", async (name, settings) => {
    const { requests } = render(settings, { [`PUT ${lastDayCall}`]: noContent });

    const dialog = await open(name);
    type(dialog, "");
    press(dialog, name);
    expect(within(dialog).getByText("Give the last PIE day.")).toBeInTheDocument();
    expect(requestsOf(requests, "PUT", lastDayCall)).toHaveLength(0);

    type(dialog, "2029-06-30");
    press(dialog, name);
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "PUT", lastDayCall)).toEqual({ multiRatePieTo: "2029-06-30", rowVersion: "AAAT" });
    await waitFor(() => expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(2));
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
  });

  it("takes the day away with null, after one sentence and with no field", async () => {
    const { requests } = render(stated, { [`PUT ${lastDayCall}`]: noContent });

    const dialog = await open(takeAway);
    expect(within(dialog).getByText("The fund is stated as a multi-rate PIE with no last day again. Its income and its tax go on as before.")).toBeInTheDocument();
    expect(within(dialog).queryByLabelText("Last PIE day")).not.toBeInTheDocument();
    press(dialog, takeAway);
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "PUT", lastDayCall)).toEqual({ multiRatePieTo: null, rowVersion: "AAAT" });
  });

  it("shows a 400 at the field and one under the empty key over the buttons", async () => {
    render({}, { [`PUT ${lastDayCall}`]: () => problem(400, { errors: { MultiRatePieTo: ["MultiRatePieTo cannot be before today (UTC)."], "": ["The fund is closed."] } }) });

    const dialog = await open(state);
    type(dialog, "2028-05-01");
    press(dialog, state);
    expect(await within(dialog).findByText("MultiRatePieTo cannot be before today (UTC).")).toBeInTheDocument();
    expect(within(dialog).getByText("The fund is closed.")).toBeInTheDocument();
  });

  it("closes after a 404, reads the fund and its settings again, and is gone with the settings", async () => {
    let removed = false;
    const { requests } = render({}, {
      [F]: () => json(taxedFund(removed ? { multiRatePieFrom: null, incomeThrough: null } : {})),
      [`PUT ${lastDayCall}`]: () => {
        removed = true;
        return new Response("", { status: 404 });
      },
    });

    const dialog = await open(state);
    type(dialog, "2029-03-31");
    press(dialog, state);
    await waitFor(() => expect(screen.queryByRole("heading", { level: 2, name: "Last PIE day" })).not.toBeInTheDocument());
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
  });

  it("shows the detail of settings that have ended in the dialog, and offers no action after it", async () => {
    let ended = false;
    render(stated, {
      [settingsCall]: () => json(taxSettings(ended ? { ...stated, multiRatePieTo: "2028-05-19", ended: true } : stated)),
      [`PUT ${lastDayCall}`]: () => {
        ended = true;
        return problem(409, { code: "fund_tax_settings_ended", detail: "The last PIE day of the fund has passed." });
      },
    });

    const dialog = await open(change);
    press(dialog, change);
    expect(await within(dialog).findByText("The last PIE day of the fund has passed.")).toBeInTheDocument();
    await waitFor(() => expect(screen.getByText(/^Ended: the last PIE day has passed\./)).toBeInTheDocument());
    press(dialog, "Cancel");
    expect(buttons(await section())).toEqual([]);
  });

  it("closes after a 409 of a changed rowVersion, reads the settings again and says so", async () => {
    let read = 0;
    const { requests } = render({}, {
      [settingsCall]: () => json(taxSettings(read++ === 0 ? {} : { ...stated, rowVersion: "AAAU" })),
      [`PUT ${lastDayCall}`]: () => problem(409, { code: "stale_row_version" }),
    });

    const dialog = await open(state);
    type(dialog, "2029-03-31");
    press(dialog, state);
    expect(await screen.findByText("Another person changed the tax settings. Check them and try again.")).toBeInTheDocument();
    expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
    expect(await screen.findByText("Last PIE day: 2029-03-31")).toBeInTheDocument();
    expect(requestsOf(requests, "GET", settingsCall)).toHaveLength(2);
  });
});
