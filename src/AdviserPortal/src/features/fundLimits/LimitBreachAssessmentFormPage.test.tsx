import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { json, problem } from "@/test/fees";
import { assessment, breachCall, breachOf, breachPath, breachRow, endedBreach, fewInvestors, openRecorded, recordedBreach, renderLimits } from "@/test/fundLimits";
import { requestsOf, sentTo } from "@/test/managedFunds";

type Breach = ReturnType<typeof breachOf>;
const formOf = (breach: Breach, answers: Record<string, unknown> = {}) => renderLimits(`${breachPath(breach)}/assess`, { [breachCall(breach)]: breach, ...answers });
const notAssessed = () => breachOf(breachRow({ assessed: false, outcome: null, awareOn: null }));
const choose = async (name: string) => fireEvent.click(await screen.findByRole("radio", { name }));
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save the assessment" }));
const values = (labels: string[]) => labels.map((label) => screen.getByLabelText<HTMLInputElement>(label).value);
const ofReport = 'The Limit Breach Report prints these three for a breach assessed as material, and "Not stated" for one left empty.';
const ofOther = "The Limit Breach Report prints this reason in its table of the other breaches.";

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2028-05-20T20:00:00Z"));
});
afterEach(() => vi.useRealTimers());

describe("Assess a breach (adviser-portal-fund-limits FL14)", () => {
  it("shows what the platform gives over the fields, and no threshold", async () => {
    formOf(notAssessed());

    const given = (await screen.findByText("Net asset value on the first day")).closest("dl") as HTMLElement;
    expect([...given.children].map((item) => [item.querySelector("dt")!.textContent, item.querySelector("dd")!.textContent])).toEqual([
      ["Limit", "Australasian equities, share of the assets"], ["First day", "2028-05-08"], ["Last day", "2028-05-11"], ["Days", "4 day(s)"],
      ["Measured", "First 50.19%, furthest 50.70%, last 50.53%"], ["Range on the first day", "35% to 50%"], ["Net asset value on the first day", "871,159.75 NZD"],
    ]);
    expect(within(given).queryByRole("textbox")).not.toBeInTheDocument();
    expect(screen.getByText("The platform gives these figures and no threshold. What the breach is, your firm says.")).toBeInTheDocument();
  });

  it("shows no measure and no range of a recorded breach", async () => {
    formOf(openRecorded({ netAssetValueOnFirstDay: null }));

    const given = (await screen.findByText("Net asset value on the first day")).closest("dl") as HTMLElement;
    expect([...given.children].map((item) => [item.querySelector("dt")!.textContent, item.querySelector("dd")!.textContent])).toEqual([
      ["Limit", "Shareholding in KORU Limited above 20%"], ["First day", "2028-05-02"], ["Last day", "Not ended"], ["Days", "15 day(s)"],
      ["Net asset value on the first day", "Not available"],
    ]);
  });

  it.each([
    ["an investment policy limit", notAssessed(), ["Material", "Not material"]],
    ["a PIE requirement", breachOf(fewInvestors()), ["The requirement was not met", "An exception applies"]],
  ])("offers the two outcomes of %s and no other, with none chosen", async (_case, breach, offered) => {
    formOf(breach);

    await screen.findByText("Outcome");
    const outcomes = screen.getAllByRole("radio");
    expect(outcomes.map((outcome) => outcome.closest("label")!.textContent)).toEqual(offered);
    expect(outcomes.filter((outcome) => (outcome as HTMLInputElement).checked)).toEqual([]);
  });

  it.each([
    [notAssessed(), "Material", "Why the breach is material"],
    [notAssessed(), "Not material", "Why the breach is not material"],
    [breachOf(fewInvestors()), "The requirement was not met", "Why the requirement was not met"],
    [breachOf(fewInvestors()), "An exception applies", "Which exception applies, and why"],
  ])("labels the reason by the outcome %#", async (breach, outcome, label) => {
    formOf(breach);

    await choose(outcome);
    expect(screen.getByLabelText(label)).toBeInTheDocument();
  });

  it("bounds the two days and the texts as the server does", async () => {
    formOf(notAssessed());

    const aware = await screen.findByLabelText("The day your firm became aware");
    expect([aware.getAttribute("type"), aware.getAttribute("min"), aware.getAttribute("max")]).toEqual(["date", "2028-05-08", "2028-05-20"]);
    fireEvent.change(aware, { target: { value: "2028-05-10" } });
    const reported = screen.getByLabelText("Reported outside the platform on");
    expect([reported.getAttribute("type"), reported.getAttribute("min"), reported.getAttribute("max")]).toEqual(["date", "2028-05-10", "2028-05-20"]);
    for (const [label, most] of [
      ["What caused the breach", "2000"], ["Why the outcome is what it is", "2000"], ["Steps to correct", "2000"], ["Steps against a recurrence", "2000"],
      ["Time frame for steps not yet taken", "500"],
    ]) {
      expect(screen.getByLabelText(label)).toHaveAttribute("maxlength", most);
    }
    expect(screen.getByText("It may be before the day the platform found the breach.")).toBeInTheDocument();
    expect(screen.getByText("The day your firm reported the breach to someone outside. The platform reports nothing.")).toBeInTheDocument();
  });
});

