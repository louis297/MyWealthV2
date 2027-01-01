import { fireEvent, screen, waitFor, within } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { problem, requestsTo } from "@/test/fees";
import { afterTax, errorOfReturn, fundReturn, noReturn, noTaxFigure, renderUpdates, returnsCall, U, updatedFund } from "@/test/fundUpdates";
import { F, queriesTo } from "@/test/managedFunds";

const path = `${U}/returns`;
const section = async (name: string) => (await screen.findByRole("heading", { name })).closest("section") as HTMLElement;
const modelSentence = (units: string, tax: string) =>
  `Worked out for a model unit holder: one unit held from the start of the period and taxed at 28%. It is nobody on the unit register, and no customer need have this return. At the end of the period the holder has ${units} units, and ${tax} NZD of tax that is not taken as units yet.`;

describe("The period of the tab Returns (adviser-portal-fund-update UP22)", () => {
  it("reads the return with no date at first, and with the dates that are set after Show, kept in the address", async () => {
    const { requests, router } = renderUpdates(path, { [returnsCall]: fundReturn() });

    await section("Before tax");
    expect(screen.getByText("With no dates: from the day after the first price day to the last day the fund is dealt for.")).toBeInTheDocument();
    expect(screen.getByLabelText("To")).toHaveAttribute("max", "2028-03-31");
    expect(screen.getByLabelText("From")).not.toBeRequired();
    fireEvent.change(screen.getByLabelText("From"), { target: { value: "2027-07-01" } });
    expect(queriesTo(requests, returnsCall)).toEqual([{}]);
    fireEvent.click(screen.getByRole("button", { name: "Show" }));
    await waitFor(() => expect(queriesTo(requests, returnsCall)).toEqual([{}, { from: "2027-07-01" }]));
    expect(router.state.location.search).toBe("?from=2027-07-01");
    fireEvent.change(screen.getByLabelText("To"), { target: { value: "2027-12-31" } });
    fireEvent.click(screen.getByRole("button", { name: "Show" }));
    await waitFor(() => expect(queriesTo(requests, returnsCall).at(-1)).toEqual({ from: "2027-07-01", to: "2027-12-31" }));
  });

  it("starts from the dates of the address", async () => {
    const { requests } = renderUpdates(`${path}?from=2027-07-01&to=2027-12-31`, { [returnsCall]: fundReturn() });

    await section("Before tax");
    expect(screen.getByLabelText("From")).toHaveValue("2027-07-01");
    expect(screen.getByLabelText("To")).toHaveValue("2027-12-31");
    expect(queriesTo(requests, returnsCall)).toEqual([{ from: "2027-07-01", to: "2027-12-31" }]);
  });

  it.each([
    ["From", "A period is at most 3,660 days."],
    ["To", "A return can be read only up to the last day the fund is dealt for."],
  ])("shows a refusal at %s in the server's words, and no figure of the period before", async (field, message) => {
    renderUpdates(path, {
      [returnsCall]: (request: Request) => (new URL(request.url).search ? problem(400, { errors: { [field]: [message] } }) : Response.json(fundReturn())),
    });

    await section("Before tax");
    fireEvent.change(screen.getByLabelText(field), { target: { value: "2027-07-01" } });
    fireEvent.click(screen.getByRole("button", { name: "Show" }));
    const shown = await screen.findByText(message);
    expect(shown.closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText(field));
    expect(screen.queryByRole("heading", { name: "Before tax" })).not.toBeInTheDocument();
    expect(screen.queryByText(/3\.3005%/)).not.toBeInTheDocument();
  });
});

