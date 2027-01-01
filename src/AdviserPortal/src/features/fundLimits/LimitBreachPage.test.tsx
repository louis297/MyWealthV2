import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { officer } from "@/test/complianceOfficer";
import { feeUser, json, problem } from "@/test/fees";
import {
  assessment, breachCall, breachOf, breachPath, breachRow, endedBreach, fewInvestors, L, largeInvestor, limitedFund, openRecorded, recordedBreach, renderLimits,
} from "@/test/fundLimits";
import { F, noContent, requestsOf, sentTo } from "@/test/managedFunds";

type Breach = { id: string };
const waits = "text-status-attention-foreground";
const render = (breach: Breach, answers: Record<string, unknown> = {}, me = feeUser()) =>
  renderLimits(breachPath(breach), { [breachCall(breach)]: breach, ...answers }, me);
/** The grid of the breach, by its labels. */
const grid = async () => {
  const main = (await screen.findByText("Net asset value on the first day")).closest("dl") as HTMLElement;
  return Object.fromEntries([...main.children].map((item) => [item.querySelector("dt")!.textContent, item.querySelector("dd")!.textContent]));
};
const actions = () => [...document.querySelectorAll<HTMLElement>("[data-slot=breach-actions] a, [data-slot=breach-actions] button")].map((item) => item.textContent);

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2028-05-20T20:00:00Z"));
});
afterEach(() => vi.useRealTimers());

describe("The page of a breach (adviser-portal-fund-limits FL9)", () => {
  it("shows a measured breach that ended with its range, its measures and a link to the check of its first and last day", async () => {
    render(endedBreach());

    expect(await grid()).toEqual({
      Group: "Investment policy limit", Source: "Measured by the platform", Status: "EndedA check read the limit inside its range again.",
      "First day": "2028-05-08", "Last day": "2028-05-11", Days: "4 day(s)Calendar days. A day that could not be checked is not counted.",
      Found: "The check that found it was stored 2028-05-10 14:31.", "Net asset value on the first day": "871,159.75 NZD", "Range on the first day": "35% to 50%",
      Measured: "First 50.19%Furthest from the range 50.70%Last 50.53%",
    });
    expect(screen.getByRole("heading", { level: 2, name: "Australasian equities, share of the assets" })).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "2028-05-08" })).toHaveAttribute("href", `${L}/checks/2028-05-08`);
    expect(screen.getByRole("link", { name: "2028-05-11" })).toHaveAttribute("href", `${L}/checks/2028-05-11`);
    expect(screen.getByRole("link", { name: "All breaches" })).toHaveAttribute("href", L);
  });

  it("says of an open measured breach which day a check read it outside last, and that a check ends it", async () => {
    render(breachOf(fewInvestors(), { netAssetValueOnFirstDay: null }));

    expect(await grid()).toMatchObject({
      Group: "PIE requirement", Status: "Open", "Last day": "2028-05-14, the last day a check read it outside", "Net asset value on the first day": "Not available",
      "Range on the first day": "At least 20", Measured: "First 5Furthest from the range 4Last 9",
    });
    expect(screen.getByText("The platform ends this breach when a check reads the limit inside its range. No person ends it.")).toBeInTheDocument();
  });

  it("shows a recorded breach with its title, its description and who recorded it, and no range, no measure and no link to a check", async () => {
    render(openRecorded());

    expect(await grid()).toEqual({
      Group: "PIE requirement", Source: "Recorded by a person", Status: "Open", "First day": "2028-05-02", "Last day": "Not ended",
      Days: "15 day(s)Calendar days. A day that could not be checked is not counted.", Found: "Recorded by Alex Admin, 2028-05-16 13:20",
      "Net asset value on the first day": "871,159.75 NZD", Title: "Shareholding in KORU Limited above 20%",
      Description: "The fund holds 21% of the shares of KORU Limited.",
    });
    expect(screen.queryByRole("link", { name: "2028-05-02" })).not.toBeInTheDocument();
    expect(screen.queryByText(/^The platform ends this breach/)).not.toBeInTheDocument();
  });

  it.each([
    ["a range that is gone", breachRow({ endReason: "LimitRemoved" }), "The target investment mix has no range for this category any more."],
    [
      "a number of investors that is checked no more", fewInvestors({ status: "Ended", endReason: "LimitRemoved" }),
      "The fund is not checked against this requirement any more: its last PIE day has passed.",
    ],
    [
      "a largest investor that is checked no more", largeInvestor({ status: "Ended", endReason: "LimitRemoved" }),
      "The fund is not checked against this requirement any more: its last PIE day has passed.",
    ],
    ["a person", recordedBreach({ status: "Ended", endReason: "ByPerson", lastDay: "2028-05-19", days: 18 }), "Ended by a person."],
  ])("says why a breach ended: %s", async (_case, row, words) => {
    render(breachOf(row));

    expect((await grid()).Status).toBe(`Ended${words}`);
  });

  it("says who withdrew a breach and why, and that it counts nowhere", async () => {
    render(breachOf(recordedBreach({ status: "Withdrawn", days: null }), {
      recordedBy: { id: "u-1", name: "Alex Admin" }, withdrawn: { reason: "The share register showed 12%.", by: { id: "u-2", name: "Robin Admin" }, at: "2028-05-20T02:00:00Z" },
    }));

    expect(await screen.findByText("Withdrawn by Robin Admin, 2028-05-20 14:00: The share register showed 12%.")).toBeInTheDocument();
    expect(screen.getByText("A withdrawn breach is in no count, on no quarter end and in no report.")).toBeInTheDocument();
    expect(await grid()).not.toHaveProperty("Days");
    expect(screen.queryByText("Not assessed.")).not.toBeInTheDocument();
    expect(actions()).toEqual([]);
  });

  it("says that a breach is not found, with the link to the tab", async () => {
    renderLimits(`${L}/breaches/none`);

    expect(await screen.findByText("Not found")).toBeInTheDocument();
    expect(screen.getByRole("link", { name: "All breaches" })).toHaveAttribute("href", L);
  });
});