describe("What an assessment sends (adviser-portal-fund-limits FL15)", () => {
  it("sends the eight fields and no rowVersion, with null for one that is empty, and opens the page of the breach", async () => {
    const breach = notAssessed();
    const call = `${breachCall(breach)}/assessments`;
    const { requests, router } = formOf(breach, { [`POST ${call}`]: () => json({ id: "a-new" }, 201) });

    await choose("Material");
    type("The day your firm became aware", "2028-05-10");
    type("What caused the breach", " KORU rose by 3.5% in four days. ");
    type("Why the breach is material", "The fund was above its range.");
    type("Steps to correct", "2,000 KORU shares were sold.");
    type("Time frame for steps not yet taken", "   ");
    save();
    await waitFor(() => expect(router.state.location.pathname).toBe(breachPath(breach)));
    expect(await sentTo(requests, "POST", call)).toEqual({
      outcome: "Material", awareOn: "2028-05-10", cause: "KORU rose by 3.5% in four days.", reason: "The fund was above its range.",
      correctionSteps: "2,000 KORU shares were sold.", preventionSteps: null, timeframe: null, reportedOn: null,
    });
  });

  it("shows a 400 at its field and one under the empty key over the button, and stays", async () => {
    const breach = notAssessed();
    const errors: Record<string, string[]> = Object.fromEntries(
      ["Outcome", "AwareOn", "ReportedOn", "Cause", "Reason", "CorrectionSteps", "PreventionSteps", "Timeframe"].map((key) => [key, [`${key} is refused.`]]),
    );
    const { requests, router } = formOf(breach, {
      [`POST ${breachCall(breach)}/assessments`]: () => problem(400, { errors: { ...errors, "": ["The breach is withdrawn."] } }),
    });
    await screen.findByText("Outcome");

    save();
    expect(await screen.findByText("The breach is withdrawn.")).toBeInTheDocument();
    for (const [control, key] of [
      [screen.getByRole("radio", { name: "Material" }), "Outcome"], [screen.getByLabelText("The day your firm became aware"), "AwareOn"],
      [screen.getByLabelText("What caused the breach"), "Cause"], [screen.getByLabelText("Why the outcome is what it is"), "Reason"],
      [screen.getByLabelText("Steps to correct"), "CorrectionSteps"], [screen.getByLabelText("Steps against a recurrence"), "PreventionSteps"],
      [screen.getByLabelText("Time frame for steps not yet taken"), "Timeframe"], [screen.getByLabelText("Reported outside the platform on"), "ReportedOn"],
    ] as [HTMLElement, string][]) {
      expect(screen.getByText(`${key} is refused.`).closest("[data-slot=form-part]")).toContainElement(control);
    }
    expect(Object.values(await sentTo(requests, "POST", `${breachCall(breach)}/assessments`))).toEqual(Array(8).fill(null));
    expect(router.state.location.pathname).toBe(`${breachPath(breach)}/assess`);
  });
});

describe("What the form of an assessment says (adviser-portal-fund-limits FL16)", () => {
  it("says what the report prints of a material breach and of one that is not", async () => {
    formOf(notAssessed());

    await choose("Material");
    expect(screen.getByText(ofReport)).toBeInTheDocument();
    expect(screen.queryByText(ofOther)).not.toBeInTheDocument();
    await choose("Not material");
    expect(screen.queryByText(ofReport)).not.toBeInTheDocument();
    expect(screen.getByText(ofOther)).toBeInTheDocument();
  });

  it("says what the firm states with an exception", async () => {
    const words = 'With this your firm states that the Income Tax Act does not count this failure, for a reason that the platform does not apply. A quarter end then reads the requirement as "Failed; assessed: an exception applies", and it starts no count of two quarter ends.';
    formOf(breachOf(fewInvestors()));

    await choose("The requirement was not met");
    expect(screen.queryByText(words)).not.toBeInTheDocument();
    await choose("An exception applies");
    expect(screen.getByText(words)).toBeInTheDocument();
    expect(screen.queryByText(ofReport)).not.toBeInTheDocument();
  });

  it("says over the button that an assessment changes nothing", async () => {
    formOf(notAssessed());

    expect(await screen.findByText(
      "This adds an assessment. The earlier ones stay as they are, and this one becomes the current one. An assessment changes no check and no breach, ends nothing and sends nothing.",
    )).toBeInTheDocument();
  });

  it("starts from the current assessment when the breach has one", async () => {
    formOf(endedBreach({
      assessments: [
        assessment({ current: false, id: "a2", outcome: "NotMaterial", cause: "An earlier word." }),
        assessment({ outcome: "Material", timeframe: "By the end of June 2028.", reportedOn: "2028-05-17", preventionSteps: null }),
      ],
    }));

    expect(await screen.findByRole("heading", { level: 2, name: "Assess again" })).toBeInTheDocument();
    expect(screen.getByRole("radio", { name: "Material" })).toBeChecked();
    expect(values([
      "The day your firm became aware", "What caused the breach", "Why the breach is material", "Steps to correct", "Steps against a recurrence",
      "Time frame for steps not yet taken", "Reported outside the platform on",
    ])).toEqual([
      "2028-05-10", "KORU rose by 3.5% in four days.", "The fund was above its range for Australasian equities for four days.",
      "2,000 KORU shares were sold on 12 May 2028.", "", "By the end of June 2028.", "2028-05-17",
    ]);
  });

  it("goes to the page of a breach that is withdrawn, and says that one is not found", async () => {
    const withdrawn = breachOf(recordedBreach({ status: "Withdrawn", days: null }), { withdrawn: { reason: "Wrong.", by: { id: "u-1", name: "Alex Admin" }, at: "2028-05-20T02:00:00Z" } });
    const { requests, router, unmount } = formOf(withdrawn);
    await waitFor(() => expect(router.state.location.pathname).toBe(breachPath(withdrawn)));
    expect(requestsOf(requests, "POST", `${breachCall(withdrawn)}/assessments`)).toHaveLength(0);
    unmount();

    renderLimits(`${breachPath({ id: "none" })}/assess`);
    expect(await screen.findByText("Not found")).toBeInTheDocument();
  });
});
