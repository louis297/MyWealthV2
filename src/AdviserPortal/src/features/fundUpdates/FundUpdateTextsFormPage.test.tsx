import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { chooseOption } from "@/test/chooseOption";
import { problem } from "@/test/fees";
import { noTexts, people, renderUpdates, textsCall, U, updatedFund, updateTexts } from "@/test/fundUpdates";
import { F, noContent, queriesTo, sentTo } from "@/test/managedFunds";

const path = `${U}/texts/edit`;
const save = async () => fireEvent.click(await screen.findByRole("button", { name: "Save" }));
const type = (label: string | RegExp, value: string, within_: HTMLElement | null = null) =>
  fireEvent.change(within_ ? within(within_).getByLabelText(label) : screen.getByLabelText(label), { target: { value } });
const person = (place: number) => screen.getByRole("group", { name: `Person ${place}` });
const names = () => screen.getAllByRole("group", { name: /^Person / }).map((group) => (within(group).getByLabelText("Name") as HTMLInputElement).value);
const written = {
  schemeName: "Demo Wealth Investment Funds", description: "The fund invests in a mix of shares, listed property and cash.",
  riskProfileUrl: "https://demowealth.example.test/risk-profile", offerRegisterUrl: "https://disclose-register.example.test/offers/NBF",
  currencyHedging: null, notes: null, keyPersonnel: people, statedRiskCategory: null, preparedUnderActStated: false, rowVersion: "AAAX",
};
const act = "Our firm states that it prepares the fund updates of this fund in accordance with the Financial Markets Conduct Act 2013";

describe("The form of the texts (adviser-portal-fund-update UP26)", () => {
  it("sends the whole record as it was read, and opens the tab", async () => {
    const { requests, router } = renderUpdates(path, { [textsCall]: updateTexts(), [`PUT ${textsCall}`]: noContent });

    await save();
    await waitFor(() => expect(router.state.location.pathname).toBe(`${U}/texts`));
    expect(await sentTo(requests, "PUT", textsCall)).toEqual(written);
  });

  it("sends an empty text as null, a stated risk category with its basis, the statement and another position held now", async () => {
    const { requests } = renderUpdates(path, { [textsCall]: updateTexts(), [`PUT ${textsCall}`]: noContent });

    await screen.findByLabelText("Scheme");
    type("Scheme", "  ");
    type("Currency hedging", "Not hedged.");
    fireEvent.click(screen.getByLabelText("Our firm states the risk category itself"));
    await chooseOption("Category", "5");
    type("What it rests on", "A comparable index.");
    fireEvent.click(screen.getByLabelText(act));
    fireEvent.click(within(person(1)).getByRole("radio", { name: "None" }));
    fireEvent.click(within(person(2)).getByRole("radio", { name: "Another position held now" }));
    type("Title", "Director", person(2));
    type("Organisation", "Example Limited", person(2));
    type("Months", "14", person(2));
    await save();
    await waitFor(async () => expect(await sentTo(requests, "PUT", textsCall)).toEqual({
      ...written, schemeName: null, currencyHedging: "Not hedged.", statedRiskCategory: { category: 5, basis: "A comparable index." }, preparedUnderActStated: true,
      keyPersonnel: [
        { ...people[0], otherPosition: null },
        { ...people[1], otherPosition: { title: "Director", organisation: "Example Limited", months: 14, current: true } },
      ],
    }));
  });

  it("sends null for a stated risk category that is taken away", async () => {
    const { requests } = renderUpdates(path, {
      [textsCall]: updateTexts({ statedRiskCategory: { category: 5, basis: "An index." } }), [`PUT ${textsCall}`]: noContent,
    });

    const box = await screen.findByLabelText("Our firm states the risk category itself");
    expect(box).toBeChecked();
    expect(screen.getByLabelText("What it rests on")).toHaveValue("An index.");
    fireEvent.click(box);
    expect(screen.queryByLabelText("What it rests on")).not.toBeInTheDocument();
    await save();
    await waitFor(async () => expect(await sentTo(requests, "PUT", textsCall)).toMatchObject({ statedRiskCategory: null }));
  });

  it("sends the people in the order shown, and no rowVersion for a fund with no record", async () => {
    const { requests } = renderUpdates(path, { [textsCall]: noTexts(), [`PUT ${textsCall}`]: noContent });

    for (const [place, name] of ["Ana", "Ben", "Cal"].entries()) {
      fireEvent.click(await screen.findByRole("button", { name: "Add a person" }));
      type("Name", name, person(place + 1));
      type("Position", "Analyst", person(place + 1));
      type("In the position since", "2027-01-04", person(place + 1));
    }
    expect(within(person(1)).getByRole("button", { name: "Move up" })).toBeDisabled();
    expect(within(person(3)).getByRole("button", { name: "Move down" })).toBeDisabled();
    fireEvent.click(within(person(3)).getByRole("button", { name: "Move up" }));
    expect(names()).toEqual(["Ana", "Cal", "Ben"]);
    fireEvent.click(within(person(1)).getByRole("button", { name: "Move down" }));
    expect(names()).toEqual(["Cal", "Ana", "Ben"]);
    fireEvent.click(within(person(2)).getByRole("button", { name: "Remove" }));
    expect(names()).toEqual(["Cal", "Ben"]);
    await save();
    await waitFor(async () => expect(await sentTo(requests, "PUT", textsCall)).toEqual({
      schemeName: null, description: null, riskProfileUrl: null, offerRegisterUrl: null, currencyHedging: null, notes: null, statedRiskCategory: null,
      preparedUnderActStated: false,
      keyPersonnel: ["Cal", "Ben"].map((name) => ({ name, position: "Analyst", positionSince: "2027-01-04", otherPosition: null })),
    }));
  });

  it("offers at most five people", async () => {
    renderUpdates(path, { [textsCall]: updateTexts({ keyPersonnel: Array.from({ length: 4 }, () => people[1]) }) });

    fireEvent.click(await screen.findByRole("button", { name: "Add a person" }));
    expect(screen.getAllByRole("group", { name: /^Person / })).toHaveLength(5);
    expect(screen.queryByRole("button", { name: "Add a person" })).not.toBeInTheDocument();
  });
});