describe("The assessments of a breach (adviser-portal-fund-limits FL10)", () => {
  const list = async () => within(await screen.findByRole("list", { name: "Assessments" })).getAllByRole("listitem");

  it("lists them in the order of the read with every field, and marks the current one", async () => {
    render(endedBreach({
      assessments: [
        assessment({ reportedOn: "2028-05-17", timeframe: "By the end of June 2028." }),
        assessment({ id: "a2", outcome: "NotMaterial", correctionSteps: null, preventionSteps: null, current: false, by: { id: "u-2", name: "Robin Admin" } }),
      ],
    }));

    const [current, earlier] = await list();
    expect(within(current).getByText("Assessed as material")).toBeInTheDocument();
    expect(within(current).getByText("Current")).toBeInTheDocument();
    for (const words of [
      "Aware on 2028-05-10", "KORU rose by 3.5% in four days.", "The fund was above its range for Australasian equities for four days.",
      "2,000 KORU shares were sold on 12 May 2028.", "The holding is reviewed when it is within one percentage point of the range.", "By the end of June 2028.",
      "Reported outside the platform on 2028-05-17", "Alex Admin, 2028-05-15 13:12",
    ]) {
      expect(within(current).getByText(words)).toBeInTheDocument();
    }
    for (const label of ["Cause", "Reason", "Steps to correct", "Steps against a recurrence", "Time frame for steps not yet taken"]) {
      expect(within(current).getByText(label)).toBeInTheDocument();
    }
    expect(within(earlier).getByText("Assessed as not material")).toBeInTheDocument();
    expect(within(earlier).queryByText("Current")).not.toBeInTheDocument();
    expect(within(earlier).getAllByText("Not stated")).toHaveLength(3);
    expect(within(earlier).queryByText(/^Reported outside/)).not.toBeInTheDocument();
  });

  it("says whose statement an assessment is, and that the platform reports nothing", async () => {
    render(endedBreach());

    expect(await screen.findByText(
      "An assessment is your firm's statement about this breach. Each one is kept beside every later one and is never changed. The platform reports nothing to anyone: what your firm reports to a supervisor or to a regulator, it sends itself.",
    )).toBeInTheDocument();
  });

  it("says of a breach with none that it is not assessed, in the tone of something that waits", async () => {
    render(breachOf(fewInvestors()));

    expect(await screen.findByText("Not assessed.")).toHaveClass(waits);
  });
});

