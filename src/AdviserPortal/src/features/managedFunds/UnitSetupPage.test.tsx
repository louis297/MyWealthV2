import { fireEvent, screen, waitFor } from "@testing-library/react";
import { describe, expect, it } from "vitest";
import { json, problem } from "@/test/fees";
import { F, fund, renderFund, sentTo } from "@/test/managedFunds";

const path = `${F}/unit/new`;
const type = (label: string, value: string) => fireEvent.change(screen.getByLabelText(label), { target: { value } });
const setUp = () => fireEvent.click(screen.getByRole("button", { name: "Save" }));

describe("Set up the units of a fund (adviser-portal-managed-funds FU16)", () => {
  it("starts with the starting value of each setting, sends the rowVersion of the fund, and opens the tab Unit prices", async () => {
    const { requests, router } = renderFund(path, { [F]: fund({ unit: null }), [`POST ${F}/unit`]: () => json({ id: "u" }, 201) });

    await screen.findByRole("heading", { level: 2, name: "Set up the units" });
    expect(screen.getByText("The symbol and the launch price cannot be changed later.")).toBeInTheDocument();
    expect(screen.getByText("From now on the platform prices the fund for each pricing day and is the only source of that price.")).toBeInTheDocument();
    expect(screen.getByLabelText("Materiality threshold (%)")).toHaveValue("0.30");
    expect(screen.getByLabelText("Least compensation (NZD)")).toHaveValue("0");
    type("Symbol", " EXBF ");
    type("Launch price", "1");
    setUp();

    await waitFor(() => expect(router.state.location.pathname).toBe(`${F}/unit-prices`));
    expect(await sentTo(requests, "POST", `${F}/unit`)).toEqual({
      symbol: "EXBF",
      launchPrice: 1,
      pricingWeekdays: ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday"],
      priceDecimals: 4,
      unitDecimals: 4,
      priceMoveLimitPercent: 5,
      cutOffTime: "02:00",
      minimumApplicationAmount: 0,
      minimumHoldingUnits: 0,
      // adviser-portal-fund-pricing-errors PE28.
      pricingErrorThresholdPercent: 0.3,
      minimumCompensationAmount: 0,
      rowVersion: "AAAF",
    });
  });

  it("sends the settings that were changed, with the days in the order of the week", async () => {
    const { requests } = renderFund(path, { [F]: fund({ unit: null }), [`POST ${F}/unit`]: () => json({ id: "u" }, 201) });

    await screen.findByRole("heading", { level: 2, name: "Set up the units" });
    for (const day of ["Monday", "Friday", "Sunday"]) {
      fireEvent.click(screen.getByRole("checkbox", { name: day }));
    }
    type("Price move limit (%)", "2.5");
    type("Cut-off time (UTC)", "03:30");
    type("Least application (NZD)", "1000");
    type("Least holding (units)", "500");
    setUp();

    await waitFor(() => expect(requests.some((request) => request.method === "POST")).toBe(true));
    expect(await sentTo(requests, "POST", `${F}/unit`)).toMatchObject({
      pricingWeekdays: ["Tuesday", "Wednesday", "Thursday", "Sunday"], priceMoveLimitPercent: 2.5, cutOffTime: "03:30",
      minimumApplicationAmount: 1000, minimumHoldingUnits: 500,
    });
  });

  it("shows a 400 at its field, and one under the empty key over the button", async () => {
    renderFund(path, {
      [F]: fund({ unit: null }),
      [`POST ${F}/unit`]: () => problem(400, { errors: {
        Symbol: ["Symbol must be unique inside the tenant."], PricingWeekdays: ["Choose a day."], "": ["The fund already has a unit."],
      } }),
    });

    await screen.findByRole("heading", { level: 2, name: "Set up the units" });
    setUp();

    expect((await screen.findByText("Symbol must be unique inside the tenant.")).closest("[data-slot=form-part]")).toContainElement(screen.getByLabelText("Symbol"));
    expect(screen.getByText("Choose a day.").closest("fieldset")).toContainElement(screen.getByRole("checkbox", { name: "Monday" }));
    const general = screen.getByText("The fund already has a unit.");
    expect(general.compareDocumentPosition(screen.getByRole("button", { name: "Save" })) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(general.compareDocumentPosition(screen.getByLabelText("Least holding (units)")) & Node.DOCUMENT_POSITION_PRECEDING).toBeTruthy();
  });

  it("refuses at its field what is not a number and sends nothing, until it is corrected", async () => {
    const { requests, router } = renderFund(path, { [F]: fund({ unit: null }), [`POST ${F}/unit`]: () => json({ id: "u" }, 201) });
    const refused = "Enter a number, with no comma and no % sign.";
    const typed = {
      "Launch price": ["1,0", "1"], "Price move limit (%)": ["10%", "10"], "Least application (NZD)": ["1,000", "1000"],
      "Least holding (units)": ["ten", "10"], "Materiality threshold (%)": ["0.5 %", "0.5"], "Least compensation (NZD)": ["$5", "5"],
    };

    await screen.findByRole("heading", { level: 2, name: "Set up the units" });
    type("Symbol", "EXBF");
    Object.entries(typed).forEach(([label, [wrong]]) => type(label, wrong));
    setUp();

    await waitFor(() => expect(screen.queryAllByText(refused)).toHaveLength(6));
    for (const label of Object.keys(typed)) {
      expect(screen.getByLabelText(label).closest("[data-slot=form-part]")).toHaveTextContent(refused);
    }
    expect(requests.filter((request) => request.method === "POST")).toEqual([]);
    expect(router.state.location.pathname).toBe(path);

    Object.entries(typed).forEach(([label, [, right]]) => type(label, right));
    setUp();

    await waitFor(() => expect(router.state.location.pathname).toBe(`${F}/unit-prices`));
    expect(await sentTo(requests, "POST", `${F}/unit`)).toMatchObject({
      launchPrice: 1, priceMoveLimitPercent: 10, minimumApplicationAmount: 1000, minimumHoldingUnits: 10, pricingErrorThresholdPercent: 0.5,
      minimumCompensationAmount: 5,
    });
  });

  it("refuses a number field of the settings that is empty, and sends nothing", async () => {
    const { requests, router } = renderFund(path, { [F]: fund({ unit: null }), [`POST ${F}/unit`]: () => json({ id: "u" }, 201) });
    const settings = [
      "Price decimals", "Unit decimals", "Price move limit (%)", "Least application (NZD)", "Least holding (units)", "Materiality threshold (%)",
      "Least compensation (NZD)",
    ];

    await screen.findByRole("heading", { level: 2, name: "Set up the units" });
    type("Symbol", "EXBF");
    type("Launch price", "1");
    settings.forEach((label) => type(label, ""));
    setUp();

    for (const label of settings) {
      expect(screen.getByLabelText(label).closest("[data-slot=form-part]")).toHaveTextContent("Enter a number, with no comma and no % sign.");
    }
    expect(requests.filter((request) => request.method === "POST")).toEqual([]);
    expect(router.state.location.pathname).toBe(path);
  });

  it("opens the tab Unit prices for a fund that has a unit", async () => {
    const { router } = renderFund(path);

    await waitFor(() => expect(router.state.location.pathname).toBe(`${F}/unit-prices`));
  });
});
