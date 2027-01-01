import { fireEvent, screen, waitFor } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { json, problem } from "@/test/fees";
import { breachCall, breachesCall, breachPath, L, limitedFund, openRecorded, renderLimits } from "@/test/fundLimits";
import { F, requestsOf, sentTo } from "@/test/managedFunds";

const path = `${L}/breaches/new`;
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const save = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));

async function fill() {
  fireEvent.click(await screen.findByRole("radio", { name: "A requirement of a PIE" }));
  type("Title", " Shareholding in KORU Limited above 20% ");
  type("Description", " The fund holds 21% of the shares of KORU Limited. ");
  type("First day", "2028-05-02");
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ["Date"] });
  vi.setSystemTime(new Date("2028-05-20T20:00:00Z"));
});
afterEach(() => vi.useRealTimers());

describe("Record a breach (adviser-portal-fund-limits FL13)", () => {
  it("says what it is for, offers two groups with none chosen, and bounds the fields as the server does", async () => {
    renderLimits(path);

    expect(await screen.findByRole("heading", { level: 2, name: "Record a breach" })).toBeInTheDocument();
    for (const words of [
      "Record a breach of a limit that the platform does not measure. The platform measures the ranges of the target investment mix, the number of investors and the largest investor's share of the units, and nothing else.",
      "A breach of an investment policy limit is printed in the Limit Breach Report of each quarter it was open in. A breach of a PIE requirement is listed on each quarter end it was open on.",
      "The breach is open until a person ends it. It can be withdrawn, and never deleted.",
    ]) {
      expect(screen.getByText(words)).toBeInTheDocument();
    }
    const groups = screen.getAllByRole("radio");
    expect(groups.map((group) => [group.closest("label")!.textContent, (group as HTMLInputElement).checked])).toEqual([
      ["A limit of the investment policy", false],
      ["A requirement of a PIE", false],
    ]);
    expect(screen.getByLabelText("Title")).toHaveAttribute("maxlength", "200");
    expect(screen.getByLabelText("Description")).toHaveAttribute("maxlength", "2000");
    const day = screen.getByLabelText("First day");
    expect([day.getAttribute("type"), day.getAttribute("min"), day.getAttribute("max")]).toEqual(["date", "2027-07-01", "2028-05-20"]);
    expect(screen.getByRole("link", { name: "Cancel" })).toHaveAttribute("href", L);
  });

  it.each([
    ["an Open fund", {}],
    ["a Closed fund with no unit", { status: "Closed", isActive: false, unit: null, limitsCheckedThrough: null }],
  ])("sends the four fields for %s and opens the page of the new breach", async (_case, overrides) => {
    const breach = openRecorded();
    const { requests, router } = renderLimits(path, {
      [F]: limitedFund(overrides), [`POST ${breachesCall}`]: () => json({ id: breach.id }, 201), [breachCall(breach)]: breach,
    });

    await fill();
    save();
    await waitFor(() => expect(router.state.location.pathname).toBe(breachPath(breach)));
    expect(await sentTo(requests, "POST", breachesCall)).toEqual({
      group: "PieRequirement", title: "Shareholding in KORU Limited above 20%", description: "The fund holds 21% of the shares of KORU Limited.", firstDay: "2028-05-02",
    });
  });

  it("shows a 400 of each field at its field, and one under the empty key over the button", async () => {
    const errors = {
      Group: ["Group must be InvestmentPolicy or PieRequirement."], Title: ["Title must be 1 to 200 characters."],
      Description: ["Description must be 1 to 2000 characters."], FirstDay: ["FirstDay must be from the start day of the fund to today (UTC)."],
    };
    const { requests, router } = renderLimits(path, { [`POST ${breachesCall}`]: () => problem(400, { errors: { ...errors, "": ["Something else."] } }) });
    await screen.findByLabelText("Title");

    save();
    expect(await screen.findByText("Something else.")).toBeInTheDocument();
    for (const [control, message] of [
      [screen.getByRole("radio", { name: "A requirement of a PIE" }), errors.Group[0]], [screen.getByLabelText("Title"), errors.Title[0]],
      [screen.getByLabelText("Description"), errors.Description[0]], [screen.getByLabelText("First day"), errors.FirstDay[0]],
    ] as [HTMLElement, string][]) {
      expect(screen.getByText(message).closest("[data-slot=form-part]")).toContainElement(control);
    }
    expect(await sentTo(requests, "POST", breachesCall)).toEqual({ group: "", title: "", description: "", firstDay: null });
    expect(router.state.location.pathname).toBe(path);
  });

  it("sends nothing until Save", async () => {
    const { requests } = renderLimits(path);

    await fill();
    expect(requestsOf(requests, "POST", breachesCall)).toHaveLength(0);
  });
});