describe("The actions of a breach (adviser-portal-fund-limits FL11, FL12)", () => {
  const measured = "The platform measured this breach. A check ends it, and it cannot be withdrawn.";

  it.each([
    ["an open measured breach", breachOf(fewInvestors()), ["Assess"], true],
    ["an ended measured breach that is assessed", endedBreach(), ["Assess again"], true],
    ["an open recorded breach", openRecorded(), ["Assess", "End", "Withdraw"], false],
    ["an ended recorded breach", breachOf(recordedBreach({ status: "Ended", endReason: "ByPerson", lastDay: "2028-05-19" })), ["Assess", "Withdraw"], false],
  ])("offers a TenantAdmin on %s what can be done to it, on a Closed fund too", async (_case, breach, offered, isMeasured) => {
    render(breach, { [F]: limitedFund({ status: "Closed", isActive: false }) });
    await grid();

    expect(actions()).toEqual(offered);
    expect(screen.getByRole("link", { name: offered[0] })).toHaveAttribute("href", `${breachPath(breach)}/assess`);
    expect(screen.queryAllByText(measured)).toHaveLength(isMeasured ? 1 : 0);
  });

  it.each([["a measured", endedBreach()], ["a recorded", openRecorded()]])("offers a ComplianceOfficer nothing on %s breach", async (_case, breach) => {
    render(breach, {}, officer());
    await grid();

    expect(actions()).toEqual([]);
    expect(screen.queryByText(measured)).not.toBeInTheDocument();
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });

  async function open(name: string) {
    fireEvent.click(await screen.findByRole("button", { name }));
    return screen.findByRole("dialog");
  }
  const press = (dialog: HTMLElement, name: string) => fireEvent.click(within(dialog).getByRole("button", { name }));

  it("ends a recorded breach with a last day from its first day to today, and reads the breach and the fund again", async () => {
    const breach = openRecorded();
    const { requests } = render(breach, { [`POST ${breachCall(breach)}/end`]: noContent });

    const dialog = await open("End");
    expect(within(dialog).getByText("The breach is ended with this last day. It can still be assessed, and withdrawn.")).toBeInTheDocument();
    const field = within(dialog).getByLabelText("Last day");
    expect([field.getAttribute("type"), field.getAttribute("min"), field.getAttribute("max")]).toEqual(["date", "2028-05-02", "2028-05-20"]);
    press(dialog, "End");
    expect(within(dialog).getByText("Give the last day.")).toBeInTheDocument();
    expect(requestsOf(requests, "POST", `${breachCall(breach)}/end`)).toHaveLength(0);

    fireEvent.change(field, { target: { value: "2028-05-19" } });
    press(dialog, "End");
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "POST", `${breachCall(breach)}/end`)).toEqual({ lastDay: "2028-05-19", rowVersion: "AAAB" });
    await waitFor(() => expect(requestsOf(requests, "GET", breachCall(breach))).toHaveLength(2));
    expect(requestsOf(requests, "GET", F)).toHaveLength(2);
  });

  it("withdraws a recorded breach with a reason, and says that it cannot be undone", async () => {
    const breach = openRecorded();
    const { requests } = render(breach, { [`POST ${breachCall(breach)}/withdraw`]: noContent });

    const dialog = await open("Withdraw");
    expect(within(dialog).getByText(
      "Withdraw a breach that was recorded by mistake. It is kept with your reason, and from then on it is in no count, on no quarter end and in no report. This cannot be undone.",
    )).toBeInTheDocument();
    expect(within(dialog).getByLabelText("Reason")).toHaveAttribute("maxlength", "500");
    press(dialog, "Withdraw");
    expect(within(dialog).getByText("Give a reason.")).toBeInTheDocument();

    fireEvent.change(within(dialog).getByLabelText("Reason"), { target: { value: " The share register showed 12%. " } });
    press(dialog, "Withdraw");
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    expect(await sentTo(requests, "POST", `${breachCall(breach)}/withdraw`)).toEqual({ reason: "The share register showed 12%.", rowVersion: "AAAB" });
  });

  it.each([
    ["End", "end", "LastDay", "Last day", "2028-05-19", "LastDay must be from the first day of the breach to today (UTC).", "The breach is not open."],
    ["Withdraw", "withdraw", "Reason", "Reason", "Why", "Reason must be 1 to 500 characters.", "The breach is withdrawn."],
  ])("shows a 400 of %s in the dialog, at its field and over the buttons (FL12)", async (name, route, key, label, value, atField, general) => {
    const breach = openRecorded();
    render(breach, { [`POST ${breachCall(breach)}/${route}`]: () => problem(400, { errors: { [key]: [atField], "": [general] } }) });

    const dialog = await open(name);
    fireEvent.change(within(dialog).getByLabelText(label), { target: { value } });
    press(dialog, name);
    expect(await within(dialog).findByText(general)).toBeInTheDocument();
    expect(within(dialog).getByText(atField)).toBeInTheDocument();
  });

  it.each([["End", "end", "Last day", "2028-05-19"], ["Withdraw", "withdraw", "Reason", "Why"]])(
    "reads the breach again after a 409 of %s and says that another person changed it (FL12)",
    async (name, route, label, value) => {
      const breach = openRecorded();
      let read = 0;
      const { requests } = render(breach, {
        [breachCall(breach)]: () => json(read++ === 0 ? breach : { ...breach, status: "Ended", endReason: "ByPerson", lastDay: "2028-05-18", rowVersion: "AAAC" }),
        [`POST ${breachCall(breach)}/${route}`]: () => problem(409, { code: "stale_row_version" }),
      });

      const dialog = await open(name);
      fireEvent.change(within(dialog).getByLabelText(label), { target: { value } });
      press(dialog, name);
      expect(await screen.findByText("Another person changed this breach. Check it and try again.")).toBeInTheDocument();
      expect(screen.queryByRole("dialog")).not.toBeInTheDocument();
      expect(await screen.findByText("Ended by a person.")).toBeInTheDocument();
      expect(requestsOf(requests, "GET", breachCall(breach))).toHaveLength(2);
      // The sentence is of that try, and goes with the next one.
      await open("Withdraw");
      expect(screen.queryByText("Another person changed this breach. Check it and try again.")).not.toBeInTheDocument();
    },
  );
});