describe("The return of a fund (adviser-portal-fund-update UP23)", () => {
  it("shows the period, the two prices with the day each is of, and the return before tax", async () => {
    renderUpdates(path, { [returnsCall]: fundReturn() });

    const before = await section("Before tax");
    expect(screen.getByText("2027-04-01 to 2028-03-31, 366 days")).toBeInTheDocument();
    const [opening, closing] = ["2027-03-31", "2028-03-31"].map((day) => screen.getByRole("link", { name: day }));
    expect(opening.closest("dd")).toHaveTextContent("1.0150 NZD, the price of 2027-03-31");
    expect(opening).toHaveAttribute("href", `${F}/unit-prices/2027-03-31`);
    expect(closing.closest("dd")).toHaveTextContent("1.0485 NZD, the price of 2028-03-31");
    expect(screen.getByText(
      "A return reads published unit prices only. For a day with no price it reads the last price published before that day.",
    )).toBeInTheDocument();
    expect(within(before).getByText("3.3005%")).toBeInTheDocument();
    expect(within(before).getByText("The change of the unit price. It is after every fund charge and before the tax of every unit holder.")).toBeInTheDocument();
    expect(screen.queryByText(/a year$/)).not.toBeInTheDocument();
    expect(screen.queryByRole("heading", { name: "Pricing errors" })).not.toBeInTheDocument();
  });

  it("shows a return a year for a period that has one, before and after tax, with a minus below 0", async () => {
    renderUpdates(path, {
      [returnsCall]: fundReturn({ beforeTax: { returnPercent: -4.5, annualisedPercent: -2.2761 }, afterTax: afterTax({ returnPercent: -4.9, annualisedPercent: -2.48 }) }),
    });

    const before = await section("Before tax");
    expect(before).toHaveTextContent("-4.5000%");
    expect(within(before).getByText("-2.2761% a year")).toBeInTheDocument();
    expect(within(await section("After tax")).getByText("-2.4800% a year")).toBeInTheDocument();
  });

  it.each([
    [noReturn(), ["First price day 2027-02-01", "Dealt through 2028-03-31"], []],
    [noReturn({ firstPriceDay: null, dealtThrough: null }), [], ["First price day", "Dealt through"]],
  ])("says that a fund has no return yet, with the days that it has", async (answer, shown, left) => {
    renderUpdates(path, { [returnsCall]: answer });

    expect(await screen.findByText("This fund has no return yet: it has no unit price, or it is not dealt through a day after its first price day.")).toBeInTheDocument();
    for (const words of shown) {
      expect(screen.getByText(words)).toBeInTheDocument();
    }
    for (const words of left) {
      expect(screen.queryByText(new RegExp(words))).not.toBeInTheDocument();
    }
    expect(screen.queryByRole("heading", { name: "Before tax" })).not.toBeInTheDocument();
  });

  it("says that a fund with no unit has no return, and reads none", async () => {
    const { requests } = renderUpdates(path, { [F]: updatedFund({ unit: null }) });

    expect(await screen.findByText("This fund has no unit, so it has no return.")).toBeInTheDocument();
    expect(requestsTo(requests, "GET", returnsCall)).toEqual([]);
  });

  it("names each pricing error that the return read past, with its status, its day and the list of them", async () => {
    renderUpdates(path, {
      [returnsCall]: fundReturn({
        pricingErrors: [errorOfReturn(), errorOfReturn({ date: "2027-12-01", status: "Approved", errorPercent: -0.5 }), errorOfReturn({ date: "2028-01-10", status: "Applied" })],
      }),
    });

    const errors = await section("Pricing errors");
    expect([...errors.querySelectorAll("li")].map((item) => item.textContent)).toEqual([
      "The unit price of 2027-11-15 was 1.0210. A pricing error is recorded for that day, not material: the correct price was 1.0192 (0.18%). The return uses the published price. Pricing errors",
      "The unit price of 2027-12-01 was 1.0210. A pricing error is recorded for that day, approved, waits for the valuation run: the correct price was 1.0192 (-0.50%). The return uses the published price. Pricing errors",
      "The unit price of 2028-01-10 was 1.0210. A pricing error is recorded for that day, applied: the correct price was 1.0192 (0.18%). The return uses the published price. Pricing errors",
    ]);
    expect(within(errors).getByRole("link", { name: "2027-11-15" })).toHaveAttribute("href", `${F}/unit-prices/2027-11-15`);
    expect(within(errors).getAllByRole("link", { name: "Pricing errors" })[0]).toHaveAttribute("href", `${F}/pricing-errors`);
  });
});

describe("The return after tax (adviser-portal-fund-update UP24)", () => {
  it("shows the figure, the first day of the tax and the model unit holder, with 12 decimals", async () => {
    renderUpdates(path, { [returnsCall]: fundReturn() });

    const after = await section("After tax");
    expect(within(after).getByText("3.1790%")).toBeInTheDocument();
    expect(within(after).getByText("Tax is counted from 2027-12-29.")).toBeInTheDocument();
    expect(within(after).getByText(modelSentence("0.999586372361", "0.000799680680"))).toBeInTheDocument();
    expect(within(after).queryByText(/could not be worked out in full/)).not.toBeInTheDocument();
  });

  it("says that the tax is too low when the income of some days is not complete", async () => {
    renderUpdates(path, { [returnsCall]: fundReturn({ afterTax: afterTax({ incompleteDays: 3 }) }) });

    expect(await screen.findByText("The income of 3 day(s) could not be worked out in full, so the tax counted is too low.")).toBeInTheDocument();
  });

  it.each([
    ["NoTaxSettings", "Not worked out: the fund has no tax settings for this period."],
    ["NotAttributed", "Not worked out yet: the income of the fund is not attributed through the end of the period."],
  ])("says why there is none for %s, and shows no figure", async (status, words) => {
    renderUpdates(path, { [returnsCall]: fundReturn({ afterTax: noTaxFigure(status) }) });

    const after = await section("After tax");
    expect(within(after).getByText(words)).toBeInTheDocument();
    expect(after).not.toHaveTextContent("%");
    expect(after).not.toHaveTextContent(/model unit holder|Tax is counted/);
  });
});