describe("What the form of the texts says (adviser-portal-fund-update UP27)", () => {
  it("shows what each field is for and its limit", async () => {
    renderUpdates(path, { [textsCall]: updateTexts({ statedRiskCategory: { category: 5, basis: "An index." } }) });

    for (const [label, limit] of [
      ["Scheme", 200], ["Description", 1000], ["Risk profile address", 300], ["Offer register address", 300], ["Currency hedging", 500], ["Notes of your firm", 2000],
      ["What it rests on", 1000],
    ] as const) {
      expect(await screen.findByLabelText(label)).toHaveAttribute("maxlength", String(limit));
    }
    for (const words of [
      "The name of the scheme the fund belongs to, as your firm's governing document names it.",
      "A brief description of the fund and its investment objective.",
      "Where a person can work out their attitude to risk.",
      "The address of the fund's entry in the offer register.",
      "Printed only when you write it.",
      "Printed after the notes that the platform adds.",
      "The people with the most impact on the investment decisions of the fund, as your firm judges it. They are printed in this order.",
      "A document then prints this category in the place of the one the platform works out, with your text as its note. It holds for every quarter end, also a past one, until you remove it here.",
      "With this ticked, each document says so in your firm's name. Without it, that sentence is left out. It is your firm's statement; the platform does not check it.",
      "At most 200 characters.", "At most 2,000 characters.",
    ]) {
      expect(screen.getAllByText(words).length).toBeGreaterThan(0);
    }
    expect(screen.getAllByText("An https address, at most 300 characters.")).toHaveLength(2);
    expect(within(person(1)).getByText("A whole number, 0 to 1,200.")).toBeInTheDocument();
    expect(within(person(1)).getByLabelText("In the position since")).toHaveAttribute("max", new Date().toISOString().slice(0, 10));
  });

  it("shows a refusal at its field: of a text, of a person and of the risk category", async () => {
    const errors = {
      RiskProfileUrl: ["RiskProfileUrl must be an https address of at most 300 characters."],
      "KeyPersonnel[1].PositionSince": ["PositionSince must be a day on or before today (UTC)."],
      "KeyPersonnel[0].OtherPosition.Months": ["Months must be a whole number from 0 to 1,200."],
      "StatedRiskCategory.Basis": ["Basis must be 1 to 1,000 characters."],
    };
    renderUpdates(path, {
      [textsCall]: updateTexts({ statedRiskCategory: { category: 5, basis: "An index." } }), [`PUT ${textsCall}`]: () => problem(400, { errors }),
    });

    await save();
    const at = async (message: string) => (await screen.findByText(message)).closest("[data-slot=form-part]");
    expect(await at(errors.RiskProfileUrl[0])).toContainElement(screen.getByLabelText("Risk profile address"));
    expect(await at(errors["KeyPersonnel[1].PositionSince"][0])).toContainElement(within(person(2)).getByLabelText("In the position since"));
    expect(await at(errors["KeyPersonnel[0].OtherPosition.Months"][0])).toContainElement(within(person(1)).getByLabelText("Months"));
    expect(await at(errors["StatedRiskCategory.Basis"][0])).toContainElement(screen.getByLabelText("What it rests on"));
    // What was said of a person is not left beside another one.
    fireEvent.click(within(person(1)).getByRole("button", { name: "Move down" }));
    expect(screen.queryByText(errors["KeyPersonnel[1].PositionSince"][0])).not.toBeInTheDocument();
    expect(screen.getByText(errors.RiskProfileUrl[0])).toBeInTheDocument();
  });

  it.each([
    ["of the people", { KeyPersonnel: ["KeyPersonnel lists at most 5 people."] }, "Key personnel"],
    ["of a closed fund", { "": ["The fund is closed."] }, null],
    ["of a record that another person wrote first", { RowVersion: ["RowVersion is required: the fund has fund update settings."] }, null],
  ])("shows a refusal %s in its place, and reads the texts again after one of no field", async (_case, errors, group) => {
    const { requests } = renderUpdates(path, { [textsCall]: updateTexts(), [`PUT ${textsCall}`]: () => problem(400, { errors }) });

    await save();
    const shown = await screen.findByText(Object.values(errors)[0][0]);
    if (group) {
      expect(screen.getByRole("group", { name: group })).toContainElement(shown);
      expect(queriesTo(requests.filter((request) => request.method === "GET"), textsCall)).toHaveLength(1);
    } else {
      await waitFor(() => expect(queriesTo(requests.filter((request) => request.method === "GET"), textsCall)).toHaveLength(2));
      expect(screen.getByText(Object.values(errors)[0][0])).toBeInTheDocument();
    }
  });

  it("starts again from the read after another person wrote the texts", async () => {
    let reads = 0;
    renderUpdates(path, {
      [textsCall]: () => Response.json(++reads === 1 ? updateTexts() : updateTexts({ schemeName: "Renamed Funds", rowVersion: "AAAY" })),
      [`PUT ${textsCall}`]: () => problem(409, { code: "stale_row_version" }),
    });

    await screen.findByLabelText("Scheme");
    type("Scheme", "My Funds");
    await save();
    expect(await screen.findByText("Another person wrote the texts. They are shown as they are now.")).toBeInTheDocument();
    await waitFor(() => expect(screen.getByLabelText("Scheme")).toHaveValue("Renamed Funds"));
    expect(screen.getByText("Another person wrote the texts. They are shown as they are now.")).toBeInTheDocument();
  });

  it("goes to the tab for a Closed fund", async () => {
    const { router } = renderUpdates(path, { [F]: updatedFund({ status: "Closed", isActive: false }), [textsCall]: updateTexts() });

    await waitFor(() => expect(router.state.location.pathname).toBe(`${U}/texts`));
  });
});
